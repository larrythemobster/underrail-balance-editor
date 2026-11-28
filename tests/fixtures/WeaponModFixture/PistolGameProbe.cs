using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using BepInEx;
using HarmonyLib;
using UnderrailBalance.Plugin;

namespace WeaponModFixture
{
    // Real game metadata, types and production patch, but no game entry point or asset loading.
    internal static class PistolGameProbe
    {
        private static void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }

        internal static void Run(SteamBuild build)
        {
            var module = build.GetDamage.Module;
            var subtype = (MethodInfo)module.ResolveMethod(0x06008963);
            var enumType = Nullable.GetUnderlyingType(subtype.ReturnType);
            var pistol = Enum.Parse(enumType, "Pistol_5");
            var other = Enum.Parse(enumType, "Pistol_9");
            var type = build.GetDamage.DeclaringType;
            var setSubtype = type.GetMethod("a", new[] { subtype.ReturnType });
            Check(setSubtype != null, "Game subtype setter missing.");

            File.WriteAllText(Path.Combine(Paths.ConfigPath, "underrailbalance.pistol.cfg"),
                "schemaVersion=1\ndamagePercent=150\nbaseAttackAp=12\n");
            var plugin = new PistolPlugin();
            plugin.Load();

            foreach (int token in new[] { 0x0600bef2, 0x06009d27, 0x06009d2b, 0x06009cb1 })
            {
                var info = Harmony.GetPatchInfo(module.ResolveMethod(token));
                Check(info != null && info.Owners.Contains(plugin.HarmonyInstance.Id),
                    "Production transpiler not installed: " + token.ToString("x8"));
            }

            var flags = BindingFlags.NonPublic | BindingFlags.Static;
            var readDamage = typeof(PistolReadPatch).GetMethod("ReadDamage", flags)
                .MakeGenericMethod(build.RangeConstructor.DeclaringType);
            var readAp = typeof(PistolReadPatch).GetMethod("ReadAp", flags);
            foreach (int[] values in new[] { new[] { 10, 17, 15, 26 }, new[] { 13, 21, 20, 32 } })
            {
                var definition = FormatterServices.GetUninitializedObject(type);
                var original = (IList)Activator.CreateInstance(build.GetDamage.ReturnType);
                var originalRange = build.RangeConstructor.Invoke(new[] { build.Mechanical, (object)values[0], values[1] });
                original.Add(originalRange);
                type.GetField("d", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(definition, original);
                build.SetAttackAp.Invoke(definition, new object[] { 16 });
                setSubtype.Invoke(definition, new[] { pistol });

                var expected = build.RangeConstructor.Invoke(new[] { build.Mechanical, (object)values[2], values[3] });
                var scaled = (IList)readDamage.Invoke(null, new[] { definition });
                Check(!ReferenceEquals(scaled, original) && scaled.Count == 1 && expected.Equals(scaled[0]),
                    "Real range values did not scale.");
                Check((int)readAp.Invoke(null, new[] { definition }) == 12, "Real AP read did not override.");
                Check(ReferenceEquals(original, build.GetDamage.Invoke(definition, null)) &&
                    originalRange.Equals(original[0]) && (int)build.GetAttackAp.Invoke(definition, null) == 16,
                    "Real backing values changed.");
                var repeated = (IList)readDamage.Invoke(null, new[] { definition });
                Check(expected.Equals(repeated[0]), "Real damage read compounded.");
                setSubtype.Invoke(definition, new[] { other });
                Check(ReferenceEquals(original, readDamage.Invoke(null, new[] { definition })) &&
                    (int)readAp.Invoke(null, new[] { definition }) == 16, "Other caliber changed.");
            }
            Console.WriteLine("PistolGameProbe passed");
        }
    }
}
