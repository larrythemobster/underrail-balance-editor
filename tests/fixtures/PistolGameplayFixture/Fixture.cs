using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using BepInEx;
using BepInEx.NET.Common;
using BepInEx.Logging;
using HarmonyLib;

namespace UnderrailBalance.Testing
{
    // Separate disposable test plugin, never distributed with the balance editor.
    [BepInPlugin("underrailbalance.testing.pistol", "Pistol Gameplay Fixture (TEST ONLY)", "0.1.0")]
    public sealed class Fixture : BasePlugin
    {
        private static ManualLogSource logger;
        private static Module game;
        private static bool attempted;
        private static bool reportedAp;
        private const string Hash = "c76248ff1082ce852fbcec25349cd2e15a80696bcee3f1b7e1d74bb19daa8a7c";
        public override void Load()
        {
            if (!File.Exists(Path.Combine(Paths.ConfigPath, "underrailbalance.testing.pistol.enable"))) return;
            logger = Log;
            try
            {
                using (var stream = File.OpenRead(Paths.ExecutablePath))
                using (var sha = SHA256.Create())
                    if (BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant() != Hash)
                        throw new InvalidOperationException("Unsupported fixture build.");
                game = AppDomain.CurrentDomain.GetAssemblies().Single(a => !a.IsDynamic &&
                    string.Equals(a.Location, Paths.ExecutablePath, StringComparison.OrdinalIgnoreCase)).ManifestModule;
                if (game.ModuleVersionId != new Guid("36eb253f-6e79-4887-af36-33cd9f957ba4"))
                    throw new InvalidOperationException("Unsupported fixture MVID.");
                var method = game.ResolveMethod(0x0600bef2);
                HarmonyInstance.Patch(method, postfix: new HarmonyMethod(typeof(Fixture).GetMethod("AfterTooltip",
                    BindingFlags.NonPublic | BindingFlags.Static)));
                Log.LogInfo("TEST ONLY: hover a weapon while playing Modtest to prepare two disposable Hawkers.");
            }
            catch (Exception e) { Log.LogError(e); }
        }
        private static Type T(string name) => game.Assembly.GetType(name, true);
        private static MethodInfo M(Type t, string name, params Type[] args) =>
            t.GetMethod(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance, null, args, null);
        private static void AfterTooltip(object __2)
        {
            if (!File.Exists(Path.Combine(Paths.ConfigPath, "underrailbalance.testing.pistol.enable")) ||
                __2 == null || (string)T("efk").GetProperty("Name").GetValue(__2, null) != "Modtest") return;
            if (attempted)
            {
                if (!reportedAp)
                {
                    try
                    {
                        var offense = T("efk").GetProperty("Offense").GetValue(__2, null);
                        var active = M(T("dcu"), "u").Invoke(offense, null);
                        var def = T("cd1").GetProperty("TypedDefinition").GetValue(active, null);
                        if (def != null && ((string)M(T("bk3"), "az").Invoke(def, null)).Contains("Hawker"))
                        {
                            reportedAp = true;
                            logger.LogInfo("FIXTURE active Hawker normal attack AP=" + game.ResolveMethod(0x06009cb1).Invoke(offense, null));
                        }
                    }
                    catch (Exception e) { reportedAp = true; logger.LogError("FIXTURE AP check failed: " + e); }
                }
                return;
            }
            attempted = true;
            if (File.ReadAllText(Path.Combine(Paths.ConfigPath, "underrailbalance.testing.pistol.enable")).Trim() == "combat")
            {
                try { PrepareCombat(__2); }
                catch (Exception e) { logger.LogError("COMBAT fixture failed: " + e); }
                return;
            }
            if (File.ReadAllText(Path.Combine(Paths.ConfigPath, "underrailbalance.testing.pistol.enable")).Trim() == "catalog")
            {
                try { ProbeCatalog(__2); }
                catch (Exception e) { logger.LogError("CATALOG failed: " + e); }
                return;
            }
            try
            {
                var load = M(T("zp"), "a", typeof(string));
                var recipe = Activator.CreateInstance(T("ezh"));
                var dictType = typeof(Dictionary<,>).MakeGenericType(typeof(string), T("coh"));
                var build = M(T("cwp"), "a", T("efk"), dictType);
                var name = M(T("bk3"), "az");
                var bag = T("efk").GetProperty("Bag").GetValue(__2, null);
                var insert = M(T("dcw"), "z3", T("coh"), typeof(bool));
                var results = new List<object>();
                var craftInputs = new List<object>();
                foreach (var quality in new[] { 20, 60 })
                {
                    object found = null;
                    for (int i = 1; i <= 4 && found == null; i++)
                    {
                        var frame = load.Invoke(null, new object[] { "Weapons\\PistolFrame" + i });
                        var barrel = load.Invoke(null, new object[] { "Weapons\\Barrel5" });
                        if (frame == null || barrel == null) continue;
                        T("fv").GetProperty("QualityLevel").SetValue(frame, quality, null);
                        var components = (IDictionary)Activator.CreateInstance(dictType);
                        components.Add("frame", frame);
                        components.Add("barrel", barrel);
                        components.Add("enhancement1", null);
                        components.Add("enhancement2", null);
                        var output = build.Invoke(recipe, new[] { null, components });
                        if (output == null) continue;
                        var weapon = M(T("cfe"), "a").Invoke(output, null);
                        if (weapon == null) continue;
                        var definition = T("coh").GetProperty("Definition").GetValue(weapon, null);
                        if (!((string)name.Invoke(definition, null)).Contains("Hawker")) continue;
                        found = weapon;
                        craftInputs.Add(frame); craftInputs.Add(barrel);
                        var loaded = (IList)T("cd1").GetProperty("LoadedAmmo").GetValue(weapon, null);
                        var standard = Enum.Parse(T("TimelapseVertigo.Rules.Items.AmmoType"), "Caliber_5_Std");
                        loaded.Clear();
                        for (int round = 0; round < 20; round++) loaded.Add(standard);
                        var ranges = (IList)game.ResolveMethod(0x06008973).Invoke(definition, null);
                        var rawAp = game.ResolveMethod(0x0600898f).Invoke(definition, null);
                        var text = Activator.CreateInstance(T("ecs"));
                        game.ResolveMethod(0x0600bef2).Invoke(null, new[] { text, weapon, __2 });
                        logger.LogInfo("FIXTURE Q" + quality + " stored damage=" + ranges[0] +
                            ", stored AP=" + rawAp + "; actual tooltip=" + M(T("ecs"), "a").Invoke(text, null));
                    }
                    if (found == null) throw new InvalidOperationException("No Hawker recipe output at quality " + quality);
                    results.Add(found);
                }
                                foreach (var item in results) insert.Invoke(bag, new[] { item, (object)false });
                if (File.ReadAllText(Path.Combine(Paths.ConfigPath, "underrailbalance.testing.pistol.enable")).Trim() == "craft")
                {
                    var blueprint = M(T("ez2"), "a", typeof(string)).Invoke(null, new object[] { "blueprints\\pistol" });
                    if (blueprint == null) throw new InvalidOperationException("Missing pistol blueprint");
                    insert.Invoke(bag, new[] { blueprint, (object)false });
                    foreach (var item in craftInputs) insert.Invoke(bag, new[] { item, (object)false });
                    logger.LogInfo("FIXTURE crafting inputs added: blueprint, Q20/Q60 frames, barrels.");
                }
                logger.LogInfo("FIXTURE: two real recipe outputs added to disposable Modtest inventory. Remove enable marker before creating a separate disposable test save.");
            }
            catch (Exception e) { logger.LogError("FIXTURE failed: " + e); }
        }

