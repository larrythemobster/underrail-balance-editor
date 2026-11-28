using System;
using System.Collections;
using System.IO;
using System.Reflection;
using System.Runtime.Serialization;
using BepInEx;
using HarmonyLib;
using UnderrailBalance.Plugin;

namespace WeaponModFixture
{
    internal static class GameAssemblyProbe
    {
        private static object definition;

        internal static void Run(bool modern = false)
        {
            var path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "underrail.exe");
            Assembly.LoadFrom(path);
            var build = SteamBuild.Resolve(path);
            var damage = (IList)Activator.CreateInstance(build.GetDamage.ReturnType);
            var damageField = build.GetDamage.DeclaringType.GetField("d", BindingFlags.Instance | BindingFlags.NonPublic);
            definition = FormatterServices.GetUninitializedObject(build.GetDamage.DeclaringType);
            damageField.SetValue(definition, damage);
            var original = build.RangeConstructor.Invoke(new[] { build.Mechanical, (object)5, 9 });
            damage.Add(original);
            build.SetAttackAp.Invoke(definition, new object[] { 12 });

            // Exercise the real hook while keeping the game entry point and asset loader out of the test.
            var supply = typeof(GameAssemblyProbe).GetMethod(nameof(SupplyDefinition), BindingFlags.Static | BindingFlags.NonPublic);
            new Harmony("underrailbalance.fixture.supply").Patch(build.LoadDefinition, prefix: new HarmonyMethod(supply));
            var arguments = new object[] { @"weapons\jackknife", false };
            var result = build.LoadDefinition.Invoke(null, arguments);
            if (!ReferenceEquals(result, definition) || !original.Equals(damage[0]) || ReadAttackAp(build) != 12)
                throw new InvalidOperationException("The real hook did not preserve the test definition before enabling the plugin.");

            Paths.SetExecutablePath(path);
            new WeaponPlugin().Load();

            arguments[0] = @"weapons\other";
            result = build.LoadDefinition.Invoke(null, arguments);
            if (!ReferenceEquals(result, definition) || !original.Equals(damage[0]) || ReadAttackAp(build) != 12)
                throw new InvalidOperationException("The plugin changed the range for an unmatched key.");

            arguments[0] = @"weapons\jackknife";
            result = build.LoadDefinition.Invoke(null, arguments);
            var expected = build.RangeConstructor.Invoke(new[] { build.Mechanical, (object)30, 45 });
            if (!ReferenceEquals(result, definition) || damage.Count != 1 || !expected.Equals(damage[0]) || ReadAttackAp(build) != 12)
                throw new InvalidOperationException("The damage-only profile changed the wrong fields at the real game hook.");

            damage[0] = original;
            arguments[0] = @"weapons\boningknife";
            result = build.LoadDefinition.Invoke(null, arguments);
            if (!ReferenceEquals(result, definition) || !original.Equals(damage[0]) || ReadAttackAp(build) != 20)
                throw new InvalidOperationException("The AP-only profile changed the wrong fields at the real game hook.");
            PistolGameProbe.Run(build, modern);
            Console.WriteLine("GameAssemblyProbe passed");
        }

        private static int ReadAttackAp(SteamBuild build) => (int)build.GetAttackAp.Invoke(definition, null);

        private static bool SupplyDefinition(ref object __result)
        {
            __result = definition;
            return false;
        }
    }
}
