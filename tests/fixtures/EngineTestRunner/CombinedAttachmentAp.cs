using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace UnderrailBalance.Testing
{
    public sealed partial class Runner
    {
        private static string CombinedAttachmentAp()
        {
            var mode=Environment.GetEnvironmentVariable("UBE_COMBINED_AP_TEST_MODE");
            if(mode!="vanilla"&&mode!="tuned")throw new InvalidOperationException("Set UBE_COMBINED_AP_TEST_MODE to vanilla or tuned");
            int rate=mode=="vanilla"?20:50;
            int riflePenalty=mode=="vanilla"?1:3, sniperPenalty=mode=="vanilla"?5:15;
            var load=Map(0x06002f06,"f52076103604d3449ee9a0063df407c930b7d00594ebd01c32ed349ebeb593b4","zp","a");
            var craft=Map(0x060097d2,"0232b5bdb256d2366484995aa3803ceb4452f85a26c0813065a98b2e588d6164","cwp","a");
            var plugin=AppDomain.CurrentDomain.GetAssemblies().Single(a=>a.GetType("UnderrailBalance.Plugin.PistolReadPatch",false)!=null);
            var readAp=plugin.GetType("UnderrailBalance.Plugin.PistolReadPatch",true).GetMethod("ReadAp",BindingFlags.Static|BindingFlags.NonPublic);
            var rawAp=game.ResolveMethod(0x0600898f);
            var rawMaximum=game.ResolveMethod(0x06008978);var rawOptimal=game.ResolveMethod(0x0600897a);
            var extra=plugin.GetType("UnderrailBalance.Plugin.FirearmExtraPatch",true);
            var readOptimal=extra.GetMethod("OptimalRange",BindingFlags.Static|BindingFlags.NonPublic);
            var targeting=Map(0x060082f2,"e8a19a3d322e9bd5427be28a7c66f8d208f94db1ccf1ab6681997ac034ca988f","bon","f0");
            var rows=new List<object>();
            foreach(var spec in new[]{
                new{Recipe="dp",Frame="AssaultRifleFrame1",Caliber="762",Target=5,Bipod=true},
                new{Recipe="dp",Frame="AssaultRifleFrame1",Caliber="86",Target=10,Bipod=true},
                new{Recipe="dp",Frame="AssaultRifleFrame3",Caliber="9",Target=15,Bipod=true},
                new{Recipe="coo",Frame="SniperFrame1",Caliber="762",Target=25,Bipod=true},
                new{Recipe="coo",Frame="SniperFrame4",Caliber="762",Target=20,Bipod=false},
                new{Recipe="d81",Frame="SmgFrame1",Caliber="5",Target=8,Bipod=false},
                new{Recipe="ezh",Frame="PistolFrame2",Caliber="44",Target=24,Bipod=false}})
            foreach(int quality in new[]{20,40,60})
            {
                int original=0;
                var combinations=new List<string[]>{new string[0],new[]{"RapidReloader"}};
                if(spec.Bipod){combinations.Add(new[]{"Bipod"});combinations.Add(new[]{"Bipod","RapidReloader"});}
                foreach(var parts in combinations)
                {
                    var recipe=Activator.CreateInstance(T(spec.Recipe));
                    var slots=(IDictionary)T("cwp").GetProperty("Slots").GetValue(recipe,null);
                    var input=(IDictionary)Activator.CreateInstance(typeof(Dictionary<,>).MakeGenericType(typeof(string),T("coh")));
                    foreach(string key in slots.Keys)input.Add(key,null);
                    input["frame"]=load.Invoke(null,new object[]{"Weapons\\"+spec.Frame});
                    input["barrel"]=load.Invoke(null,new object[]{"Weapons\\Barrel"+spec.Caliber});
                    T("fv").GetProperty("QualityLevel").SetValue(input["frame"],quality,null);
                    if(spec.Recipe=="coo")input["scope"]=load.Invoke(null,new object[]{"Weapons\\Scope"});
                    for(int i=0;i<parts.Length;i++)input["enhancement"+(i+1)]=load.Invoke(null,new object[]{"Weapons\\"+parts[i]});
                    var result=craft.Invoke(recipe,new[]{null,input});
                    var item=M(T("cfe"),"a").Invoke(result,null);
                    if(item==null||!(bool)T("cfe").GetField("d").GetValue(result))throw new InvalidOperationException(spec.Frame+": "+T("cfe").GetField("e").GetValue(result));
                    var definition=T("coh").GetProperty("Definition").GetValue(item,null);
                    int native=(int)rawAp.Invoke(definition,null);
                    int actual=(int)readAp.Invoke(null,new[]{definition});
                    if(parts.Length==0)original=native;
                    int penalty=parts.Contains("Bipod")?(spec.Recipe=="coo"?sniperPenalty:riflePenalty):0;
                    // Derive expected values independently from native rule and
                    // explicit fixture settings, never from the plugin resolver.
                    int expectedNative=original-(parts.Contains("RapidReloader")?Math.Max(1,(int)(original*(rate/100.0))):0)+penalty;
                    int expected=spec.Target-(parts.Contains("RapidReloader")?Math.Max(1,(int)(spec.Target*(rate/100.0))):0)+penalty;
                    if(native!=expectedNative||actual!=Math.Max(1,expected))throw new InvalidOperationException(spec.Frame+" "+spec.Caliber+" Q"+quality+" "+string.Join("+",parts)+" native "+native+"/"+expectedNative+" edited "+actual+"/"+expected);
                    double originalMax=Convert.ToDouble(rawMaximum.Invoke(definition,null)),originalOptimal=Convert.ToDouble(rawOptimal.Invoke(definition,null));
                    double expectedMax=originalMax*(spec.Frame=="AssaultRifleFrame1"&&spec.Caliber=="762"?.5:1.5);
                    double expectedOptimal=Math.Min(expectedMax,Math.Max(.25,(originalOptimal>0?originalOptimal:originalMax)*1.25));
                    var actor=Activator.CreateInstance(T("efk"));
                    var defaults=(IDictionary)T("efk").GetProperty("DefaultWeapons").GetValue(actor,null);
                    foreach(var slot in Enum.GetValues(defaults.GetType().GetGenericArguments()[0]))defaults[slot]=item;
                    M(T("dcu"),"o").Invoke(T("efk").GetProperty("Offense").GetValue(actor,null),null);
                    var ctx=Activator.CreateInstance(T("eoj"),new[]{actor,item,item});
                    double observedMax=Convert.ToDouble(targeting.Invoke(Activator.CreateInstance(T("c91")),new[]{ctx}));
                    double observedOptimal=Convert.ToDouble(readOptimal.Invoke(null,new[]{definition}));
                    if(Math.Abs(observedMax-expectedMax)>1e-4||Math.Abs(observedOptimal-expectedOptimal)>1e-4)
                        throw new InvalidOperationException("Range inheritance or attachment mismatch "+spec.Frame+" "+spec.Caliber);
                    if(Convert.ToDouble(rawMaximum.Invoke(definition,null))!=originalMax||Convert.ToDouble(rawOptimal.Invoke(definition,null))!=originalOptimal)
                        throw new InvalidOperationException("Stored range changed");
                    rows.Add(new{frame=spec.Frame,caliber=spec.Caliber,quality,parts,native,actual,expected,originalMax,originalOptimal,observedMax,observedOptimal});
                }
            }
            return Json(new{ok=true,suite="combined-attachment-ap",mode,results=rows});
        }
    }
}