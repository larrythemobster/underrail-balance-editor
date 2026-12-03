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

        internal static void Run(SteamBuild build, bool modern = false)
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
            if (modern)
                File.WriteAllText(Path.Combine(Paths.ConfigPath, "underrailbalance.firearms.cfg"),
                    "schemaVersion=1\n[category:pistol]\ndamagePercent=125\nbaseAttackAp=14\ncriticalChance=25\ncriticalDamageBonus=150\nprecisionBonus=-20\n[subtype:Pistol_5]\ndamagePercent=150\nbaseAttackAp=12\n[category:smg]\ndamagePercent=200\n[subtype:Smg_762]\nbaseAttackAp=9\n[category:assaultRifle]\nbaseAttackAp=18\n[subtype:Sniper_86]\ndamagePercent=50\n[model:Hawker]\ndamagePercent=175\n[variant:Hawker@Pistol_5]\ndamageMin=8\ndamageMax=20\n[model:Reaper]\nbaseAttackAp=27\n[variant:Marauder@AssaultRifle_762]\ndamageMin=39\ndamageMax=55\nbaseAttackAp=10\ncriticalChance=20\nprecisionBonus=5\n");
            if(modern)
                File.WriteAllText(Path.Combine(Paths.ConfigPath,"underrailbalance.weapon-catalog.json"),@"{""ok"":true,""suite"":""catalog"",""build"":""c76248ff1082ce852fbcec25349cd2e15a80696bcee3f1b7e1d74bb19daa8a7c"",""results"":[{""model"":""Hawker"",""subtype"":""Pistol_5"",""visual"":""pistol.1.1"",""damage"":""11-19 Mechanical"",""ap"":16},{""model"":""Marauder"",""subtype"":""AssaultRifle_762"",""visual"":""rifle.1.1"",""damage"":""13-42 Mechanical"",""ap"":13,""crit"":0.05,""precision"":0}]}");
            var plugin = new PistolPlugin();
            plugin.Load();

            foreach (int token in new[] { 0x0600bef2, 0x06009d27, 0x06009d2b, 0x06009cb1 })
            {
                var info = Harmony.GetPatchInfo(module.ResolveMethod(token));
                Check(info != null && info.Owners.Contains(plugin.HarmonyInstance.Id),
                    "Production transpiler not installed: " + token.ToString("x8"));
            }

            if (modern)
                Check(Harmony.GetPatchInfo(module.ResolveMethod(0x06009d28))?.Owners.Contains(plugin.HarmonyInstance.Id)==true,"Extra accuracy transpiler missing");
            var flags = BindingFlags.NonPublic | BindingFlags.Static;
            var readDamage = typeof(PistolReadPatch).GetMethod("ReadDamage", flags)
                .MakeGenericMethod(build.RangeConstructor.DeclaringType);
            var readAp = typeof(PistolReadPatch).GetMethod("ReadAp", flags);
            if(modern)
            {
                var rifle=FormatterServices.GetUninitializedObject(type);
                var nativeRanges=(IList)Activator.CreateInstance(build.GetDamage.ReturnType);
                nativeRanges.Add(build.RangeConstructor.Invoke(new[]{build.Mechanical,(object)13,42}));
                type.GetField("d",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(rifle,nativeRanges);
                setSubtype.Invoke(rifle,new[]{Enum.Parse(enumType,"AssaultRifle_762")});
                var setVisualKey=module.ResolveMethod(0x060089df);
                foreach(var key in new[]{"rifle.1.1","rifle.1.1.i","rifle.1.1.s1","rifle.1.1.s4","rifle.1.1.ms4","rifle.1.1.amrss4"})
                {
                    setVisualKey.Invoke(rifle,new object[]{key});
                    build.SetAttackAp.Invoke(rifle,new object[]{key=="rifle.1.1.amrss4"?11:key=="rifle.1.1"?13:15});
                    var want=build.RangeConstructor.Invoke(new[]{build.Mechanical,(object)39,55});
                    Check(want.Equals(((IList)readDamage.Invoke(null,new[]{rifle}))[0]),"Scoped native rifle damage "+key);
                    Check((int)readAp.Invoke(null,new[]{rifle})==(key=="rifle.1.1.amrss4"?8:key=="rifle.1.1"?10:12),"Scoped native rifle AP "+key);
                }
            }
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
                if (modern)
                {
                    var setVisual = module.ResolveMethod(0x060089df);
                    var setTechnical = type.GetMethod("k", new[] { typeof(string) });
                    Check(setTechnical != null, "Technical setter missing");
                    foreach (var model in new[] { "pistol.1.1", "pistol.1.1.el" })
                    {
                        setVisual.Invoke(definition, new object[] { model });
                        var want = build.RangeConstructor.Invoke(new[] { build.Mechanical,
                            (object)PistolSettings.ScaleBound(values[0],8,11), PistolSettings.ScaleBound(values[1],20,19) });
                        Check(want.Equals(((IList)readDamage.Invoke(null, new[] { definition }))[0]), "Model override " + model);
                        Check((int)readAp.Invoke(null, new[] { definition }) == 12, "Inherited AP");
                    }
                    setTechnical.Invoke(definition, new object[] { "unique" });
                    Check(expected.Equals(((IList)readDamage.Invoke(null, new[] { definition }))[0]), "Predefined model exclusion");
                    setTechnical.Invoke(definition, new object[] { null });
                    setVisual.Invoke(definition, new object[] { "sniper.3.2.2" });
                    setSubtype.Invoke(definition, new[] { Enum.Parse(enumType, "Sniper_86") });
                    Check((int)readAp.Invoke(null, new[] { definition }) == 27, "Model-only AP");
                    setVisual.Invoke(definition, new object[] { null });
                    Check(originalRange.Equals(original[0]) && (int)build.GetAttackAp.Invoke(definition, null) == 16, "Model changed backing values");
                }
                setSubtype.Invoke(definition, new[] { other });
                if (!modern)
                    Check(ReferenceEquals(original, readDamage.Invoke(null, new[] { definition })) &&
                        (int)readAp.Invoke(null, new[] { definition }) == 16, "Other caliber changed.");
                else
                {
                    foreach (var test in new[]
                    {
                        new { Name = "Pistol_9", Percent = 125, Ap = 14 },
                        new { Name = "Pistol_44", Percent = 125, Ap = 14 },
                        new { Name = "Pistol_762", Percent = 125, Ap = 14 },
                        new { Name = "Smg_5", Percent = 200, Ap = 16 },
                        new { Name = "Smg_762", Percent = 200, Ap = 9 },
                        new { Name = "Smg_86", Percent = 200, Ap = 16 },
                        new { Name = "AssaultRifle_762", Percent = 100, Ap = 18 },
                        new { Name = "AssaultRifle_86", Percent = 100, Ap = 18 },
                        new { Name = "AssaultRifle_9", Percent = 100, Ap = 18 },
                        new { Name = "Sniper_86", Percent = 50, Ap = 16 },
                        new { Name = "Sniper_127", Percent = 100, Ap = 16 },
                        new { Name = "Sniper_762", Percent = 100, Ap = 16 },
                        new { Name = "Pistol_Laser", Percent = 100, Ap = 16 },
                        new { Name = "Knife", Percent = 100, Ap = 16 }
                    })
                    {
                        setSubtype.Invoke(definition, new[] { Enum.Parse(enumType, test.Name) });
                        var changed = (IList)readDamage.Invoke(null, new[] { definition });
                        var want = build.RangeConstructor.Invoke(new[] { build.Mechanical,
                            (object)PistolReadPatch.Scale(values[0], test.Percent),
                            PistolReadPatch.Scale(values[1], test.Percent) });
                        Check(want.Equals(changed[0]) && (int)readAp.Invoke(null, new[] { definition }) == test.Ap,
                            "Wrong rule: " + test.Name);
                        Check(ReferenceEquals(original, build.GetDamage.Invoke(definition, null)) &&
                            originalRange.Equals(original[0]) && (int)build.GetAttackAp.Invoke(definition, null) == 16,
                            "Stored values changed: " + test.Name);
                        Check(test.Percent != 100 || ReferenceEquals(changed, original), "Vanilla range copied.");
                    }
                }
            }
            Console.WriteLine(modern ? "FirearmGameProbe passed" : "PistolGameProbe passed");
        }
    }
}
