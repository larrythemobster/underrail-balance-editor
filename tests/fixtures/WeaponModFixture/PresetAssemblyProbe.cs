using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using BepInEx;
using HarmonyLib;
using UnderrailBalance.Plugin;

namespace WeaponModFixture
{
    internal static class PresetAssemblyProbe
    {
        private static void Check(bool ok,string message){if(!ok)throw new InvalidOperationException(message);}
        private static Dictionary<string,object> Json(string path)=>(Dictionary<string,object>)new JavaScriptSerializer{MaxJsonLength=1048576}.DeserializeObject(File.ReadAllText(path));
        private static string Str(Dictionary<string,object> d,string key)=>d[key] as string;
        private static int Num(Dictionary<string,object> d,string key)=>Convert.ToInt32(d[key]);
        private static int[] Bounds(string text)
        {
            var m=Regex.Match(text,@"^(\d+)-(\d+) Mechanical$");
            Check(m.Success,"Expected native single mechanical damage range");
            return new[]{int.Parse(m.Groups[1].Value),int.Parse(m.Groups[2].Value)};
        }
        private static int Scaled(int raw,int wanted,int reference)=>reference==0?raw+wanted:(int)Math.Round((double)raw*wanted/reference,MidpointRounding.AwayFromZero);
        internal static void Run()
        {
            string root=AppDomain.CurrentDomain.BaseDirectory;
            var bundle=(Dictionary<string,object>)Json(Path.Combine(root,"preset.json"))["profiles"];
            string profile=Str(bundle,"firearms");
            var expected=new Dictionary<string,Dictionary<string,int>>(StringComparer.Ordinal);
            Dictionary<string,int> section=null;
            foreach(string line in profile.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries))
            {
                if(line=="schemaVersion=1")continue;
                if(line.StartsWith("[")){section=new Dictionary<string,int>();expected.Add(line.Substring(1,line.Length-2),section);continue;}
                var kv=line.Split('=');section.Add(kv[0],int.Parse(kv[1]));
            }
            var refs=new Dictionary<string,Dictionary<string,object>>();
            var catalogPath=Path.Combine(root,"weapon-catalog.json");
            foreach(var row in ((object[])Json(catalogPath)["results"]).Cast<Dictionary<string,object>>())
            {
                string model=Str(row,"model"),subtype=Str(row,"subtype"),visual=Str(row,"visual");
                if(model==null)continue;
                string key=model=="additional"?CraftedSelector.Key(subtype,visual):"variant:"+model+"@"+subtype;
                if(key!=null&&expected.ContainsKey(key)&&!refs.ContainsKey(key))refs.Add(key,row);
            }
            Check(refs.Count==expected.Count,"Missing preset reference");
            var gamePath=Path.Combine(root,"underrail.exe");Assembly.LoadFrom(gamePath);
            Paths.SetExecutablePath(gamePath);
            var build=SteamBuild.Resolve(gamePath);var module=build.GetDamage.Module;
            File.Copy(catalogPath,Path.Combine(Paths.ConfigPath,"underrailbalance.weapon-catalog.json"),true);
            File.WriteAllText(Path.Combine(Paths.ConfigPath,"underrailbalance.firearms.cfg"),profile);
            var plugin=new PistolPlugin();plugin.Load();
            Check(Harmony.GetPatchInfo(module.ResolveMethod(0x06009d27))?.Owners.Contains(plugin.HarmonyInstance.Id)==true,"Native weapon patch not installed");
            var type=build.GetDamage.DeclaringType;var subtypeMethod=(MethodInfo)module.ResolveMethod(0x06008963);
            var setSubtype=type.GetMethod("a",new[]{subtypeMethod.ReturnType});
            var enumType=Nullable.GetUnderlyingType(subtypeMethod.ReturnType);
            var setVisual=module.ResolveMethod(0x060089df);
            var read=typeof(PistolReadPatch).GetMethod("ReadDamage",BindingFlags.Static|BindingFlags.NonPublic).MakeGenericMethod(build.RangeConstructor.DeclaringType);
            var readAp=typeof(PistolReadPatch).GetMethod("ReadAp",BindingFlags.Static|BindingFlags.NonPublic);
            var field=type.GetField("d",BindingFlags.NonPublic|BindingFlags.Instance);
            int tested=0,settings=0;
            Action<string,string,string,int[],int> check=(key,visual,subtype,raw,ap)=>{
                var opts=expected[key];var baseline=Bounds(Str(refs[key],"damage"));
                var def=FormatterServices.GetUninitializedObject(type);
                var original=(IList)Activator.CreateInstance(build.GetDamage.ReturnType);
                var entry=build.RangeConstructor.Invoke(new[]{build.Mechanical,(object)raw[0],raw[1]});
                original.Add(entry);field.SetValue(def,original);
                setSubtype.Invoke(def,new[]{Enum.Parse(enumType,subtype)});
                setVisual.Invoke(def,new object[]{visual});build.SetAttackAp.Invoke(def,new object[]{ap});
                var rule=PistolReadPatch.RuleFor(def);Check(rule!=null,"Missing rule "+key);
                var values=new Dictionary<string,int?>{{"damageMin",rule.DamageMin},{"damageMax",rule.DamageMax},{"baseAttackAp",rule.BaseAttackAp},{"criticalChance",rule.CriticalChance},{"criticalDamageBonus",rule.CriticalBonus},{"precisionBonus",rule.PrecisionBonus},{"optimalRangePercent",rule.OptimalRangePercent},{"burstPrecision",rule.BurstPrecision},{"extraBurstRounds",rule.ExtraBurstRounds},{"reloadCostPercent",rule.ReloadCostPercent},{"damagePercent",rule.DamagePercent}};
                foreach(var option in opts)Check(values[option.Key]==option.Value,"Lost setting "+key+"/"+option.Key);
                int lo=opts.ContainsKey("damageMin")?Scaled(raw[0],opts["damageMin"],baseline[0]):raw[0];
                int hi=opts.ContainsKey("damageMax")?Scaled(raw[1],opts["damageMax"],baseline[1]):raw[1];
                if(lo>hi){if(opts.ContainsKey("damageMax"))lo=hi;else hi=lo;}
                var want=build.RangeConstructor.Invoke(new[]{build.Mechanical,(object)lo,hi});
                var actual=(IList)read.Invoke(null,new[]{def});
                Check(want.Equals(actual[0]),"Native read mismatch "+key+" "+raw[0]+"-"+raw[1]+" expected "+lo+"-"+hi);
                Check((int)readAp.Invoke(null,new[]{def})==(opts.ContainsKey("baseAttackAp")?opts["baseAttackAp"]:ap),"AP mismatch "+key);
                Check(ReferenceEquals(build.GetDamage.Invoke(def,null),original)&&entry.Equals(original[0])&&(int)build.GetAttackAp.Invoke(def,null)==ap,"Original definition modified");
                tested++;
            };
            foreach(var kv in refs)
            {
                var row=kv.Value;
                check(kv.Key,Str(row,"visual"),Str(row,"subtype"),Bounds(Str(row,"damage")),Num(row,"ap"));
                settings+=expected[kv.Key].Count;
            }
            var matrix=Json(Path.Combine(root,"matrix.json"));
            Check(Equals(matrix["ok"],true)&&Equals(matrix["suite"],"matrix"),"Invalid baseline matrix");
            foreach(var row in ((object[])matrix["results"]).Cast<Dictionary<string,object>>())
            {
                var key=refs.Where(k=>Str(k.Value,"visual")==Str(row,"key")&&Str(k.Value,"subtype")==Str(row,"subtype")).Select(k=>k.Key).Single();
                check(key,Str(row,"key"),Str(row,"subtype"),Bounds(Str(row,"storedDamage")),Num(row,"storedAp"));
            }
            PistolReadPatch.Uninstall(plugin.HarmonyInstance);
            Console.WriteLine("PresetAssemblyProbe passed: "+settings+" settings across "+expected.Count+" variants; "+tested+" exact-assembly read cases.");
        }
    }
}