        // Exercise actual asset-backed recipes without giving items to the player or modifying saves.
        private static void ProbeCatalog(object actor)
        {
            var load = M(T("zp"), "a", typeof(string));
            var dictType = typeof(Dictionary<,>).MakeGenericType(typeof(string), T("coh"));
            var build = M(T("cwp"), "a", T("efk"), dictType);
            int count = 0;
            foreach (var family in new[]
            {
                new { Type = "ezh", Frame = "PistolFrame", Barrels = new[] { "5", "762", "9", "44" }, Scope = false },
                new { Type = "d81", Frame = "SmgFrame", Barrels = new[] { "5", "762", "86" }, Scope = false },
                new { Type = "dp", Frame = "AssaultRifleFrame", Barrels = new[] { "762", "86", "9" }, Scope = false },
                new { Type = "coo", Frame = "SniperFrame", Barrels = new[] { "762", "86", "127" }, Scope = true }
            })
            {
                var recipe = Activator.CreateInstance(T(family.Type));
                int familyCount = 0;
                for (int index = 1; index <= 4; index++)
                foreach (var caliber in family.Barrels)
                {
                    var frame = load.Invoke(null, new object[] { "Weapons\\" + family.Frame + index });
                    var barrel = load.Invoke(null, new object[] { "Weapons\\Barrel" + caliber });
                    if (frame == null || barrel == null) throw new InvalidOperationException("Component missing: " + family.Frame + index + "/" + caliber);
                    T("fv").GetProperty("QualityLevel").SetValue(frame, 40, null);
                    var components = (IDictionary)Activator.CreateInstance(dictType);
                    components.Add("frame", frame);
                    components.Add("barrel", barrel);
                    components.Add("enhancement1", null);
                    components.Add("enhancement2", null);
                    if (family.Scope)
                        components.Add("scope", load.Invoke(null, new object[] { "Weapons\\Scope" }));
                    var output = build.Invoke(recipe, new[] { null, components });
                    var weapon = output == null ? null : M(T("cfe"), "a").Invoke(output, null);
                    if (weapon == null) continue; // Legitimately incompatible frame/barrel.
                    var def = T("coh").GetProperty("Definition").GetValue(weapon, null);
                    var subtype = game.ResolveMethod(0x06008963).Invoke(def, null);
                    var model = M(T("bk3"), "a3").Invoke(def, null);
                    var name = M(T("bk3"), "az").Invoke(def, null);
                    var ranges = (IList)game.ResolveMethod(0x06008973).Invoke(def, null);
                    var rawAp = game.ResolveMethod(0x0600898f).Invoke(def, null);
                    var text = Activator.CreateInstance(T("ecs"));
                    game.ResolveMethod(0x0600bef2).Invoke(null, new[] { text, weapon, actor });
                    var tooltip = (string)M(T("ecs"), "a").Invoke(text, null);
                    var summary = string.Join(" | ", tooltip.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                        .Where(line => line.Contains("Damage:") || line.Contains("Base action points:")));
                    logger.LogInfo("CATALOG " + family.Frame + index + "/" + caliber + " name=" + name +
                        " subtype=" + subtype + " model=" + model + " stored=" + ranges[0] +
                        " AP=" + rawAp + " tooltip=" + summary);
                    familyCount++;
                    count++;
                }
                if (familyCount == 0) throw new InvalidOperationException("No outputs for " + family.Frame);
                logger.LogInfo("CATALOG family " + family.Frame + " outputs=" + familyCount);
            }
            logger.LogInfo("CATALOG complete: " + count + " actual recipe outputs; no items inserted.");
        }

