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
        private static int snipeDelayMs;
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
        private static readonly ReadSite SnipeDesc=new ReadSite(0x0600A9E3,"2d2337664f24d1fc7822795120c82ec6a90b5e6dab3d2195ab782562a5fa0400","bbn","at");
        private static readonly ReadSite SnipeEffect=new ReadSite(0x0600B279,"2f7489c008a8f8efdedee8c8dcbb3d20dcc7a3b033050b174eace16a512bb5ad","cit","a");
        private static readonly ReadSite SnipeCooldown=new ReadSite(0x0600B277,"8829373b4ea1bf9e2535868680740b44898d438895fae7417b390e0c7fbd26f7","cit","bq");
        private static readonly ReadSite VersatilityDesc=new ReadSite(0x0600A110,"9d74250bb446c1d3de8ac4634984bc4a5fa9430f04373d74aad7a572b94f83a3","a3p","at");
        private static readonly ReadSite VersatilityEffect=new ReadSite(0x06008ED4,"8c379d18f2b2148e92803f993ccc548d49cffa0ac59f0a46f80294fcd92db24e","dtp","in");
        private static readonly ReadSite CriticalPowerDesc=new ReadSite(0x0600A03F,"e08932e76656a6cc3d3a455819b6fc1479c473f1dd07b4d98b1068f58d9e10a8","cd7","at");
        private static readonly ReadSite CriticalPowerEffect=new ReadSite(0x06008FF1,"db40e4c288623b1c8a576407239b33f8e6e82337b19bcda89e9718d9fde26211","ade","in");
        private static readonly ReadSite SuppressiveDesc=new ReadSite(0x0600A0A8,"6b569e91ed1d6ebe2baa89a34790f0b41d8374d0cdbe42160ae0ade8b30266af","be1","at");
        private static readonly ReadSite SuppressiveEffect=new ReadSite(0x06007A8C,"663d27c753ecc5ae3b5a480e9e6ba44f5c1560a67af8d7d5148eec2a2e23276d","avt","a");
        private static readonly ReadSite SuppressiveStatus=new ReadSite(0x06008CC7,"aa24c1f74f26f80b3e1a49e1bdf9f783fe48b98b75b6902821d95b5de2c04667","tz","b2");
        private static readonly ReadSite SpecOpsDesc=new ReadSite(0x0600A0AD,"aaf3da627d375d85696490011a3a6e702ab9e8e75f6533f72d742de4febc6ee7","m6","at");
        private static readonly ReadSite SpecOpsBurst=new ReadSite(0x0600B203,"7dc73878ca6cdb88820aef876d75422877fcf84dde76b1e201ffd9bcfa08f157","c91","hi");
        private static readonly ReadSite SpecOpsGrenade1=new ReadSite(0x0600BC56,"6e5dccf1ea6ca143c648aceb0bc4b75311a57634bafe1f50a3ee7f954fdbab6e","e0d","a");
        private static readonly ReadSite SpecOpsGrenade2=new ReadSite(0x0600BCA7,"5feb41e421e0fb08560debf633f3bb9b88dc47e5a3b526cfb4630a9efa27d50d","c0p","a");
        private static readonly ReadSite SprintDesc=new ReadSite(0x0600AA47,"3f30e2a7aeea571dfbb88306b138c678baab6e745ee88c3b68172e94a001614c","alw","at");
        private static readonly ReadSite PackRathoundDesc=new ReadSite(0x0600A076,"efcf8cfdcb89ece46ead1a5903a993158cd603964529af8cb74d71baf75c45f4","bnj","at");
        private static readonly ReadSite PackRathoundEffect=new ReadSite(0x0600A077,"3fc25655f33a0787110300b75e01b86b695ff96018043885caa0d4fd2dd2fb0a","bnj","cy");
        private static readonly ReadSite NimbleDesc=new ReadSite(0x0600A28C,"0e64f20521f5fbec3ec7aa85355cbdc372fe5749e33adf9d1df85e7410c2539f","enb","at");
        private static readonly ReadSite NimbleEffect=new ReadSite(0x0600A28B,"c66a31a7fab3aab859be16b7c5bc8453fbb345490abcb1a1295e4851756e4c00","enb","cy");
        private static readonly NumericMapping[] NumericMappings={
            new NumericMapping("interloperStealthPenalty","aiy","b0",.3f,n=>n/100f,new ReadSite(0x0600A9FD,"297f1846a8f29beab330fb8b5ddd3105c72c649bbf8ca0b06edb1632f96eec89","c4y","at"),new ReadSite(0x0600B5E4,"ca506321ec732279207cce77cab20654efe0a77a65ea9d2a6ba02cb052c569dd","e5b","b")),
            new NumericMapping("interloperRetainedMovement","aiy","b2",15,n=>n,new ReadSite(0x0600A9FD,"297f1846a8f29beab330fb8b5ddd3105c72c649bbf8ca0b06edb1632f96eec89","c4y","at"),new ReadSite(0x0600B5E5,"d0ba04ff0a92b96a5c3695f90a6c54b8670be8c1f484999f9203311d7741330e","e5b","a")),
            new NumericMapping("fastMetabolismHealing","b8s","a",.25d,n=>n/100d,new ReadSite(0x0600A016,"3b379944b969534fecd48d13d390e2bc21f457ecf637c12ed4faf2a91f12e857","b8s","at"),new ReadSite(0x0600A017,"b7b0449b5e7e914a3ea197c8769fa3fb1b728cb97cff0c3528879a938edae42d","b8s","cy")),
            new NumericMapping("blitzAp","cn3","d",20,n=>n,new ReadSite(0x06009E4E,"38a9ff479818d69841137ee0433534723e844b4df747955423d451a8ad2908db","bk8","at"),new ReadSite(0x0600B4A2,"c9f224a9792ebdd1e281e089ac5840298cc44031d567e6344d7ebbef7e60cc8a","cn3","a")),
            new NumericMapping("blitzCooldown","cn3","b",10,n=>n,new ReadSite(0x06009E4E,"38a9ff479818d69841137ee0433534723e844b4df747955423d451a8ad2908db","bk8","at"),new ReadSite(0x0600B49E,"f9a88642b3daf78d98982d13a86b51f90da0ec30a21ddb78dbc2ec251ffe9e19","cn3","bq")),
            new NumericMapping("sprintMovement","bbc","e",30,n=>n,SprintDesc,new ReadSite(0x0600B63A,"09cfb9dab11955fd9c1f5fc89d8048e4f95d5dc5be1e7494db457af9166eda83","bbc","b")),
            new NumericMapping("sprintDuration","bbc","f",7000,n=>n*1000,SprintDesc,new ReadSite(0x0600B639,"374ae37b9b3b5c7385bf7400d2bcc4c569f26647055b932c6a731584f5685a74","bbc","bo"),new ReadSite(0x0600B63D,"abe300e13cdd734fe3909956a9a8da22b09f69c40508849c1523e1b51a7f9236","bbc","a")),
            new NumericMapping("sprintCooldown","bbc","d",50000,n=>n*5000,SprintDesc,new ReadSite(0x0600B63B,"6dba817c1e259e88aef6ff6523614a6ede509447b58f59f70a0d764b2c6d17e0","bbc","bq")),
            new NumericMapping("packRathoundCapacity","bnj","a",50,n=>n,PackRathoundDesc,PackRathoundEffect),
            new NumericMapping("nimblePenaltyReduction","enb","b",.15d,n=>n/100d,NimbleDesc,NimbleEffect),
            new NumericMapping("nimbleDefenseBonus","enb","a",.15d,n=>n/100d,NimbleDesc,NimbleEffect),
            new NumericMapping("bulletTimeReduction","cyc","c",.3d,n=>n/100d,BulletTimeDescription,new ReadSite(0x0600B299,"7bf6ba3e1c19162096a7af0689fdcd36f3157e58d64955870da649fa22c60078","cyc","a")),
            new NumericMapping("bulletTimeCooldown","cyc","b",10,n=>n,BulletTimeDescription,new ReadSite(0x0600B296,"4a83fa9fd7c5e3ee71685aab43b8be09012344c809786dd52dfcde370ea5ca30","cyc","bq")),
            new NumericMapping("gunslingerApReduction","dtc","a",3,n=>n,GunslingerDescription,GunslingerEffect),
            new NumericMapping("gunslingerInitiative","dtc","b",7,n=>n,GunslingerDescription,GunslingerEffect),
            new NumericMapping("snipeDamagePercent","cit","c",1.25d,n=>n/100d-1,SnipeDesc,SnipeEffect),
            new NumericMapping("snipeStealthPercent","cit","d",.01d,n=>n/100d,SnipeDesc,SnipeEffect),
            new NumericMapping("snipeCooldown","cit","b",15000,n=>n*5000,SnipeDesc,SnipeCooldown),
            new NumericMapping("versatilityPercent","a3p","a",.6d,n=>n/100d,VersatilityDesc,VersatilityEffect),
            new NumericMapping("criticalPowerStep","cd7","b",.01d,n=>n/100d,CriticalPowerDesc,CriticalPowerEffect),
            new NumericMapping("criticalPowerThreshold","cd7","c",1d,n=>n/100d,CriticalPowerDesc,CriticalPowerEffect),
            new NumericMapping("criticalPowerBonus","cd7","a",.01d,n=>n/100d,CriticalPowerDesc,CriticalPowerEffect),
            new NumericMapping("suppressiveAccuracy","be1","a",.1d,n=>n/100d,SuppressiveDesc,SuppressiveEffect,SuppressiveStatus),
            new NumericMapping("suppressiveAp","be1","b",5,n=>n,SuppressiveDesc,SuppressiveEffect,SuppressiveStatus),
            new NumericMapping("suppressiveMovement","be1","c",10,n=>n,SuppressiveDesc,SuppressiveEffect,SuppressiveStatus),
            new NumericMapping("suppressiveDuration","be1","d",1,n=>n,SuppressiveDesc,SuppressiveEffect,SuppressiveStatus),
            new NumericMapping("specOpsBurstReduction","m6","a",1d,n=>n/100d,SpecOpsDesc,SpecOpsBurst),
            new NumericMapping("specOpsGrenadeReduction","m6","b",1,n=>n,SpecOpsDesc,SpecOpsGrenade1,SpecOpsGrenade2)
        };
        internal static void Install(Harmony harmony,Module module,FeatSettings settings,List<MethodInfo> patched)
        {
            Changes.Clear();SharpshooterWeapons.Clear();rifleMethod=null;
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
            bool weaponOverride=Rules.Any(r=>r.Feat=="b03"&&WeaponToggle(r)&&settings.Has(r.Key));
            if(settings.Has("sharpshooterBonus")||weaponOverride)
            {
                var effect=Map(0x0600AA1B,"6c0abf1587ac0bb13a6fcf417288a883978a44476514028d034e70082c28a648","b03","cy");
                Add("sharpshooterBonus","b03","a",.3f,n=>n/100f,effect,Map(0x0600AA1A,"546d8653c9fb9b904fc4a2950b7e65505a019df3ad457d568d051bca69e0146c","b03","at"));
                if(weaponOverride)
                {
                    foreach(var r in Rules.Where(r=>r.Feat=="b03"&&WeaponToggle(r)))SharpshooterWeapons.Add(r.Key,settings.Get(r.Key,r.Original)==1);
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
            if(settings.Has("snipeFiringDelayMs") && settings.Get("snipeFiringDelayMs",4000)!=4000)
            {
                var delay=Map(0x0600B27B,"40f0a0734cec19ae80ca1c6f2170a2def91d0833dc5b1f2b442cdb02d1cc1360","cit","br");
                if(delay.ReturnType!=typeof(int)||delay.GetParameters().Length!=1)throw new InvalidDataException("Unexpected Snipe preparation delay signature.");
                snipeDelayMs=settings.Get("snipeFiringDelayMs",4000);
                patched.Add(delay);
                harmony.Patch(delay,postfix:new HarmonyMethod(typeof(FeatEffects).GetMethod(nameof(SnipeDelay),BindingFlags.Static|BindingFlags.NonPublic)));
            }
            if(settings.Has("interloperStealthPenalty"))
            {
                var penalty=Map(0x0600B5E4,"ca506321ec732279207cce77cab20654efe0a77a65ea9d2a6ba02cb052c569dd","e5b","b");
                patched.Add(penalty);
                harmony.Patch(penalty,postfix:new HarmonyMethod(typeof(FeatEffects).GetMethod(nameof(ClampStealthPenalty),BindingFlags.Static|BindingFlags.NonPublic)));
            }
            GunslingerEligibility.Install(harmony,module,settings,patched);
            BulletTimeEligibility.Install(harmony,module,settings,patched);
            SpecialTacticsCombat.Install(harmony,module,settings,patched);
        }
        private static void SnipeDelay(ref int __result){__result=snipeDelayMs;}
        private static void ClampStealthPenalty(ref double __result){__result=Math.Max(0,__result);}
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
