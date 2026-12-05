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
        private static MethodInfo levelCap,difficultyGetter;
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
                if(!rules.Keys.Any(k=>Keys.ContainsValue(k))&&!rules.ContainsKey("difficultyDominatingMaxLevel"))return;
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
                if(rules.ContainsKey("difficultyDominatingMaxLevel"))
                {
                    levelCap=(MethodInfo)SteamBuild.Verify(module,0x0600AAAF,"ddf35915ef52e03d820c074165e4ecb794ee80b7be4cb32a9c3489e992055a37");
                    difficultyGetter=(MethodInfo)SteamBuild.Verify(module,0x06009D04,"bcf39f876ed06084029f4a0f6124800fe145a194ba4228d236fbc3dab2ec1913");
                    var type=difficultyGetter.ReturnType;
                    encounter=type.GetField("EncounterDifficulty");puzzle=type.GetField("PuzzleDifficulty");explicitCap=type.GetField("MaxLevel");
                    if(levelCap.DeclaringType.FullName!="c2h"||levelCap.Name!="a"||!levelCap.IsStatic||levelCap.ReturnType!=typeof(int)||levelCap.GetParameters().Length!=0||
                        type.FullName!="TimelapseVertigo.Rules.GameDifficultySettings"||!difficultyGetter.IsStatic||difficultyGetter.GetParameters().Length!=0||
                        encounter?.FieldType.FullName!="TimelapseVertigo.Rules.GameDifficulty"||puzzle?.FieldType!=encounter.FieldType||explicitCap?.FieldType!=typeof(int?))
                        throw new InvalidDataException("Unexpected level cap mapping.");
                    HarmonyInstance.Patch(levelCap,postfix:new HarmonyMethod(typeof(DifficultyPlugin).GetMethod(nameof(DominatingCap),BindingFlags.Static|BindingFlags.NonPublic)));
                }
                Log.LogInfo("Independent difficulty calculation overrides installed.");
            }
            catch(Exception error)
            {
                foreach(var site in sites.Keys)HarmonyInstance.Unpatch(site,HarmonyPatchType.All,HarmonyInstance.Id);
                if(levelCap!=null)HarmonyInstance.Unpatch(levelCap,HarmonyPatchType.All,HarmonyInstance.Id);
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
            var settings=difficultyGetter.Invoke(null,null);
            if(settings!=null&&explicitCap.GetValue(settings)==null&&
                encounter.GetValue(settings).ToString()=="Dominating"&&puzzle.GetValue(settings).ToString()=="Dominating")
                __result=rules["difficultyDominatingMaxLevel"];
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