using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace UnderrailBalance.Plugin
{
    // Replace only reviewed read call sites. Never alter the definition or the live range list:
    // crafting uses that same list to construct items, and independent definitions are serialized.
    internal sealed class PistolReadPatch
    {
        internal sealed class Site
        {
            internal readonly MethodInfo Method;
            internal readonly int DamageCalls, ApCalls;
            internal Site(MethodInfo method, int damageCalls, int apCalls)
            {
                Method = method; DamageCalls = damageCalls; ApCalls = apCalls;
            }
        }

        private static PistolReadPatch active;
        private readonly MethodInfo damage, ap, subtype, kind, lower, upper, replacementDamage, replacementAp;
        private readonly ConstructorInfo range;
        private readonly object mechanical;
        private readonly Dictionary<object, PistolSettings> rules;
        private readonly Func<object, object, PistolSettings, PistolSettings> modelResolver;
        private readonly Dictionary<MethodBase, Site> sites = new Dictionary<MethodBase, Site>();

        private PistolReadPatch(MethodInfo damage, MethodInfo ap, MethodInfo subtype, MethodInfo kind,
            MethodInfo lower, MethodInfo upper, ConstructorInfo range, object mechanical, Dictionary<object, PistolSettings> rules, Func<object, object, PistolSettings, PistolSettings> modelResolver, Site[] targets)
        {
            this.damage = damage; this.ap = ap; this.subtype = subtype; this.kind = kind;
            this.lower = lower; this.upper = upper; this.range = range;
            this.mechanical = mechanical; this.rules = new Dictionary<object, PistolSettings>(rules); this.modelResolver = modelResolver;
            replacementDamage = typeof(PistolReadPatch).GetMethod(nameof(ReadDamage), BindingFlags.Static | BindingFlags.NonPublic)
                .MakeGenericMethod(range.DeclaringType);
            replacementAp = typeof(PistolReadPatch).GetMethod(nameof(ReadAp), BindingFlags.Static | BindingFlags.NonPublic);
            if (damage.ReturnType != replacementDamage.ReturnType || ap.ReturnType != typeof(int) ||
                !damage.DeclaringType.IsAssignableFrom(ap.DeclaringType) ||
                !subtype.DeclaringType.IsAssignableFrom(damage.DeclaringType) ||
                lower.ReturnType != typeof(int) || upper.ReturnType != typeof(int))
                throw new InvalidDataException("Unexpected pistol read signatures.");
            foreach (var target in targets) sites.Add(target.Method, target);
        }

        internal static void Install(Harmony harmony, MethodInfo damage, MethodInfo ap, MethodInfo subtype,
            MethodInfo kind, MethodInfo lower, MethodInfo upper, ConstructorInfo range, object pistolSubtype,
            object mechanical, PistolSettings settings, params Site[] targets)
        {
            Install(harmony, damage, ap, subtype, kind, lower, upper, range, mechanical,
                new Dictionary<object, PistolSettings> { { pistolSubtype, settings } }, targets);
        }

        internal static void Install(Harmony harmony, MethodInfo damage, MethodInfo ap, MethodInfo subtype,
            MethodInfo kind, MethodInfo lower, MethodInfo upper, ConstructorInfo range,
            object mechanical, Dictionary<object, PistolSettings> rules, params Site[] targets)
        {
            Install(harmony, damage, ap, subtype, kind, lower, upper, range, mechanical, rules, null, targets);
        }

        internal static void Install(Harmony harmony, MethodInfo damage, MethodInfo ap, MethodInfo subtype,
            MethodInfo kind, MethodInfo lower, MethodInfo upper, ConstructorInfo range,
            object mechanical, Dictionary<object, PistolSettings> rules,
            Func<object, object, PistolSettings, PistolSettings> modelResolver, params Site[] targets)
        {
            if (active != null) throw new InvalidOperationException("Weapon read patch already installed.");
            active = new PistolReadPatch(damage, ap, subtype, kind, lower, upper, range, mechanical, rules, modelResolver, targets);
            var transpiler = typeof(PistolReadPatch).GetMethod(nameof(Rewrite), BindingFlags.Static | BindingFlags.NonPublic);
            try
            {
                foreach (var target in targets)
                    harmony.Patch(target.Method, transpiler: new HarmonyMethod(transpiler));
            }
            catch
            {
                foreach (var target in targets)
                    harmony.Unpatch(target.Method, HarmonyPatchType.Transpiler, harmony.Id);
                active = null;
                throw;
            }
        }

        private static IEnumerable<CodeInstruction> Rewrite(IEnumerable<CodeInstruction> instructions, MethodBase original)
        {
            var patch = active;
            var site = patch.sites[original];
            int d = 0, a = 0;
            var rewritten = new List<CodeInstruction>();
            foreach (var instruction in instructions)
            {
                if (instruction.opcode == OpCodes.Callvirt && Equals(instruction.operand, patch.damage))
                {
                    d++; instruction.opcode = OpCodes.Call; instruction.operand = patch.replacementDamage;
                }
                else if (instruction.opcode == OpCodes.Callvirt && Equals(instruction.operand, patch.ap))
                {
                    a++; instruction.opcode = OpCodes.Call; instruction.operand = patch.replacementAp;
                }
                rewritten.Add(instruction);
            }
            if (d != site.DamageCalls || a != site.ApCalls)
                throw new InvalidDataException("Unexpected pistol read call count in " + original);
            return rewritten;
        }

        internal static void Uninstall(Harmony harmony)
        {
            if (active == null) return;
            foreach (var site in active.sites.Keys)
                harmony.Unpatch(site, HarmonyPatchType.Transpiler, harmony.Id);
            active = null;
        }

        internal static PistolSettings RuleFor(object definition) => active?.Resolve(definition);

        private PistolSettings Resolve(object definition)
        {
            var key = definition == null ? null : subtype.Invoke(definition, null);
            if (key == null) return null;
            rules.TryGetValue(key, out var rule);
            return modelResolver == null ? rule : modelResolver(definition, key, rule);
        }

        private static List<T> ReadDamage<T>(object definition)
        {
            var patch = active;
            var original = (List<T>)patch.damage.Invoke(definition, null);
            var rule = patch.Resolve(definition);
            if(original==null||rule==null)return original;
            if(rule.AbsoluteDamage&&original.Count==1)
            {
                object item=original[0];int lo=(int)patch.lower.Invoke(item,null),hi=(int)patch.upper.Invoke(item,null);
                if(lo<0||hi<lo)return original;
                int p=rule.DamagePercent??100;
                int low=rule.DamageMin.HasValue?PistolSettings.ScaleBound(lo,rule.DamageMin.Value,rule.ReferenceMin):Scale(lo,p), high=rule.DamageMax.HasValue?PistolSettings.ScaleBound(hi,rule.DamageMax.Value,rule.ReferenceMax):Scale(hi,p);
                if(low>high){if(rule.DamageMax.HasValue)low=high;else high=low;}
                var exact=new List<T>(original);
                exact[0]=(T)patch.range.Invoke(new[]{patch.kind.Invoke(item,null),(object)low,high});
                return exact;
            }
            if(!rule.DamagePercent.HasValue||rule.DamagePercent.Value==100)return original;
            // Energy and chemical weapons have native nonmechanical and mixed ranges.
            // Preserve their damage types, scaling each native range independently.
            if (FirearmRules.AllDamageTypes(patch.subtype.Invoke(definition,null)?.ToString()))
            {
                var scaled=new List<T>(original);
                for(int i=0;i<original.Count;i++)
                {
                    object entry=original[i];
                    int lo=(int)patch.lower.Invoke(entry,null), hi=(int)patch.upper.Invoke(entry,null);
                    if(lo<0 || hi<lo)return original;
                    scaled[i]=(T)patch.range.Invoke(new[]{patch.kind.Invoke(entry,null),(object)Scale(lo,rule.DamagePercent.Value),Scale(hi,rule.DamagePercent.Value)});
                }
                return scaled;
            }
            int index = -1;
            for (int i = 0; i < original.Count; i++)
            {
                if (!patch.mechanical.Equals(patch.kind.Invoke(original[i], null))) continue;
                if (index != -1) return original;
                index = i;
            }
            if (index == -1) return original;
            object current = original[index];
            int min = (int)patch.lower.Invoke(current, null), max = (int)patch.upper.Invoke(current, null);
            if (min < 0 || max < min) return original;
            int percent = rule.DamagePercent.Value;
            var copy = new List<T>(original);
            copy[index] = (T)patch.range.Invoke(new[] { patch.mechanical, (object)Scale(min, percent), Scale(max, percent) });
            return copy;
        }

        internal static int Scale(int value, int percent)
        {
            // Match integer round-to-nearest; avoid overflow for unusual modded definitions.
            return (int)Math.Min(int.MaxValue, Math.Round(value * (double)percent / 100.0, MidpointRounding.AwayFromZero));
        }

        private static int ReadAp(object definition)
        {
            var patch = active;
            int original = (int)patch.ap.Invoke(definition, null);
            return patch.Resolve(definition)?.AttackAp(original) ?? original;
        }
    }
}
