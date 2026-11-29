using System;
using System.Collections;
using System.Collections.Concurrent;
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
    [BepInPlugin("underrailbalance.itemweight", "Underrail Balance: Items", "0.1.0")]
    public sealed class ItemWeightPlugin : BasePlugin
    {
        private const string Library = "TimelapseVertigo.Rules.Items.LibraryItemDefinitionProvider`1";
        private static readonly ConcurrentDictionary<Type, Func<object, string>> PathsByType = new ConcurrentDictionary<Type, Func<object, string>>();
        private static readonly Func<Type, Func<object, string>> BindPath = BindLibraryPath;
        private static Dictionary<string, double> rules;
        private static MethodInfo stackRead, singleRead, bagRead, tooltip;
        private static Func<object, double> nativeStack, nativeSingle;
        private static Func<object, object> provider, definition;
        private static Func<object, IList> bagItems;
        private static Func<object, int> stackCount;
        private static Func<object, bool> quest;
        private static Type currency;

        public override void Load()
        {
            var installed = new List<MethodInfo>();
            try
            {
                var path = Path.Combine(Paths.ConfigPath, ItemSettings.FileName);
                if (!File.Exists(path)) return;
                using (var stream = File.OpenRead(path)) rules = ItemSettings.Read(stream);
                if (rules.Count == 0) return;
                var module = SteamBuild.Resolve(Paths.ExecutablePath).GetDamage.Module;
                bagRead = Map(module, 0x06008A41, "a9b5467848720b71b34c626d896e670748ba97290ee41fa32d5e67d926122dd4", "dcw", "a", "System.Double");
                bagItems = BindField<IList>(bagRead.DeclaringType.GetField("a", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly));
                var carry = Map(module, 0x06002B71, "2692b53ab29702e3a3278ce24c770e71788d88418b91689e9df75689c0da5dca", "efk", "k", "System.Void");
                tooltip = Map(module, 0x0600BEF9, "d12d14d47ebe8851499aace406bcb4dc8f94d8e723e884ce3ec81924e704e61a", "cq4", "a", "System.Void", "ecs", "coh", "System.Boolean", "eg", typeof(double?).FullName);
                stackRead = Map(module, 0x060000C9, "93b3e3508372e94dedac0573685ce7fa04a38c25cde02bdf256b092945fa7a1b", "coh", "f", "System.Double");
                singleRead = Map(module, 0x060000CA, "f88c66e96619b72e7f2b76871db405281a3c59d1131d468c7f2cfd4cf90828c0", "coh", "l", "System.Double");
                var getDef = Map(module, 0x060000C1, "dd3ababdf74ace049b9e2b06bd132d02565c26cc9f4e54d36b6fac7d818b048a", "coh", "agj", "bk3");
                nativeStack = BindRead<double>(stackRead);
                nativeSingle = BindRead<double>(singleRead);
                provider = BindRead<object>(Map(module, 0x060000C2, "1b921c0466887e4d1e3e6262b5996f7a950ffd95a276e8b76ff4d75ba60ccc10", "coh", "i", "bit"));
                definition = BindRead<object>(getDef);
                stackCount = BindRead<int>(Map(module, 0x060000BD, "8454a5567f378fefcb0f0f34396748fc2a28302619cd8a65b2e8d67f61f258ea", "coh", "agg", "System.Int32"));
                currency = module.Assembly.GetType("a54", true);
                quest = BindField<bool>(getDef.ReturnType.GetField("v", BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly));
                foreach (var target in new[] { carry, tooltip })
                {
                    installed.Add(target);
                    HarmonyInstance.Patch(target, transpiler: new HarmonyMethod(Hook(nameof(WeightReads))));
                }
                Log.LogInfo("Item weight settings loaded for " + rules.Count + " item(s).");
            }
            catch (Exception error)
            {
                foreach (var target in installed) HarmonyInstance.Unpatch(target, HarmonyPatchType.All, HarmonyInstance.Id);
                Log.LogError("Item weight settings not applied: " + error);
            }
        }

        private static MethodInfo Map(Module module, int token, string hash, string type, string name, string result, params string[] args)
        {
            var method = SteamBuild.Verify(module, token, hash) as MethodInfo;
            if (method == null || method.DeclaringType.FullName != type || method.Name != name || method.ReturnType.FullName != result ||
                method.IsStatic != (type == "cq4") || !method.GetParameters().Select(p => p.ParameterType.FullName).SequenceEqual(args))
                throw new InvalidDataException("Unexpected item weight method signature.");
            return method;
        }

        private static MethodInfo Hook(string name) => typeof(ItemWeightPlugin).GetMethod(name, BindingFlags.Static | BindingFlags.NonPublic);

        private static IEnumerable<CodeInstruction> WeightReads(IEnumerable<CodeInstruction> instructions, MethodBase __originalMethod)
        {
            var code = instructions.ToList();
            var stack = Hook(nameof(StackWeight));
            var single = Hook(nameof(SingleWeight));
            var bag = Hook(nameof(BagWeight));
            int stacks = 0, singles = 0, bags = 0;
            foreach (var i in code)
            {
                if (i.opcode != OpCodes.Callvirt) continue;
                if (Equals(i.operand, stackRead)) { i.opcode = OpCodes.Call; i.operand = stack; stacks++; }
                else if (Equals(i.operand, singleRead)) { i.opcode = OpCodes.Call; i.operand = single; singles++; }
                else if (Equals(i.operand, bagRead)) { i.opcode = OpCodes.Call; i.operand = bag; bags++; }
            }
            bool isTooltip = __originalMethod == tooltip;
            if (stacks != (isTooltip ? 3 : 1) || singles != (isTooltip ? 1 : 0) || bags != (isTooltip ? 0 : 1))
                throw new InvalidDataException("Unexpected item weight read sites.");
            return code;
        }

        private static bool TryWeight(object item, out double weight)
        {
            weight = 0;
            var source = provider(item);
            if (source == null) return false;
            var read = PathsByType.GetOrAdd(source.GetType(), BindPath);
            var key = read(source);
            if (key == null || !rules.TryGetValue(key, out weight)) return false;
            var def = definition(item);
            return def != null && !currency.IsInstanceOfType(def) && !quest(def);
        }

        private static double SingleWeight(object item) => TryWeight(item, out double weight) ? weight : nativeSingle(item);
        private static double StackWeight(object item) => TryWeight(item, out double weight) ? weight * stackCount(item) : nativeStack(item);

        // Keep the native double-returning instance getter intact on x86.
        private static double BagWeight(object bag)
        {
            var items = bagItems(bag);
            double total = 0;
            for (int i = 0; i < items.Count; i++) total += StackWeight(items[i]);
            return total;
        }

        private static Func<object, string> BindLibraryPath(Type type)
        {
            if (!type.IsGenericType || type.GetGenericTypeDefinition().FullName != Library) return NoPath;
            return BindField<string>(type.GetField("a", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly));
        }

        private static string NoPath(object _) => null;

        private static Func<object, T> BindRead<T>(MethodInfo method)
        {
            var read = new DynamicMethod("Read" + method.Name, typeof(T), new[] { typeof(object) }, typeof(ItemWeightPlugin), true);
            var il = read.GetILGenerator();
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Castclass, method.DeclaringType);
            il.Emit(OpCodes.Callvirt, method);
            il.Emit(OpCodes.Ret);
            return (Func<object, T>)read.CreateDelegate(typeof(Func<object, T>));
        }

        private static Func<object, T> BindField<T>(FieldInfo field)
        {
            if (field == null || !typeof(T).IsAssignableFrom(field.FieldType)) throw new InvalidDataException("Unexpected item definition field.");
            var read = new DynamicMethod("ReadItemField", typeof(T), new[] { typeof(object) }, typeof(ItemWeightPlugin), true);
            var il = read.GetILGenerator();
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Castclass, field.DeclaringType);
            il.Emit(OpCodes.Ldfld, field);
            il.Emit(OpCodes.Ret);
            return (Func<object, T>)read.CreateDelegate(typeof(Func<object, T>));
        }
    }
}
