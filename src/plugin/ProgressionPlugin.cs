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
    [BepInPlugin("underrailbalance.progression", "Underrail Balance: Character Progression", "0.2.0")]
    public sealed class ProgressionPlugin : BasePlugin
    {
        private static Dictionary<string, int> rules;
        private static int startingSkillCap, skillCapGrowth, specializationAmount, specializationInterval;
        private static MethodInfo getLevel;

        public override void Load()
        {
            var originals = new List<MethodInfo>();
            try
            {
                var path = Path.Combine(Paths.ConfigPath, "underrailbalance.progression.cfg");
                if (!File.Exists(path)) return;
                using (var stream = File.OpenRead(path)) rules = ProgressionSettings.Read(stream);
                if (rules.Count == 0) return;

                var module = SteamBuild.Resolve(Paths.ExecutablePath).GetDamage.Module;
                Map(module, 0x06002A71, "c2fb55774d2bb99ad2aeda64a0bcf4cd4ac81a448c4784c4c4e2d181b207785e", "e3q", "k", "dnj");
                Map(module, 0x060026E2, "e9ff2ee5d5f384a6058a98e53d0b5eda4f602bf543737e44cd044cd9b3de7016", "iw", "b", "System.Boolean");
                getLevel = Map(module, 0x06002B0D, "0d71a6b7c21bd5c357c69c66f61578e96c9838e535263662cf914a4cdacd1b56", "efk", "q", "System.Int32");
                var creation = Map(module, 0x06002A77, "a8b41de2b1cf38b9857b1f6228512fdebb085865e36529169bd91c0c6e1fa950", "e3q", "b", "System.Void");
                var leveling = Map(module, 0x06002A78, "f60a5c983d48a5d4b070d326c920c0c7530208db43554c031cb27b21221481f1", "e3q", "a", "System.Void");
                var attributeCheck = Map(module, 0x0600C208, "33eb9e52ff971bf76f352d8ca6595d06b65cd4c73bd6f6f01862dffc3530827d", "c3p", "a", "System.Boolean");
                var skillCheck = Map(module, 0x0600C2B4, "83858b3e0d5d37d8074922a70cf4508be592401cd88cf3c2872cc16eb4e58833", "b0a", "a", "System.Boolean");
                startingSkillCap = Value("startingSkillCap", 15);
                skillCapGrowth = Value("skillCapGrowth", 5);
                specializationAmount = Value("levelSpecializations", 1);
                specializationInterval = Value("specializationInterval", 1);

                if (ProgressionSettings.Creation.Any(r => rules.ContainsKey(r.Key))) Install(creation, nameof(Creation), originals);
                if (ProgressionSettings.Leveling.Any(r => rules.ContainsKey(r.Key))) Install(leveling, nameof(Leveling), originals);
                if (rules.ContainsKey("startingAttributeCap")) Install(attributeCheck, nameof(AttributeLimit), originals);
                if (startingSkillCap != 15 || skillCapGrowth != 5) Install(skillCheck, nameof(SkillLimit), originals);
                Log.LogInfo("Character progression settings loaded.");
            }
            catch (Exception error)
            {
                foreach (var original in originals) HarmonyInstance.Unpatch(original, HarmonyPatchType.All, HarmonyInstance.Id);
                Log.LogError("Character progression settings not applied: " + error);
            }
        }

        private void Install(MethodInfo original, string hook, List<MethodInfo> originals)
        {
            originals.Add(original);
            HarmonyInstance.Patch(original, transpiler: new HarmonyMethod(Hook(hook)));
        }

        private static MethodInfo Map(Module module, int token, string hash, string type, string method, string result)
        {
            var mapped = SteamBuild.Verify(module, token, hash) as MethodInfo;
            if (mapped == null || mapped.DeclaringType.FullName != type || mapped.Name != method || mapped.IsStatic ||
                mapped.ReturnType.FullName != result || mapped.GetParameters().Length != 0)
                throw new InvalidDataException("Unexpected character progression method signature.");
            return mapped;
        }

        private static MethodInfo Hook(string name) => typeof(ProgressionPlugin).GetMethod(name, BindingFlags.Static | BindingFlags.NonPublic);
        private static int Value(string key, int original) => rules.TryGetValue(key, out int value) ? value : original;

        private static IEnumerable<CodeInstruction> Creation(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            ReplaceRead(code, "t", "startingAttributes");
            ReplaceRead(code, "al", "startingFeats");
            if (rules.TryGetValue("startingSkills", out int skills))
            {
                int i = FieldIndex(code, OpCodes.Ldsfld, "aiy", "ak");
                if (i + 1 != FieldIndex(code, OpCodes.Ldsfld, "aiy", "ai") || code[i + 2].opcode != OpCodes.Mul)
                    throw new InvalidDataException("Unexpected starting skill point calculation.");
                Set(code[i], OpCodes.Ldc_I4, skills);
                Set(code[i + 1], OpCodes.Nop);
                Set(code[i + 2], OpCodes.Nop);
            }
            return code;
        }

        private static IEnumerable<CodeInstruction> Leveling(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            ReplaceRead(code, "u", "attributeInterval");
            ReplaceRead(code, "ai", "levelSkills");
            ReplaceRead(code, "am", "featInterval");
            ReplaceIncrement(code, "c", "levelAttributes");
            ReplaceIncrement(code, "e", "levelFeats");
            if (specializationAmount != 1 || specializationInterval != 1)
            {
                // When using a custom schedule, award only for the current level. Keep the native refunds and feat bonus.
                var award = Hook(nameof(SpecializationAward));
                int i = FieldIndex(code, OpCodes.Ldsfld, "aiy", "ao");
                if (code[i - 1].opcode != OpCodes.Sub || code[i + 1].opcode != OpCodes.Mul)
                    throw new InvalidDataException("Unexpected specialization catch-up calculation.");
                Set(code[i], OpCodes.Call, award);
                Set(code[i + 1], OpCodes.Nop);
                var stores = code.Where(x => Field(x, OpCodes.Stfld, "e3q", "f")).ToArray();
                if (stores.Length != 3) throw new InvalidDataException("Unexpected specialization point stores.");
                int regular = code.IndexOf(stores[1]) - 1;
                int threshold = regular - 3;
                if (code[regular].opcode != OpCodes.Ldc_I4_1 || !Field(code[threshold], OpCodes.Ldsfld, "aiy", "an"))
                    throw new InvalidDataException("Unexpected regular specialization award.");
                Set(code[regular], OpCodes.Ldarg_0);
                code.InsertRange(regular + 1, new[] { new CodeInstruction(OpCodes.Call, getLevel),
                    new CodeInstruction(OpCodes.Ldsfld, code[threshold].operand), new CodeInstruction(OpCodes.Sub),
                    new CodeInstruction(OpCodes.Call, award) });
            }
            return code;
        }

        private static int SpecializationAward(int levelsAfter15) => (levelsAfter15 - 1) % specializationInterval == 0 ? specializationAmount : 0;

        private static IEnumerable<CodeInstruction> AttributeLimit(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            ReplaceRead(code, "x", "startingAttributeCap");
            return code;
        }

        private static IEnumerable<CodeInstruction> SkillLimit(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            var call = code.Single(i => i.opcode == OpCodes.Call && i.operand is MethodInfo m && m.DeclaringType.FullName == "csn" &&
                m.Name == "a" && m.IsStatic && m.ReturnType == typeof(int) && m.GetParameters().Select(p => p.ParameterType).SequenceEqual(new[] { typeof(int) }));
            Set(call, OpCodes.Call, Hook(nameof(SkillAllocationCap)));
            return code;
        }

        private static int SkillAllocationCap(int level) => ProgressionSettings.SkillCap(startingSkillCap, skillCapGrowth, level);

        private static void ReplaceRead(List<CodeInstruction> code, string field, string rule)
        {
            if (rules.TryGetValue(rule, out int value)) Set(code[FieldIndex(code, OpCodes.Ldsfld, "aiy", field)], OpCodes.Ldc_I4, value);
        }

        private static void ReplaceIncrement(List<CodeInstruction> code, string field, string rule)
        {
            if (!rules.TryGetValue(rule, out int value)) return;
            int i = FieldIndex(code, OpCodes.Stfld, "e3q", field);
            if (code[i - 2].opcode != OpCodes.Ldc_I4_1 || code[i - 1].opcode != OpCodes.Add)
                throw new InvalidDataException("Unexpected point award increment.");
            Set(code[i - 2], OpCodes.Ldc_I4, value);
        }

        private static int FieldIndex(List<CodeInstruction> code, OpCode opcode, string type, string name) =>
            code.IndexOf(code.Single(i => Field(i, opcode, type, name)));

        private static bool Field(CodeInstruction i, OpCode opcode, string type, string name) =>
            i.opcode == opcode && i.operand is FieldInfo f && f.FieldType == typeof(int) && f.DeclaringType.FullName == type && f.Name == name;

        private static void Set(CodeInstruction i, OpCode opcode, object operand = null)
        {
            i.opcode = opcode;
            i.operand = operand;
        }
    }
}
