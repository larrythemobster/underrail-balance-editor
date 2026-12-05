using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx;
using BepInEx.NET.Common;
using HarmonyLib;

namespace UnderrailBalance.Plugin
{
    // Replace only runtime reads used by the native health/wear calculations.
    // Do not mutate the difficulty preset or its serialized fields.
    [BepInPlugin("underrailbalance.difficulty","Underrail Balance: Difficulty Overrides","0.1.0")]
    public sealed class DifficultyPlugin : BasePlugin
    {
        private static Dictionary<string,int> rules;
        private static MethodInfo levelCap,difficultyGetter,xpCost;
        private static FieldInfo encounter,puzzle,explicitCap;
        private static readonly Dictionary<MethodBase,string[]> sites=new Dictionary<MethodBase,string[]>();
        private static readonly Dictionary<string,string> Keys=new Dictionary<string,string>(StringComparer.Ordinal)
        {
            {"NpcHealthModifier","difficultyNpcHealthPercent"},
            {"NpcBossHealthModifier","difficultyBossHealthPercent"},
            {"ItemDegradationRate","difficultyDegradationPercent"}
        };

        public override void Load()
        {
            try
            {
                var path=Path.Combine(Paths.ConfigPath,FishingSettings.FileName);
                if(!File.Exists(path))return;
                using(var input=File.OpenRead(path))rules=FishingSettings.ReadFor(input,"difficulty");
                if(!rules.Keys.Any(k=>Keys.ContainsValue(k))&&!UncappedEnabled())return;
                var module=SteamBuild.Resolve(Paths.ExecutablePath).GetDamage.Module;
                if(rules.ContainsKey("difficultyNpcHealthPercent")||rules.ContainsKey("difficultyBossHealthPercent"))
                    Register(module,0x06009C64,"3cd24c6ba9dfc37a209ff02e56e90517232d2af6a58402f82790070fe512ad60","nw","h",0,"NpcHealthModifier","NpcBossHealthModifier");
                if(rules.ContainsKey("difficultyDegradationPercent"))
                {
                    Register(module,0x060070D5,"50f0c83a94876a28eb0313cfbff68284e7eb9ce4e08204395ec6fb9f4f97ce3e","a50","fr",2,"ItemDegradationRate");
                    Register(module,0x0600736E,"489be5326076f07beb8bc18a0f2504615d48ea107664319f722f38383dc9ac50","cg6","fr",2,"ItemDegradationRate");
                    Register(module,0x06009C5B,"45da9966e964654d14742297fa711c030694a2735924ba94a71800b7703fbdcf","nw","a",1,"ItemDegradationRate");
                }
                var hook=typeof(DifficultyPlugin).GetMethod(nameof(Rewrite),BindingFlags.Static|BindingFlags.NonPublic);
                foreach(var site in sites.Keys)HarmonyInstance.Patch(site,transpiler:new HarmonyMethod(hook));
                if(UncappedEnabled())
                {
                    levelCap=(MethodInfo)SteamBuild.Verify(module,0x0600AAAF,"ddf35915ef52e03d820c074165e4ecb794ee80b7be4cb32a9c3489e992055a37");
                    difficultyGetter=(MethodInfo)SteamBuild.Verify(module,0x06009D04,"bcf39f876ed06084029f4a0f6124800fe145a194ba4228d236fbc3dab2ec1913");
                    var type=difficultyGetter.ReturnType;
                    encounter=type.GetField("EncounterDifficulty");puzzle=type.GetField("PuzzleDifficulty");explicitCap=type.GetField("MaxLevel");
                    if(levelCap.DeclaringType.FullName!="c2h"||levelCap.Name!="a"||!levelCap.IsStatic||levelCap.ReturnType!=typeof(int)||levelCap.GetParameters().Length!=0||
                        type.FullName!="TimelapseVertigo.Rules.GameDifficultySettings"||!difficultyGetter.IsStatic||difficultyGetter.GetParameters().Length!=0||
                        encounter?.FieldType.FullName!="TimelapseVertigo.Rules.GameDifficulty"||puzzle?.FieldType!=encounter.FieldType||explicitCap?.FieldType!=typeof(int?))
                        throw new InvalidDataException("Unexpected level cap mapping.");
                    xpCost=(MethodInfo)SteamBuild.Verify(module,0x0600AAAD,"7690b4970c1a8c55ac5d0ae3aa60e6bf5e705bb499243f2a1efb660445817f0d");
                    if(xpCost.DeclaringType!=levelCap.DeclaringType||!xpCost.IsStatic||xpCost.ReturnType!=typeof(int)||xpCost.GetParameters().Length!=3||
                        xpCost.GetParameters()[0].ParameterType!=typeof(int)||!xpCost.GetParameters()[1].ParameterType.IsEnum||xpCost.GetParameters()[2].ParameterType!=typeof(int))
                        throw new InvalidDataException("Unexpected native XP cost mapping.");
                    HarmonyInstance.Patch(xpCost,prefix:new HarmonyMethod(typeof(DifficultyPlugin).GetMethod(nameof(GuardXpOverflow),BindingFlags.Static|BindingFlags.NonPublic)));
                    HarmonyInstance.Patch(levelCap,postfix:new HarmonyMethod(typeof(DifficultyPlugin).GetMethod(nameof(DominatingCap),BindingFlags.Static|BindingFlags.NonPublic)));
                }
                Log.LogInfo("Independent difficulty calculation overrides installed.");
            }
            catch(Exception error)
            {
                foreach(var site in sites.Keys)HarmonyInstance.Unpatch(site,HarmonyPatchType.All,HarmonyInstance.Id);
                if(levelCap!=null)HarmonyInstance.Unpatch(levelCap,HarmonyPatchType.All,HarmonyInstance.Id);
                if(xpCost!=null)HarmonyInstance.Unpatch(xpCost,HarmonyPatchType.All,HarmonyInstance.Id);
                sites.Clear();
                Log.LogError("Difficulty overrides not applied: "+error);
            }
        }
        private static void Register(Module module,int token,string hash,string type,string name,int parameters,params string[] fields)
        {
            var method=SteamBuild.Verify(module,token,hash) as MethodInfo;
            if(method==null||method.DeclaringType.FullName!=type||method.Name!=name||method.IsStatic||method.GetParameters().Length!=parameters)
                throw new InvalidDataException("Unexpected difficulty calculation signature.");
            sites.Add(method,fields);
        }
        private static void DominatingCap(ref int __result)
        {
            // The native 30 cap requires Expedition; 25 without DLC remains unchanged.
            // Explicit Custom caps remain authoritative. Do not mutate saved settings.
            if(__result!=30)return;
            if(IsDominatingPreset())__result=int.MaxValue;
        }
        private static bool UncappedEnabled()=>rules.TryGetValue("difficultyDominatingUncapped",out int enabled)&&enabled==1;
        private static bool IsDominatingPreset()
        {
            var settings=difficultyGetter.Invoke(null,null);
            return settings!=null&&explicitCap.GetValue(settings)==null&&
                encounter.GetValue(settings).ToString()=="Dominating"&&puzzle.GetValue(settings).ToString()=="Dominating";
        }
        private static bool GuardXpOverflow(int __0,object __1,int __2,ref int __result)
        {
            // Exact verified native Classic formula for levels above 25:
            // (level-1)*1000 + 10000 + (level-25)*2500.
            // Do not allow the native 32-bit arithmetic to wrap into free XP.
            if(__0<=600000||!IsDominatingPreset())return true;
            if(__1.ToString()=="Classic")
            {
                long cost=((long)__0-1)*1000+10000+((long)__0-25)*2500;
                if(cost>int.MaxValue){__result=int.MaxValue;return false;}
            }
            else if(__0>1000000000)
            {
                // Same native Oddity formula using wide arithmetic. Collapse
                // its five-point Intelligence loop into an equivalent count.
                long cost=Math.Min(30L,4L+2L*((long)__0-2))+30L+((long)__0-25);
                cost=cost/2*2;
                long intelligence=(long)__2-4;
                int residue=__0%5;
                long reductions=intelligence>residue?(intelligence-residue+4)/5:0;
                cost-=Math.Min(Math.Max(0L,cost-3),reductions);
                __result=(int)Math.Min(70L,cost/2*2);return false;
            }
            return true;
        }
        internal static float Percent(int value)=>value/100f;
        private static IEnumerable<CodeInstruction> Rewrite(IEnumerable<CodeInstruction> instructions,MethodBase original)
        {
            return RewriteReads(instructions,sites[original],rules);
        }
        internal static IEnumerable<CodeInstruction> RewriteReads(IEnumerable<CodeInstruction> instructions,string[] fields,Dictionary<string,int> values)
        {
            var seen=fields.ToDictionary(f=>f,f=>0,StringComparer.Ordinal);
            var output=new List<CodeInstruction>();
            foreach(var i in instructions)
            {
                var field=i.operand as FieldInfo;
                if(i.opcode==OpCodes.Ldfld&&field!=null&&field.DeclaringType.FullName=="TimelapseVertigo.Rules.GameDifficultySettings"&&seen.ContainsKey(field.Name))
                {
                    if(field.FieldType!=typeof(float))throw new InvalidDataException("Unexpected difficulty field type.");
                    seen[field.Name]++;
                    if(values.TryGetValue(Keys[field.Name],out int value))
                    {
                        // Preserve the original field read and substitute only its float result.
                        output.Add(i);
                        output.Add(new CodeInstruction(OpCodes.Pop));
                        output.Add(new CodeInstruction(OpCodes.Ldc_R4,Percent(value)));
                        continue;
                    }
                }
                output.Add(i);
            }
            if(seen.Values.Any(n=>n!=1))throw new InvalidDataException("Unexpected difficulty field read count.");
            return output;
        }
    }
}