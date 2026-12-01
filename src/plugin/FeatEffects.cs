using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace UnderrailBalance.Plugin
{
    internal static partial class FeatEffects
    {
        private static readonly Dictionary<MethodBase,Dictionary<FieldInfo,object>> Changes=new Dictionary<MethodBase,Dictionary<FieldInfo,object>>();
        private static MethodInfo rifleMethod,category,subtype;
        private static readonly Dictionary<string,bool> SharpshooterWeapons=new Dictionary<string,bool>(StringComparer.Ordinal);
        private sealed class ReadSite
        {
            internal readonly int Token;
            internal readonly string Hash,Type,Method;
            internal ReadSite(int token,string hash,string type,string method)
            {Token=token;Hash=hash;Type=type;Method=method;}
        }
        private sealed class NumericMapping
        {
            internal readonly string Key,Type,Field;
            internal readonly object Original;
            internal readonly Func<int,object> Convert;
            internal readonly ReadSite[] Sites;
            internal NumericMapping(string key,string type,string field,object original,Func<int,object> convert,params ReadSite[] sites)
            {Key=key;Type=type;Field=field;Original=original;Convert=convert;Sites=sites;}
        }
        private static readonly ReadSite BulletTimeDescription=new ReadSite(0x06009E07,"8e7b25c526770601a8b81883bc8a2837b52cf9871e9c311dfe8ebde80a53841d","q1","at");
        private static readonly ReadSite GunslingerDescription=new ReadSite(0x0600AA29,"97b2908b9e67136c791bed52e17d4a6706cb68b142fda729a61d9d0640bffb08","dtc","at");
        private static readonly ReadSite GunslingerEffect=new ReadSite(0x0600AA28,"0b85baa48c502a06b8977cfd7864ce51c921d2f9996acc0427471b2c6fa8f081","dtc","cy");
        private static readonly NumericMapping[] NumericMappings={
            new NumericMapping("bulletTimeReduction","cyc","c",.3d,n=>n/100d,BulletTimeDescription,new ReadSite(0x0600B299,"7bf6ba3e1c19162096a7af0689fdcd36f3157e58d64955870da649fa22c60078","cyc","a")),
            new NumericMapping("bulletTimeCooldown","cyc","b",10,n=>n,BulletTimeDescription,new ReadSite(0x0600B296,"4a83fa9fd7c5e3ee71685aab43b8be09012344c809786dd52dfcde370ea5ca30","cyc","bq")),
            new NumericMapping("gunslingerApReduction","dtc","a",3,n=>n,GunslingerDescription,GunslingerEffect),
            new NumericMapping("gunslingerInitiative","dtc","b",7,n=>n,GunslingerDescription,GunslingerEffect)
        };
        internal static void Install(Harmony harmony,Module module,FeatSettings settings,List<MethodInfo> patched)
        {
            var a=module.Assembly;
            MethodInfo Map(int token,string hash,string type,string name)
            {
                var m=SteamBuild.Verify(module,token,hash) as MethodInfo;
                if(m==null||m.DeclaringType.FullName!=type||m.Name!=name)throw new InvalidDataException("Unexpected feat effect mapping.");
                return m;
            }
            void Add(string key,string fieldType,string fieldName,object original,Func<int,object> convert,params MethodInfo[] methods)
            {
                if(!settings.Has(key))return;
                var field=a.GetType(fieldType,true).GetField(fieldName,BindingFlags.Static|BindingFlags.Public|BindingFlags.DeclaredOnly);
                if(field==null||!Equals(field.GetValue(null),original))throw new InvalidDataException("Unexpected original feat value: "+key);
                foreach(var method in methods)
                {
                    if(!Changes.TryGetValue(method,out var fields)){fields=new Dictionary<FieldInfo,object>();Changes.Add(method,fields);}
                    fields.Add(field,convert(settings.Values[key]));
                }
            }
            foreach(var mapping in NumericMappings)
            {
                if(!settings.Has(mapping.Key))continue;
                Add(mapping.Key,mapping.Type,mapping.Field,mapping.Original,mapping.Convert,
                    mapping.Sites.Select(site=>Map(site.Token,site.Hash,site.Type,site.Method)).ToArray());
            }
            if(settings.Has("aimedShotCooldown"))
                Add("aimedShotCooldown","e77","b",15000,n=>n*5000,Map(0x0600A9EB,"4c528ff3522636b04c3e8f6df094ef991e7cc2481b36ecda802e8dc0d4764398","avk","at"),Map(0x0600B289,"7b047c15d6d2be90ad33f99d538553a752e9297fbd32d565b043d5e5671d11a8","e77","bq"));
            if(settings.Has("rapidFireCooldown")||settings.Has("rapidFireApPercent"))
            {
                var description=Map(0x0600A00C,"5543632767778fc5aeb4c23a3b5ef18b5cd232a69b092754dff13d22c6e13ba5","elo","at");
                Add("rapidFireCooldown","uw","b",2,n=>n,description,Map(0x0600B0FC,"03c0eec502997c835969492b200aa73b7ce6bda2583ce604807da9128972949b","uw","bq"));
                Add("rapidFireApPercent","uw","c",1.5d,n=>n/100d,description,Map(0x0600B0FE,"48fa600d65431d5b1f005da60f088a32c1d5dcf93eb4b5badb1032c48d66d596","uw","cl"));
            }
            if(settings.Has("pointShotCooldown")||settings.Has("pointShotApPercent"))
            {
                var description=Map(0x0600A034,"c35f02fa48017c70466ce21df716cb8f716bd54b61157e048f4b67fdc44ad63d","cld","at");
                Add("pointShotCooldown","d5j","b",5000,n=>n*5000,description,Map(0x0600B10F,"65de71fe9ead84c9ca1d5e1f8a6be4f9a15c83ed01758b6d288f340d70c6c1a2","d5j","bq"));
                Add("pointShotApPercent","d5j","c",.5d,n=>n/100d,description,Map(0x0600B10E,"f79123894115c88c8447132b2737fe671098f56e6ed88eef8096e584a13cd685","d5j","a"));
            }
            bool weaponOverride=Rules.Any(r=>WeaponToggle(r)&&settings.Has(r.Key));
            if(settings.Has("sharpshooterBonus")||weaponOverride)
            {
                var effect=Map(0x0600AA1B,"6c0abf1587ac0bb13a6fcf417288a883978a44476514028d034e70082c28a648","b03","cy");
                Add("sharpshooterBonus","b03","a",.3f,n=>n/100f,effect,Map(0x0600AA1A,"546d8653c9fb9b904fc4a2950b7e65505a019df3ad457d568d051bca69e0146c","b03","at"));
                if(weaponOverride)
                {
                    foreach(var r in Rules.Where(WeaponToggle))SharpshooterWeapons.Add(r.Key,settings.Get(r.Key,r.Original)==1);
                    rifleMethod=effect;
                    var def=a.GetType("bke",true);
                    category=def.GetMethod("e",Type.EmptyTypes);subtype=def.GetMethod("ae",Type.EmptyTypes);
                    if(category.ReturnType.FullName!="btz"||!subtype.ReturnType.IsGenericType)throw new InvalidDataException("Unexpected weapon category mapping.");
                    if(!Changes.ContainsKey(effect))Changes.Add(effect,new Dictionary<FieldInfo,object>());
                }
            }
            if(settings.Has("recklessnessBonus")||settings.Has("recklessnessPenalty"))
            {
                var effect=Map(0x0600A28F,"3c2ebffc4dbc6363ef95f56463a5e2ab71ebf5574eb5af01bf1a82b097a1a88c","dfb","cy");
                var desc=Map(0x0600A290,"f77e22cc61b693d567442b582b6a1a8b3a7f7c532935ce472f7d5257d5a8b075","dfb","at");
                Add("recklessnessBonus","dfb","a",.07d,n=>n/100d,effect,desc);
                Add("recklessnessPenalty","dfb","b",.03d,n=>n/100d,effect,desc);
            }
            foreach(var method in Changes.Keys)
            {
                patched.Add((MethodInfo)method);
                harmony.Patch(method,transpiler:new HarmonyMethod(typeof(FeatEffects).GetMethod(nameof(Rewrite),BindingFlags.Static|BindingFlags.NonPublic)));
            }
        }
        private static int SharpshooterCategory(object def)
        {
            int native=Convert.ToInt32(category.Invoke(def,null));
            // Preserve original focus behavior for each original category.
            if(native==0)return SharpshooterWeapons["sharpshooterPistols"]?native:6;
            if(native==3)return SharpshooterWeapons["sharpshooterSnipers"]?native:6;
            if(native==5)return SharpshooterWeapons["sharpshooterCrossbows"]?native:6;
            string kind=subtype.Invoke(def,null)?.ToString()??"";
            // Route selected additional ranged families to the existing focused-ranged branch only.
            if(kind.StartsWith("AssaultRifle_",StringComparison.Ordinal)&&SharpshooterWeapons["sharpshooterRifles"])return 3;
            if(kind.StartsWith("Smg_",StringComparison.Ordinal)&&SharpshooterWeapons["sharpshooterSmgs"])return 3;
            if(kind.StartsWith("Shotgun_",StringComparison.Ordinal)&&SharpshooterWeapons["sharpshooterShotguns"])return 3;
            return native;
        }
        private static IEnumerable<CodeInstruction> Rewrite(IEnumerable<CodeInstruction> instructions,MethodBase __originalMethod)
        {
            var fields=Changes[__originalMethod];var seen=fields.Keys.ToDictionary(f=>f,f=>0);int categories=0;
            var result=instructions.ToList();
            foreach(var i in result)
            {
                if(i.opcode==OpCodes.Ldsfld&&i.operand is FieldInfo f&&fields.TryGetValue(f,out object value))
                {
                    seen[f]++;
                    i.opcode=value is int?OpCodes.Ldc_I4:value is float?OpCodes.Ldc_R4:OpCodes.Ldc_R8;
                    i.operand=value;
                }
                else if(__originalMethod==rifleMethod&&i.opcode==OpCodes.Callvirt&&Equals(i.operand,category))
                {
                    categories++;i.opcode=OpCodes.Call;i.operand=typeof(FeatEffects).GetMethod(nameof(SharpshooterCategory),BindingFlags.Static|BindingFlags.NonPublic);
                }
            }
            if(seen.Any(p=>p.Value==0)||(__originalMethod==rifleMethod&&categories!=1))throw new InvalidDataException("Unexpected feat effect reads.");
            return result;
        }
    }
}
