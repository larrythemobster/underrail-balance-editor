using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace UnderrailBalance.Plugin
{
    internal static class SpecialTacticsCombat
    {
        private static MethodInfo combat;
        internal static void Install(Harmony harmony,Module module,FeatSettings settings,List<MethodInfo> patched)
        {
            if(settings.Get("specialTacticsInCombat",0)!=1)return;
            var target=SteamBuild.Verify(module,0x0600B5D5,"900b3d27300f2e54ccefd929f3a03d99f01c0a87676de59cf3f1f39bcdef24b7") as MethodInfo;
            combat=module.Assembly.GetType("efk",true).GetMethod("ap",Type.EmptyTypes);
            if(target==null||target.DeclaringType.FullName!="ezf"||target.Name!="hm"||target.IsStatic||target.ReturnType!=typeof(bool)||target.GetParameters().Length!=1||target.GetParameters()[0].ParameterType.FullName!="cnm"||combat==null||combat.ReturnType!=typeof(bool))
                throw new InvalidDataException("Unexpected Special Tactics activation mapping.");
            patched.Add(target);
            harmony.Patch(target,transpiler:new HarmonyMethod(typeof(SpecialTacticsCombat).GetMethod(nameof(Rewrite),BindingFlags.NonPublic|BindingFlags.Static)));
        }
        private static IEnumerable<CodeInstruction> Rewrite(IEnumerable<CodeInstruction> instructions)
        {
            var code=instructions.ToList();
            var hits=code.Where(x=>x.opcode==OpCodes.Callvirt&&Equals(x.operand,combat)).ToArray();
            if(hits.Length!=1)throw new InvalidDataException("Unexpected Special Tactics combat gate.");
            var i=code.IndexOf(hits[0]);
            if(i+2>=code.Count||code[i+1].opcode!=OpCodes.Ldc_I4_0||code[i+2].opcode!=OpCodes.Ceq)throw new InvalidDataException("Unexpected Special Tactics comparison.");
            // Only bypass the explicit combat check; keep native base validity, cooldown and status application.
            code[i].opcode=OpCodes.Pop;code[i].operand=null;
            code.Insert(i+1,new CodeInstruction(OpCodes.Ldc_I4_0));
            return code;
        }
    }
}
