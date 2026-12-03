using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Reflection.Emit;
using System.Linq;
using BepInEx;
using BepInEx.NET.Common;
using HarmonyLib;

namespace UnderrailBalance.Plugin
{
    [BepInPlugin("underrailbalance.fishing","Underrail Balance: Fishing","0.1.0")]
    public sealed class FishingPlugin:BasePlugin
    {
        private static Dictionary<string,int> rules;
        public override void Load()
        {
            var originals=new List<MethodInfo>();
            try
            {
                var path=Path.Combine(Paths.ConfigPath,FishingSettings.FileName);
                if(!File.Exists(path))return;
                using(var stream=File.OpenRead(path))rules=FishingSettings.ReadFor(stream,"fishing");
                if(!rules.Keys.Any(k=>k.StartsWith("fishing",StringComparison.Ordinal)))return;
                var module=SteamBuild.Resolve(Paths.ExecutablePath).GetDamage.Module;
                if(rules.ContainsKey("fishingWaitSeconds"))Install(module,0x06006C1A,"353febccb80e624cd35eb9a426105a7ec955f34aa5112275550281776c8012c8","h",nameof(Wait),originals);
                if(rules.ContainsKey("fishingReelSeconds"))Install(module,0x06006C1B,"6c4a0385f1d6a7cb12cba82677aa27045d1700cd3269ce2a379ab2fc6c2b17bf","g",nameof(Reel),originals);
                Log.LogInfo("Fishing timing settings loaded.");
            }
            catch(Exception error)
            {
                foreach(var original in originals)HarmonyInstance.Unpatch(original,HarmonyPatchType.All,HarmonyInstance.Id);
                Log.LogError("Fishing timing settings not applied: "+error);
            }
        }
        private void Install(Module module,int token,string hash,string name,string hook,List<MethodInfo> originals)
        {
            var method=SteamBuild.Verify(module,token,hash) as MethodInfo;
            if(method==null||method.DeclaringType.FullName!="ag4"||method.Name!=name||method.IsStatic||method.ReturnType!=typeof(void)||method.GetParameters().Length!=0)
                throw new InvalidDataException("Unexpected fishing timer signature.");
            originals.Add(method);
            HarmonyInstance.Patch(method,transpiler:new HarmonyMethod(typeof(FishingPlugin).GetMethod(hook,BindingFlags.NonPublic|BindingFlags.Static)));
        }
        private static IEnumerable<CodeInstruction> Wait(IEnumerable<CodeInstruction> instructions)=>Replace(instructions,5000d,rules["fishingWaitSeconds"]*1000d);
        private static IEnumerable<CodeInstruction> Reel(IEnumerable<CodeInstruction> instructions)=>Replace(instructions,4000d,rules["fishingReelSeconds"]*1000d);
        private static IEnumerable<CodeInstruction> Replace(IEnumerable<CodeInstruction> instructions,double original,double replacement)
        {
            var code=instructions.ToList();
            var matches=code.Where(i=>i.opcode==OpCodes.Ldc_R8&&i.operand is double&&(double)i.operand==original).ToArray();
            if(matches.Length!=1)throw new InvalidDataException("Unexpected fishing timer constant count.");
            matches[0].operand=replacement;
            return code;
        }
    }
}
