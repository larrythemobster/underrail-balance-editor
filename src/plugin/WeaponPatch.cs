using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using HarmonyLib;

namespace UnderrailBalance.Plugin
{
    internal sealed class WeaponPatch
    {
        private static WeaponPatch active;
        private readonly MethodInfo getDamage;
        private readonly MethodInfo getDamageType;
        private readonly MethodInfo setAttackAp;
        private readonly ConstructorInfo rangeConstructor;
        private readonly object mechanical;
        private readonly Dictionary<string, Entry> entries;
        private readonly Action<string> notice;

        private WeaponPatch(MethodInfo getDamage, MethodInfo getDamageType, MethodInfo setAttackAp,
            ConstructorInfo rangeConstructor, object mechanical, WeaponRule[] rules, Action<string> notice)
        {
            this.getDamage = getDamage;
            this.getDamageType = getDamageType;
            this.setAttackAp = setAttackAp;
            this.rangeConstructor = rangeConstructor;
            this.mechanical = mechanical;
            this.notice = notice;
            entries = new Dictionary<string, Entry>(rules.Length * 2, StringComparer.OrdinalIgnoreCase);
            foreach (var rule in rules)
            {
                var entry = new Entry(rule, mechanical);
                entries.Add(@"weapons\" + rule.Id, entry);
                entries.Add("weapons/" + rule.Id, entry);
            }
        }

        internal static void Install(Harmony harmony, MethodInfo target, MethodInfo getDamage, MethodInfo getDamageType,
            MethodInfo setAttackAp, ConstructorInfo rangeConstructor, object mechanical, WeaponRule[] rules, Action<string> notice)
        {
            if (active != null)
                throw new InvalidOperationException("Weapon patch is already installed.");

            var postfix = typeof(WeaponPatch).GetMethod(nameof(AfterDefinitionLoad), BindingFlags.Static | BindingFlags.NonPublic);
            active = new WeaponPatch(getDamage, getDamageType, setAttackAp, rangeConstructor, mechanical, rules, notice);
            try
            {
                harmony.Patch(target, postfix: new HarmonyMethod(postfix));
            }
            catch
            {
                active = null;
                harmony.Unpatch(target, HarmonyPatchType.Postfix, harmony.Id);
                throw;
            }
        }

        private static void AfterDefinitionLoad(string __0, object __result)
        {
            var patch = active;
            if (patch == null || __0 == null || __result == null || !patch.entries.TryGetValue(__0, out var entry))
                return;

            patch.Apply(entry, __result);
        }

        private void Apply(Entry entry, object definition)
        {
            if (!getDamage.DeclaringType.IsInstanceOfType(definition) ||
                (entry.DamageArguments != null && !TrySetDamage(definition, entry.DamageArguments)))
            {
                if (Interlocked.Exchange(ref entry.ReportedMismatch, 1) == 0)
                    notice(entry.Id + ": unexpected weapon definition; left unchanged.");
                return;
            }

            if (entry.ApArguments != null)
                setAttackAp.Invoke(definition, entry.ApArguments);
            if (Interlocked.Exchange(ref entry.ReportedSuccess, 1) == 0)
                notice(entry.AppliedMessage);
        }

        private bool TrySetDamage(object definition, object[] arguments)
        {
            if (!(getDamage.Invoke(definition, null) is IList damage) || damage.IsReadOnly)
                return false;

            int index = -1;
            for (int i = 0; i < damage.Count; i++)
            {
                var range = damage[i];
                if (range == null || range.GetType() != rangeConstructor.DeclaringType)
                    return false;
                if (!mechanical.Equals(getDamageType.Invoke(range, null)))
                    continue;
                if (index >= 0)
                    return false;
                index = i;
            }

            if (index < 0)
                return false;

            damage[index] = rangeConstructor.Invoke(arguments);
            return true;
        }

        private sealed class Entry
        {
            internal readonly string Id;
            internal readonly object[] DamageArguments;
            internal readonly object[] ApArguments;
            internal readonly string AppliedMessage;
            internal int ReportedSuccess;
            internal int ReportedMismatch;

            internal Entry(WeaponRule rule, object mechanical)
            {
                Id = rule.Id;
                var changes = new List<string>(2);
                if (rule.Minimum.HasValue)
                {
                    DamageArguments = new[] { mechanical, (object)rule.Minimum.Value, rule.Maximum.Value };
                    changes.Add(string.Format("base mechanical damage={0}-{1}", rule.Minimum, rule.Maximum));
                }
                if (rule.BaseAttackAp.HasValue)
                {
                    ApArguments = new object[] { rule.BaseAttackAp.Value };
                    changes.Add("base attack AP=" + rule.BaseAttackAp.Value);
                }
                AppliedMessage = Id + ": applied " + string.Join(", ", changes) + ".";
            }
        }
    }
}