        private static void PrepareCombat(object actor)
        {
            var load = M(T("zp"), "a", typeof(string));
            var dictType = typeof(Dictionary<,>).MakeGenericType(typeof(string), T("coh"));
            var build = M(T("cwp"), "a", T("efk"), dictType);
            var bag = T("efk").GetProperty("Bag").GetValue(actor, null);
            var insert = M(T("dcw"), "z3", T("coh"), typeof(bool));
            var weapons = new List<object>();
            foreach (var family in new[]
            {
                new { Type = "d81", Frame = "SmgFrame1", Caliber = "5", Scope = false },
                new { Type = "dp", Frame = "AssaultRifleFrame1", Caliber = "762", Scope = false },
                new { Type = "coo", Frame = "SniperFrame3", Caliber = "762", Scope = true }
            })
            {
                var frame = load.Invoke(null, new object[] { "Weapons\\" + family.Frame });
                var barrel = load.Invoke(null, new object[] { "Weapons\\Barrel" + family.Caliber });
                T("fv").GetProperty("QualityLevel").SetValue(frame, 40, null);
                var components = (IDictionary)Activator.CreateInstance(dictType);
                components.Add("frame", frame);
                components.Add("barrel", barrel);
                components.Add("enhancement1", null);
                components.Add("enhancement2", null);
                if (family.Scope) components.Add("scope", load.Invoke(null, new object[] { "Weapons\\Scope" }));
                var output = build.Invoke(Activator.CreateInstance(T(family.Type)), new[] { null, components });
                var weapon = M(T("cfe"), "a").Invoke(output, null);
                var loaded = (IList)T("cd1").GetProperty("LoadedAmmo").GetValue(weapon, null);
                var standard = Enum.Parse(T("TimelapseVertigo.Rules.Items.AmmoType"), "Caliber_" + family.Caliber + "_Std");
                loaded.Clear();
                for (int round = 0; round < 10; round++) loaded.Add(standard);
                weapons.Add(weapon);
                var def = T("coh").GetProperty("Definition").GetValue(weapon, null);
                logger.LogInfo("COMBAT prepared " + M(T("bk3"), "az").Invoke(def, null) + " with 10 rounds.");
            }
            foreach (var item in weapons) insert.Invoke(bag, new[] { item, (object)false });
            logger.LogInfo("COMBAT fixture complete; disposable inventory only.");
        }
    }
}
