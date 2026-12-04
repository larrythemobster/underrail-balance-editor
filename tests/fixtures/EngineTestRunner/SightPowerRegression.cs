using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.IO;
using HarmonyLib;

namespace UnderrailBalance.Testing
{
    public sealed partial class Runner
    {
        private static string SightPowerRegression()
        {
            if(testGameData==null)throw new InvalidOperationException("Disposable session required.");
            bool enabled=Environment.GetEnvironmentVariable("UBE_SIGHT_POWER_MODE")=="enabled";
            var load=Map(0x06002f06,"f52076103604d3449ee9a0063df407c930b7d00594ebd01c32ed349ebeb593b4","zp","a");
            var create=Map(0x06008903,"2230a9bcf0a95e8c3a1240312e5e019e83a57463edc021f1adc7995493823f6b","ez2","a");
            var craft=Map(0x060097d2,"0232b5bdb256d2366484995aa3803ceb4452f85a26c0813065a98b2e588d6164","cwp","a");
            var tip=Map(0x0600bef2,"be029b6012a5dd66323e7d15c8a04001554976be4cbf4089e09c6890138abc01","cq4","g");
            var definition=T("coh").GetProperty("Definition");
            var flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
            var convert=game.ResolveMethod(0x0600979E);
            var filter=T("cgo").GetField("a",flags);
            var can=M(T("cb6"),"ahb",T("coh"));
            var sightRows=new List<object>();
            var serializer=T("eoq");
            var save=serializer.GetMethod("SerializeToBinary").MakeGenericMethod(T("coh"));
            var reload=serializer.GetMethod("DeserializeFromBinary").MakeGenericMethod(T("coh"));
            long version=(long)T("eh9").GetField("c").GetValue(null);
            foreach(var spec in new[]{
                new{family="Pistol",recipe="ezh",frame="Weapons\\PistolFrame1",barrel="Weapons\\Barrel5",nativeReflex=false,nativeLaser=true},
                new{family="SMG",recipe="d81",frame="Weapons\\SmgFrame1",barrel="Weapons\\Barrel5",nativeReflex=false,nativeLaser=true},
                new{family="Assault rifle",recipe="dp",frame="Weapons\\AssaultRifleFrame1",barrel="Weapons\\Barrel762",nativeReflex=true,nativeLaser=false},
                new{family="Shotgun",recipe="dmq",frame="Weapons\\xpbl\\ShotgunFrame1",barrel="Weapons\\xpbl\\LongShotgunBarrel",nativeReflex=false,nativeLaser=false},
                new{family="Combat shotgun",recipe="dmq",frame="Weapons\\xpbl\\CombatShotgunFrame1",barrel="Weapons\\xpbl\\LongShotgunBarrel",nativeReflex=false,nativeLaser=false}})
            foreach(int quality in new[]{20,40,100})
            {
                object Make(string[] parts,bool requireAllowed)
                {
                    var recipe=Activator.CreateInstance(T(spec.recipe));
                    var slots=(IDictionary)T("cwp").GetProperty("Slots").GetValue(recipe,null);
                    var input=(IDictionary)Activator.CreateInstance(typeof(Dictionary<,>).MakeGenericType(typeof(string),T("coh")));
                    foreach(string key in slots.Keys)input.Add(key,null);
                    input["frame"]=load.Invoke(null,new object[]{spec.frame});
                    input["barrel"]=load.Invoke(null,new object[]{spec.barrel});
                    T("fv").GetProperty("QualityLevel").SetValue(input["frame"],quality,null);
                    for(int i=0;i<parts.Length;i++){
                        var part=load.Invoke(null,new object[]{"Weapons\\"+parts[i]});
                        var slot="enhancement"+(i+1);
                        if(part==null||!slots.Contains(slot))throw new InvalidOperationException("Missing input: "+parts[i]);
                        if((bool)can.Invoke(filter.GetValue(slots[slot]),new[]{part})!=requireAllowed)throw new InvalidOperationException("Unexpected slot filter: "+spec.family+" "+parts[i]);
                        input[slot]=part;
                    }
                    if(!requireAllowed)return null;
                    var result=craft.Invoke(recipe,new[]{null,input});
                    var item=M(T("cfe"),"a").Invoke(result,null);
                    if(item==null||!(bool)T("cfe").GetField("d").GetValue(result))throw new InvalidOperationException("Craft failed: "+spec.family+" "+string.Join(",",parts));
                    return item;
                }
                double[] Stats(object item)
                {
                    var def=definition.GetValue(item,null);
                    return new[]{"ab","ai","y","aj"}.Select(n=>(double)M(T("bke"),n).Invoke(def,null)).ToArray();
                }
                var plain=Make(new string[0],true);var baseline=Stats(plain);
                foreach(string part in new[]{"ReflexSight","LaserSight"})
                {
                    bool native=part=="ReflexSight"?spec.nativeReflex:spec.nativeLaser;
                    var item=Make(new[]{part},native||enabled);
                    if(item==null){sightRows.Add(new{family=spec.family,quality,part,allowed=false});continue;}
                    var actual=Stats(item);
                    var component=load.Invoke(null,new object[]{"Weapons\\"+part});
                    var sight=convert.Invoke(null,new[]{component});
                    var values=new[]{"a","b","c","d"}.Select(n=>(double)T("e6l").GetField(n,flags).GetValue(sight)).ToArray();
                    double coeff=native&&spec.recipe=="dp"?0.7:1.0;
                    var expected=baseline.Select((v,i)=>v+values[i]*(i==3?1:coeff)).ToArray();
                    if(!native){
                        if(!actual.Zip(expected,(x,y)=>Math.Abs(x-y)<1e-8).All(x=>x))throw new InvalidOperationException("Sight effect mismatch: "+spec.family+" "+part+" expected "+string.Join(",",expected)+" actual "+string.Join(",",actual));
                    }else if(Math.Abs(actual[0]-expected[0])>1e-8||Math.Abs(actual[1]-expected[1])>1e-8)throw new InvalidOperationException("Native sight effect changed: "+spec.family+" "+part);
                    var def=definition.GetValue(item,null);
                    string name=(string)M(T("bk3"),"az").Invoke(def,null);
                    var body=Activator.CreateInstance(T("ecs"));tip.Invoke(null,new[]{body,item,null});
                    string tooltip=(string)M(T("ecs"),"a").Invoke(body,null);
                    object restored;using(var data=(Stream)save.Invoke(null,new[]{item,null,null,(object)version,true,true}))restored=reload.Invoke(null,new object[]{data,null,true,true});
                    if(!Stats(restored).SequenceEqual(actual))throw new InvalidOperationException("Sight stats changed after native serialization.");
                    sightRows.Add(new{family=spec.family,quality,part,allowed=true,native,name,baseline,expected,actual,visual=M(T("bk3"),"a3").Invoke(def,null),tooltip});
                }
                if(enabled&&spec.recipe!="dmq"){
                    var item=Make(new[]{"ReflexSight","LaserSight"},true);
                    var actual=Stats(item);
                    var first=Stats(Make(new[]{"ReflexSight"},true));var second=Stats(Make(new[]{"LaserSight"},true));
                    var expected=first.Select((x,i)=>x+second[i]-baseline[i]).ToArray();
                    if(!actual.Zip(expected,(x,y)=>Math.Abs(x-y)<1e-8).All(x=>x))throw new InvalidOperationException("Combined sight effect mismatch "+spec.family);
                    sightRows.Add(new{family=spec.family,quality,part="combined",allowed=true,baseline,expected,actual});
                }
            }
            var batteryRows=new List<object>();
            var charge=M(T("coh"),"agl");var setCharge=M(T("coh"),"b",typeof(double));
            var drain=T("ead").GetConstructor(new[]{T("coh"),typeof(double)});
            var storedCost=T("ead").GetField("b",flags);
            var drainTick=M(T("ead"),"a");
            var batterySave=serializer.GetMethod("SerializeToBinary").MakeGenericMethod(T("ead"));
            var batteryReload=serializer.GetMethod("DeserializeFromBinary").MakeGenericMethod(T("ead"));
            var drainItem=T("ead").GetField("a",flags);
            foreach(var spec in new[]{
                new{path="Devices\\ElectricTorch",kind="lantern",percent=enabled?25:100},
                new{path="Armor\\NightvisionGoggles",kind="night vision",percent=enabled?50:100},
                new{path="crafted-goggles",kind="crafted night vision",percent=enabled?50:100},
                new{path="crafted-energy-pistol",kind="unrelated",percent=100}})
            {
                var item=spec.kind=="crafted night vision"?MakeAdditional(Tuple.Create("bzh",new[]{"frame","lens","module","core"},new[]{"Armors\\GogglesFrame","Armors\\MotionTrackingLens","Armors\\ImageIntensifierTube","EnergyCores\\PlasmaCore"},1),40):spec.kind=="unrelated"?null:create.Invoke(null,new object[]{spec.path});
                if(item==null&&spec.kind=="unrelated")item=MakeAdditional(Tuple.Create("cfm",new[]{"frame","projector","energyCore"},new[]{"Weapons\\EnergyPistolFrame","Weapons\\LaserEmitter","EnergyCores\\PlasmaCore"},1),40);
                if(item==null)throw new InvalidOperationException("Device not loaded "+spec.path);
                var def=definition.GetValue(item,null);string id=(string)M(T("bk3"),"a5").Invoke(def,null); var capabilities=((IEnumerable)M(T("bk3"),"a2").Invoke(def,null)).Cast<object>().Select(x=>(string)M(T("aia"),"c").Invoke(x,null)).ToArray();
                double native=spec.kind.EndsWith("night vision",StringComparison.Ordinal)?(double)game.ResolveMethod(0x0600B66D).Invoke(null,new[]{item}):3.0;
                double activation=spec.kind.EndsWith("night vision",StringComparison.Ordinal)?(double)game.ResolveMethod(0x0600B66E).Invoke(null,new[]{item}):0.0;
                var effect=drain.Invoke(new[]{item,(object)native});
                setCharge.Invoke(item,new object[]{10.0});
                drainTick.Invoke(effect,null);
                double after=(double)charge.Invoke(item,null);
                double expected=10-native*spec.percent/100;
                if(Math.Abs(after-expected)>1e-8||(double)storedCost.GetValue(effect)!=native)throw new InvalidOperationException("Drain mismatch "+spec.kind+" "+id+" capabilities "+string.Join(",",capabilities)+" expected "+expected+" observed "+after);
                object restored;
                using(var data=(Stream)batterySave.Invoke(null,new[]{effect,null,null,(object)version,true,true}))restored=batteryReload.Invoke(null,new object[]{data,null,true,true});
                var restoredItem=drainItem.GetValue(restored);
                double loaded=(double)charge.Invoke(restoredItem,null);
                drainTick.Invoke(restored,null);
                double next=(double)charge.Invoke(restoredItem,null);
                if(Math.Abs(loaded-after)>1e-8||Math.Abs(next-Math.Max(0,after-native*spec.percent/100))>1e-8||(double)storedCost.GetValue(restored)!=native)throw new InvalidOperationException("Saved battery drain changed.");
                setCharge.Invoke(restoredItem,new object[]{0.01});
                drainTick.Invoke(restored,null);
                if((double)charge.Invoke(restoredItem,null)!=0)throw new InvalidOperationException("Battery did not clamp at zero.");
                batteryRows.Add(new{spec.kind,id,capabilities,native,activation,percent=spec.percent,expected,after,loaded,next,stored=(double)storedCost.GetValue(restored)});
            }
            return Json(new{ok=true,suite="sight-power",enabled,sights=sightRows,devices=batteryRows});
        }
    }
}
