using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx;
using BepInEx.NET.Common;
using HarmonyLib;

namespace UnderrailBalance.Plugin
{
    [BepInPlugin("underrailbalance.taser","Underrail Balance: Taser","0.1.0")]
    public sealed class TaserPlugin:BasePlugin
    {
        private static Dictionary<string,int> rules;
        private static MethodInfo minimum,maximum,kind;
        private static ConstructorInfo range;
        private static readonly Dictionary<MethodBase,Tuple<FieldInfo,int,int>> reads=new Dictionary<MethodBase,Tuple<FieldInfo,int,int>>();
        public override void Load()
        {
            var patched=new List<MethodInfo>();
            try
            {
                var path=Path.Combine(Paths.ConfigPath,FishingSettings.FileName);
                if(!File.Exists(path))return;
                Dictionary<string,int> config;
                using(var file=File.OpenRead(path))config=FishingSettings.ReadFor(file,"taser");
                if(!config.Keys.Any(k=>k.StartsWith("taser",StringComparison.Ordinal)))return;
                var module=SteamBuild.Resolve(Paths.ExecutablePath).GetDamage.Module;
                Install(HarmonyInstance,module,config,patched);
                Log.LogInfo("Taser combat settings installed.");
            }
            catch(Exception error)
            {
                foreach(var target in patched)HarmonyInstance.Unpatch(target,HarmonyPatchType.All,HarmonyInstance.Id);
                Log.LogError("Taser settings not enabled: "+error);
            }
        }
        internal static void Install(Harmony harmony,Module module,Dictionary<string,int> config,List<MethodInfo> patched)
        {
            rules=config;reads.Clear();
            MethodInfo Map(int token,string hash,string type,string name)
            {
                var m=SteamBuild.Verify(module,token,hash) as MethodInfo;
                if(m==null||m.DeclaringType.FullName!=type||m.Name!=name)throw new InvalidDataException("Unexpected taser mapping.");
                return m;
            }
            void Patch(MethodInfo m,string name,bool transpiler=false)
            {
                var hook=typeof(TaserPlugin).GetMethod(name,BindingFlags.NonPublic|BindingFlags.Static);
                if(hook.IsGenericMethodDefinition)hook=hook.MakeGenericMethod(m.ReturnType);
                patched.Add(m);
                if(transpiler)harmony.Patch(m,transpiler:new HarmonyMethod(hook));
                else harmony.Patch(m,postfix:new HarmonyMethod(hook));
            }
            void Field(MethodInfo m,string name,int original,int count,int replacement)
            {
                var f=module.Assembly.GetType("esn",true).GetField(name,BindingFlags.Public|BindingFlags.Static|BindingFlags.DeclaredOnly);
                if(f==null||f.FieldType!=typeof(int)||(int)f.GetValue(null)!=original)throw new InvalidDataException("Unexpected taser constant.");
                reads.Add(m,Tuple.Create(f,count,replacement));Patch(m,nameof(Rewrite),true);
            }
            if(rules.ContainsKey("taserAp"))
                Patch(Map(0x0600ADE3,"e1ba0549466a6cf4c362f9486e044594f377313be63efcdfb9d2d592af523e48","esn","hi"),nameof(AP));
            if(rules.ContainsKey("taserEnergyPercent"))
                Patch(Map(0x0600ADE1,"91dfb5427f20e4aac8211854cb9dac619240962ca700b1370d18ab1a7ef0eea7","esn","a"),nameof(Energy));
            if(rules.ContainsKey("taserDamagePercent"))
            {
                var m=Map(0x0600ADE0,"a6264ce5ad0c8e0cf429b8db40b0b82884433d829ae2cfda6fefaa637ef07ffe","esn","b");
                minimum=Map(0x06009d95,"50b4bc3fcf9adfb83e035436a7fd94d71179645d14cf54dbc0adc57eed8e08fe","a1q","a");
                maximum=Map(0x06009d97,"4db8f7e463d4808d3a02ef16fbea069ed9ea15746bae20b3ac47bdb6a47a3aa4","a1q","b");
                kind=SteamBuild.Verify(module,0x06009d93,"de79ebc966f6e6ebb8a90ed76e92aa06172bea9303ed39e8c110f69821ce0f07") as MethodInfo;
                range=SteamBuild.Verify(module,0x06009d9c,"c1771a4502f804e1c77b1c41b2762206bc49c2a374782717bd62f1ce7383261d") as ConstructorInfo;
                if(range==null||range.DeclaringType!=m.ReturnType)throw new InvalidDataException("Unexpected taser range.");
                Patch(m,nameof(Damage));
            }
            if(rules.TryGetValue("taserCooldown",out int cd))
                Field(Map(0x0600ADDE,"b14945ea36e975bca2d2b268e40fc09f0495f9dad308b46fe26048985772ae00","esn","bq"),"b",15000,1,cd*5000);
            if(rules.TryGetValue("taserStun",out int stun))
            {
                Field(Map(0x0600ADDC,"f6e553a7b90729af4f9f912143fa0e9c0dc0cf9cc6cf5054b37f0218f1807c81","esn","bp"),"c",1,1,stun);
                Field(Map(0x06007660,"487b12f4a5ed09c332a80ecd584ba06dd3beb55c347857c092ca1cb4a8bed03a","jc","fr"),"c",1,2,stun);
            }
        }
        private static void AP(ref int __result)=>__result=rules["taserAp"];
        private static void Energy(ref int __result)=>__result=PistolReadPatch.Scale(__result,rules["taserEnergyPercent"]);
        private static void Damage<T>(ref T __result)
        {
            int p=rules["taserDamagePercent"];if(p==100)return;
            object original=__result;
            __result=(T)range.Invoke(new[]{kind.Invoke(original,null),(object)PistolReadPatch.Scale((int)minimum.Invoke(original,null),p),PistolReadPatch.Scale((int)maximum.Invoke(original,null),p)});
        }
        private static IEnumerable<CodeInstruction> Rewrite(IEnumerable<CodeInstruction> instructions,MethodBase __originalMethod)
        {
            var rule=reads[__originalMethod];int count=0;
            var result=instructions.ToList();
            foreach(var i in result)if(i.opcode==OpCodes.Ldsfld&&Equals(i.operand,rule.Item1))
            {i.opcode=OpCodes.Ldc_I4;i.operand=rule.Item3;count++;}
            if(count!=rule.Item2)throw new InvalidDataException("Unexpected taser field reads.");
            return result;
        }
    }
}
