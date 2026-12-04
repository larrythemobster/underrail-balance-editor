using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using HarmonyLib;

namespace UnderrailBalance.Testing
{
    public sealed partial class Runner
    {
        private static string SuperStringRegression()
        {
            if(testGameData==null) throw new InvalidOperationException("Disposable session required.");
            var mode=Environment.GetEnvironmentVariable("UBE_SUPER_STRING_MODE");
            if(!new[]{"vanilla","percent","absolute"}.Contains(mode)) throw new InvalidOperationException("Unknown mode.");
            var load=Map(0x06002f06,"f52076103604d3449ee9a0063df407c930b7d00594ebd01c32ed349ebeb593b4","zp","a");
            var craft=Map(0x060097d2,"0232b5bdb256d2366484995aa3803ceb4452f85a26c0813065a98b2e588d6164","cwp","a");
            var tip=Map(0x0600bef2,"be029b6012a5dd66323e7d15c8a04001554976be4cbf4089e09c6890138abc01","cq4","g");
            var calc=Map(0x06009d2b,"443c6e14d06abc683f8ea39fd508fc34133acb8704963688d482685c5f834029","euf","a");
            var definition=T("coh").GetProperty("Definition");
            var getDamage=game.ResolveMethod(0x06008973);
            var part=load.Invoke(null,new object[]{"Weapons\\CrossbowSuperString"});
            var props=M(T("bk3"),"a7").Invoke(definition.GetValue(part,null),null);
            var getter=props.GetType().GetMethods().Single(m=>m.Name=="GetPrimitivePropertyValue"&&m.IsGenericMethodDefinition&&m.GetParameters().Length==2);
            float modifier=(float)getter.MakeGenericMethod(typeof(float)).Invoke(props,new object[]{"DamageModifier",(float?)1f});
            if(modifier<=1)throw new InvalidOperationException("Super String has no damage bonus.");
            var patched=Harmony.GetPatchInfo(calc);
            var owners=patched==null?new string[0]:patched.Owners.ToArray();
            var rows=new List<object>();
            var serializer=T("eoq");
            var save=serializer.GetMethod("SerializeToBinary").MakeGenericMethod(T("coh"));
            var reload=serializer.GetMethod("DeserializeFromBinary").MakeGenericMethod(T("coh"));
            long version=(long)T("eh9").GetField("c").GetValue(null);
            var dir=Path.Combine(testGameData,"Saves","super-string-items");
            Directory.CreateDirectory(dir);
            var ammo=Enum.Parse(T("TimelapseVertigo.Rules.Items.AmmoType"),"Bolts");
            foreach(int model in Enumerable.Range(1,5))
            foreach(int quality in new[]{20,40,60,100})
            foreach(var spec in new[]{
                new{label="plain",parts=new string[0]},
                new{label="super",parts=new[]{"CrossbowSuperString"}},
                new{label="scope",parts=new[]{"ReflexSight"}},
                new{label="super+scope",parts=new[]{"CrossbowSuperString","ReflexSight"}},
                new{label="super+reloader",parts=new[]{"PneumaticReloader","CrossbowSuperString"}}})
            {
                var recipe=Activator.CreateInstance(T("bg"));
                var slots=(IDictionary)T("cwp").GetProperty("Slots").GetValue(recipe,null);
                var input=(IDictionary)Activator.CreateInstance(typeof(Dictionary<,>).MakeGenericType(typeof(string),T("coh")));
                foreach(string key in slots.Keys)input.Add(key,null);
                input["basicParts"]=load.Invoke(null,new object[]{"Weapons\\CrossbowParts"+model});
                T("fv").GetProperty("QualityLevel").SetValue(input["basicParts"],quality,null);
                for(int i=0;i<spec.parts.Length;i++)input["enhancement"+(i+1)]=load.Invoke(null,new object[]{"Weapons\\"+spec.parts[i]});
                var result=craft.Invoke(recipe,new[]{null,input});
                var item=M(T("cfe"),"a").Invoke(result,null);
                if(item==null||!(bool)T("cfe").GetField("d").GetValue(result))throw new InvalidOperationException("Craft failed: "+spec.label+" "+T("cfe").GetField("e").GetValue(result));
                Func<object,string> raw=w=>((IList)getDamage.Invoke(definition.GetValue(w,null),null))[0].ToString();
                Func<object,string> visual=w=>(string)M(T("bk3"),"a3").Invoke(definition.GetValue(w,null),null);
                Func<object,string> tooltip=w=>{
                    var body=Activator.CreateInstance(T("ecs"));
                    tip.Invoke(null,new[]{body,w,null});
                    var s=(string)M(T("ecs"),"a").Invoke(body,null);
                    var match=Regex.Match(s,@"Damage:\s*(\d+)-(\d+)\s*\(Mechanical\)");
                    if(!match.Success)throw new InvalidOperationException("No mechanical tooltip range: "+s);
                    return match.Groups[1].Value+"-"+match.Groups[2].Value;
                };
                Func<object,int[]> hits=w=>{
                    var actor=Activator.CreateInstance(T("efk"));var target=Activator.CreateInstance(T("efk"));
                    var defaults=(IDictionary)T("efk").GetProperty("DefaultWeapons").GetValue(actor,null);
                    foreach(var key in Enum.GetValues(defaults.GetType().GetGenericArguments()[0]))defaults[key]=w;
                    M(T("dcu"),"o").Invoke(T("efk").GetProperty("Offense").GetValue(actor,null),null);
                    return new[]{0.0,0.5,1.0}.Select(roll=>{
                        var hit=calc.Invoke(null,new object[]{actor,target,3.0,Activator.CreateInstance(T("cmn")),-10.0,1.0,false,ammo,false,1.0,true,w,null,false,roll});
                        if(!(bool)T("cwt").GetField("b").GetValue(hit)||(bool)T("cwt").GetField("e").GetValue(hit))throw new InvalidOperationException("Expected forced noncritical bolt hit.");
                        var damages=((IEnumerable)T("cwt").GetField("f").GetValue(hit)).Cast<object>().ToArray();
                        var entry=damages.Single(d=>d.GetType().GetProperty("DamageType").GetValue(d,null).ToString()=="Mechanical");
                        return (int)entry.GetType().GetProperty("Amount").GetValue(entry,null);
                    }).ToArray();
                };
                string before=raw(item),display=tooltip(item),id=visual(item);
                var combat=hits(item);
                var path=Path.Combine(dir,model+"-"+quality+"-"+spec.label+".bin");
                using(var data=(Stream)save.Invoke(null,new[]{item,null,null,(object)version,true,true}))
                using(var file=File.Create(path)){data.Position=0;data.CopyTo(file);}
                object restored;
                using(var file=File.OpenRead(path)) restored=reload.Invoke(null,new object[]{file,null,true,true});
                if(raw(restored)!=before||visual(restored)!=id||tooltip(restored)!=display||!hits(restored).SequenceEqual(combat)||raw(item)!=before)
                    throw new InvalidOperationException("Roundtrip changed weapon: "+id+" Q"+quality+" "+spec.label);
                rows.Add(new {model,quality,attachment=spec.label,visual=id,stored=before,tooltip=display,combat,roundtrip=true});
            }
            return Json(new{ok=true,suite="super-string",mode,modifier,owners,results=rows});
        }
    }
}
