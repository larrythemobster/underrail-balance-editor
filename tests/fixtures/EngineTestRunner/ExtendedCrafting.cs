using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Linq;
using System.IO;

namespace UnderrailBalance.Testing
{
    public sealed partial class Runner
    {
        private static string ExtendedCrafting()
        {
            if(testGameData==null)throw new InvalidOperationException("Disposable session required.");
            var load=Map(0x06002f06,"f52076103604d3449ee9a0063df407c930b7d00594ebd01c32ed349ebeb593b4","zp","a");
            var craft=Map(0x060097d2,"0232b5bdb256d2366484995aa3803ceb4452f85a26c0813065a98b2e588d6164","cwp","a");
            var offenseAp=Map(0x06009CB1,"eba0a4450e4fc07dd013c97560170509b89da1bde7ff52674f3045577686149d","dcu","av");
            var def=T("coh").GetProperty("Definition");
            var effectType=T("edm");
            var rows=new List<object>();

            var stage=Environment.GetEnvironmentVariable("UBE_EXTENDED_CRAFTING_MODE");
            bool expanded=stage!="vanilla";
            bool tiles=Environment.GetEnvironmentVariable("UBE_EXTENDED_CRAFTING_TILES")=="1";
            bool live=Environment.GetEnvironmentVariable("UBE_EXTENDED_CRAFTING_LIVE")=="1";
            var livePlayer=live?LivePlayer():null;
            var specs=new[]{
                new[]{"cfm","LaserEmitter"},
                new[]{"cfm","PlasmaDischarger"},
                new[]{"cfm","ElectroshockGenerator"},
                new[]{"dmq","xpbl\\ShotgunFrame1"},
                new[]{"dmq","xpbl\\CombatShotgunFrame1"}, new[]{"bg","CrossbowParts1"}, new[]{"bg","CrossbowParts2"}, new[]{"bg","CrossbowParts3"}, new[]{"bg","CrossbowParts4"}, new[]{"bg","CrossbowParts5"}
            };
            foreach(var spec in specs)
            foreach(int quality in new[]{20,40,60})
            {
                bool energy=spec[0]=="cfm"; bool crossbow=spec[0]=="bg";
                var recipe=Activator.CreateInstance(T(spec[0]));
                var slots=(IDictionary)T("cwp").GetProperty("Slots").GetValue(recipe,null);
                int count=slots.Keys.Cast<string>().Count(k=>k.StartsWith("enhancement"));
                if(count!=(expanded?5:(energy||crossbow)?2:1))throw new InvalidOperationException("Wrong slots "+spec[1]+": "+count);

                object Load(string key,int q)
                {
                    var item=load.Invoke(null,new object[]{key});
                    if(item==null)throw new InvalidOperationException("Missing "+key);
                    T("fv").GetProperty("QualityLevel").SetValue(item,q,null);
                    return item;
                }
                object Make(string[] parts,bool gap=false,bool invalid=false)
                {
                    var input=(IDictionary)Activator.CreateInstance(typeof(Dictionary<,>).MakeGenericType(typeof(string),T("coh")));
                    foreach(string key in slots.Keys)input.Add(key,null);
                    if(crossbow) input["basicParts"]=Load("Weapons\\"+spec[1],quality); else if(energy)
                    {
                        input["frame"]=Load("Weapons\\EnergyPistolFrame",quality);
                        input["projector"]=Load("Weapons\\"+spec[1],quality);
                        input["energyCore"]=Load("EnergyCores\\PlasmaCore",quality);
                    }
                    else
                    {
                        input["frame"]=Load("Weapons\\"+spec[1],quality);
                        input["barrel"]=Load("Weapons\\xpbl\\LongShotgunBarrel",quality);
                    }
                    for(int n=0;n<parts.Length;n++)input["enhancement"+(gap?count-parts.Length+n+1:n+1)]=Load(parts[n]=="CircularWaveAmplifier"?"Devices\\"+parts[n]:"Weapons\\"+parts[n],40);
                    var result=craft.Invoke(recipe,new[]{null,input});
                    bool valid=(bool)T("cfe").GetField("d").GetValue(result);
                    if(invalid){if(valid)throw new InvalidOperationException("Rejected combination accepted "+string.Join("/",parts));return null;}
                    if(!valid)throw new InvalidOperationException("Native recipe failed "+spec[1]+" "+string.Join("/",parts));
                    return M(T("cfe"),"a").Invoke(result,null);
                }
                double V(object definition,string method)=>Convert.ToDouble(M(T("bke"),method).Invoke(definition,null));
                var rangeMethod=Map(0x060082f2,"e8a19a3d322e9bd5427be28a7c66f8d208f94db1ccf1ab6681997ac034ca988f","bon","f0");
                void VerifyRange(object weapon)
                {
                    var d=def.GetValue(weapon,null);
                    double rawMax=V(d,"ad"),rawOptimal=V(d,"h");
                    double expectedMax=stage=="ap"?rawMax*(energy||crossbow?1.5:.5):rawMax;
                    double expectedOptimal=stage=="ap"?Math.Min(expectedMax,Math.Max(.25,(rawOptimal>0?rawOptimal:rawMax)*(energy?.75:crossbow?1.25:1.5))):rawOptimal;
                    if(stage=="ap"&&tiles){expectedMax=energy?20.25:crossbow?24:5.5;expectedOptimal=energy?12.5:crossbow?16.75:5.5;}
                    var actor=Activator.CreateInstance(T("efk"));
                    var defaults=(IDictionary)T("efk").GetProperty("DefaultWeapons").GetValue(actor,null);
                    foreach(var key in Enum.GetValues(defaults.GetType().GetGenericArguments()[0]))defaults[key]=weapon;
                    M(T("dcu"),"o").Invoke(T("efk").GetProperty("Offense").GetValue(actor,null),null);
                    var context=Activator.CreateInstance(T("eoj"),new[]{actor,weapon,weapon});
                    var attack=Activator.CreateInstance(T("c91"));
                    double actual=Convert.ToDouble(rangeMethod.Invoke(attack,new[]{context}));
                    if(Math.Abs(actual-expectedMax)>1e-4)throw new InvalidOperationException("Native target range mismatch "+spec[1]+" Q"+quality+": "+actual+" != "+expectedMax);
                    if(stage=="ap")
                    {
                        var extra=AppDomain.CurrentDomain.GetAssemblies().Single(a=>a.GetType("UnderrailBalance.Plugin.FirearmExtraPatch",false)!=null).GetType("UnderrailBalance.Plugin.FirearmExtraPatch");
                        double effective=Convert.ToDouble(extra.GetMethod("OptimalRange",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new[]{d}));
                        if(Math.Abs(effective-expectedOptimal)>1e-4)throw new InvalidOperationException("Effective range mismatch "+spec[1]);
                    }
                    if(live)
                    {
                    var body=Activator.CreateInstance(T("ecs"));
                    Map(0x0600bef2,"be029b6012a5dd66323e7d15c8a04001554976be4cbf4089e09c6890138abc01","cq4","g").Invoke(null,new[]{body,weapon,livePlayer});
                    string tooltip=(string)M(T("ecs"),"a").Invoke(body,null);
                    var match=System.Text.RegularExpressions.Regex.Match(tooltip,@"Range:\s*(\d+(?:[.,]\d+)?)");
                    if(!match.Success||Math.Abs(double.Parse(match.Groups[1].Value.Replace(',','.'),System.Globalization.CultureInfo.InvariantCulture)-expectedMax)>1e-4)throw new InvalidOperationException("Maximum tooltip mismatch: "+tooltip);
                    var opt=System.Text.RegularExpressions.Regex.Match(tooltip,@"\(optimal:\s*(\d+(?:[.,]\d+)?)\)");
                    if(expectedOptimal>0&&Math.Abs(expectedOptimal-expectedMax)>1e-4&&(!opt.Success||Math.Abs(double.Parse(opt.Groups[1].Value.Replace(',','.'),System.Globalization.CultureInfo.InvariantCulture)-expectedOptimal)>1e-4))throw new InvalidOperationException("Optimal tooltip mismatch: "+tooltip);
                    }
                    if(V(d,"ad")!=rawMax||V(d,"h")!=rawOptimal)throw new InvalidOperationException("Stored range changed");
                }
                string Effects(object definition)=>string.Join("|",((IList)M(T("bke"),"aa").Invoke(definition,null)).Cast<object>().Select(x=>effectType.GetField("b",BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic).GetValue(x)));
                string Sig(object item)
                {
                    var d=def.GetValue(item,null);
                    return string.Join("|",new[]{"ab","ai","y","aj","v","f","k","ad","h"}.Select(n=>V(d,n)))+"|"+Effects(d)+"|"+M(T("bk3"),"a3").Invoke(d,null);
                }
                int CombatAp(object weapon,int dex,bool gunslinger)
                {
                    var actor=Activator.CreateInstance(T("efk"));
                    var abilities=T("efk").GetProperty("BaseAbilities").GetValue(actor,null);
                    SetNativeStat(M(T("bn2"),"b",typeof(string)).Invoke(abilities,new object[]{"Dexterity"}),dex);
                    var defaults=(IDictionary)T("efk").GetProperty("DefaultWeapons").GetValue(actor,null);
                    foreach(var key in Enum.GetValues(defaults.GetType().GetGenericArguments()[0]))defaults[key]=weapon;
                    var offense=T("efk").GetProperty("Offense").GetValue(actor,null);
                    M(T("dcu"),"o").Invoke(offense,null);
                    if(gunslinger)
                    {
                        var effects=(IList)M(T("dtc"),"cy",T("efk")).Invoke(Activator.CreateInstance(T("dtc")),new[]{actor});
                        var context=Activator.CreateInstance(T("ll"),new[]{actor});
                        foreach(var effect in effects)M(T("d3e"),"a",T("ll")).Invoke(effect,new[]{context});
                    }
                    return (int)offenseAp.Invoke(offense,null);
                }
                var vanillaPart=crossbow?"PneumaticReloader":energy?"SmartModule":"xpbl\\ShotgunChoke";
                var fullParts=crossbow?new[]{"CrossbowSuperString","Scope","ReflexSight","LaserSight","RapidReloader"}:energy?new[]{"SmartModule","CircularWaveAmplifier","LaserSight","ReflexSight","RapidReloader"}:
                    new[]{"xpbl\\ShotgunChoke","xpbl\\ShotgunTubeExtension","VerticalForegrip","LaserSight","RapidReloader"};
                var cases=new List<string[]>{new string[0],new[]{vanillaPart}};
                if(expanded)cases.AddRange(new[]{new[]{"LaserSight"},new[]{"ReflexSight"},new[]{"RapidReloader"},new[]{"LaserSight","ReflexSight","RapidReloader"},fullParts});
                if(expanded&&crossbow)cases.Add(new[]{"CrossbowSuperString","Scope","ReflexSight","LaserSight","PneumaticReloader"});
                foreach(var parts in cases)
                {
                    var weapon=Make(parts);
                    var gap=Make(parts,true);
                    if(Sig(weapon)!=Sig(gap))throw new InvalidOperationException("Noncontiguous recipe changed stats "+spec[1]);
                    VerifyRange(weapon);
                    var d=def.GetValue(weapon,null);
                    var props=M(T("bk3"),"a7").Invoke(d,null);
                    var components=(IList)props.GetType().GetProperty("Item").GetValue(props,new object[]{"Components"});
                    if(components.Count!=(crossbow?1:energy?3:2)+parts.Length)throw new InvalidOperationException("Missing component provenance");
                    var serializer=T("eoq");
                    var save=serializer.GetMethod("SerializeToBinary").MakeGenericMethod(T("coh"));
                    var deserialize=serializer.GetMethod("DeserializeFromBinary").MakeGenericMethod(T("coh"));
                    long version=(long)T("eh9").GetField("c").GetValue(null);
                    using(var data=(Stream)save.Invoke(null,new[]{weapon,null,null,(object)version,true,true}))
                    {
                        var restored=deserialize.Invoke(null,new object[]{data,null,true,true});
                        if(Sig(restored)!=Sig(weapon))throw new InvalidOperationException("Weapon roundtrip changed stats");
                        VerifyRange(restored);
                    }
                                        var ap5=CombatAp(weapon,5,false);
                    var ap15=CombatAp(weapon,15,false);
                    var gunslinger=CombatAp(weapon,15,true);
                    bool rapid=parts.Contains("RapidReloader");
                    if(rapid&&!Effects(d).Split('|').Contains("rapidReload"))throw new InvalidOperationException("Missing rapid effect");
                    if(spec[1]=="ElectroshockGenerator"&&!Effects(d).Split('|').Contains("ElectroboltChain"))throw new InvalidOperationException("Missing native electroshock effect");
                    if(stage=="ap")
                    {
                        int expected=18; if(crossbow&&parts.Contains("PneumaticReloader"))expected-=4;
                        if(spec[1]=="xpbl\\ShotgunFrame1"&&parts.Contains("VerticalForegrip"))expected-=5;
                        if(rapid)expected-=Math.Max(1,(int)(expected*.2));
                        if(ap5!=expected||ap15!=(int)(expected*.7)||gunslinger!=Math.Max(5,ap15-3))
                            throw new InvalidOperationException("AP stack mismatch "+spec[1]+" "+string.Join("/",parts)+": "+ap5+"/"+ap15+"/"+gunslinger+" expected base "+expected);
                    }
                    rows.Add(new{family=spec[0],model=spec[1],quality,parts=string.Join("/",parts),storedAp=V(d,"v"),precision=V(d,"ab"),move=V(d,"aj"),crit=V(d,"ai"),critBonus=V(d,"y"),effects=Effects(d),components=components.Count,
                        rawMaximum=V(d,"ad"),rawOptimal=V(d,"h"),ap5,ap15,gunslinger});
                }
                if(expanded)Make(new[]{"RapidReloader","RapidReloader"},false,true);
                else
                {
                    var filter=T("cgo").GetFields(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic).Single(f=>f.FieldType.FullName=="cb6");
                    if((bool)M(T("cb6"),"ahb",T("coh")).Invoke(filter.GetValue(slots["enhancement1"]),new[]{Load("Weapons\\RapidReloader",40)}))
                        throw new InvalidOperationException("Vanilla rapid reloader was allowed in the slot.");
                }
            }
            return Json(new{ok=true,suite="extended-crafting",rows});
        }
    }
}
