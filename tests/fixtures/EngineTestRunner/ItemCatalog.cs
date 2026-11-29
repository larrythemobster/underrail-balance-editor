using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx;

namespace UnderrailBalance.Testing
{
    public sealed partial class Runner
    {
        private static string ItemCatalog()
        {
            var create = Map(0x06008903, "2230a9bcf0a95e8c3a1240312e5e019e83a57463edc021f1adc7995493823f6b", "ez2", "a");
            var name = Map(0x060089DA, "9cd3828324098c56dde2cbe6b6e18e99304a065b3ad09a6f8d1f455eb6cf080a", "bk3", "az");
            var technicalId = Map(0x060089E2, "fd07f583ce562732939acc7ca4bf71fde94f54d60d69ef0d5fa732243df7c8be", "bk3", "a5");
            var visual = Map(0x060089DE, "f2c628b39c5cbf77aac3565ff7a6980da3f8bf421b1b1fbb49bcd7c91ecee85f", "bk3", "a3");
            var root = Path.Combine(Path.GetDirectoryName(Paths.ExecutablePath), "data", "rules", "items");
            var item = T("coh");
            var defType = T("bk3");
            var definition = item.GetProperty("Definition");
            var provider = item.GetProperty("DefinitionProvider");
            var weight = item.GetProperty("SingleItemWeight");
            var value = item.GetProperty("SingleItemValue");
            var maxDurability = item.GetProperty("MaxDurability");
            var maxEnergy = item.GetProperty("MaxBattery");
            var questFlag = defType.GetField("v");
            var maxStack = Map(0x060089E4, "6c245411d08806403512d61a6f1482c3244f226142cd3474a15cf91d5d60cdd7", "bk3", "be");
            var baseValue = Map(0x060089EE, "8e6fec61a22fee33010798836ba88128e30768dda9be70e13f02716f542a03a5", "bk3", "bf");
            var results = new List<object>();
            var skipped = new List<string>();
            var errors = new List<object>();
            foreach (string group in new[] { "ammo", "armor", "components", "consumables", "devices", "expendables", "grenades", "luxury", "misc", "traps", "vehicleparts", "weapons" })
            {
                var folder = Path.Combine(root, group);
                if (!Directory.Exists(folder)) continue;
                foreach (var file in Directory.GetFiles(folder, "*.item", SearchOption.AllDirectories).OrderBy(x => x, StringComparer.Ordinal))
                {
                    string path = file.Substring(root.Length + 1, file.Length - root.Length - 6);
                    try
                    {
                        var instance = create.Invoke(null, new object[] { path });
                        var def = instance == null ? null : definition.GetValue(instance, null);
                        var display = def == null ? null : (string)name.Invoke(def, null);
                        if (string.IsNullOrWhiteSpace(display) || display == "Unknown" || (bool)questFlag.GetValue(def) || T("a54").IsInstanceOfType(def))
                        {
                            skipped.Add(path);
                            continue;
                        }
                        var source = provider.GetValue(instance, null);
                        var sourceType = source.GetType();
                        const string library = "TimelapseVertigo.Rules.Items.LibraryItemDefinitionProvider`1";
                        string key = sourceType.IsGenericType && sourceType.GetGenericTypeDefinition().FullName == library
                            ? (string)sourceType.GetField("a", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly).GetValue(source)
                            : null;
                        results.Add(new {
                            path, key, group, name = display, type = def.GetType().Name, id = technicalId.Invoke(def, null), model = visual.Invoke(def, null),
                            weight = weight.GetValue(instance, null), value = value.GetValue(instance, null), baseValue = baseValue.Invoke(def, null),
                            stackLimit = maxStack.Invoke(def, null), durability = maxDurability.GetValue(instance, null), energy = maxEnergy.GetValue(instance, null)
                        });
                    }
                    catch (Exception e) { errors.Add(new { path, error = e.GetBaseException().Message }); }
                }
            }
            return Json(new { ok = results.Count != 0 && errors.Count == 0, suite = "item-catalog", build = "c76248ff1082ce852fbcec25349cd2e15a80696bcee3f1b7e1d74bb19daa8a7c", results, skipped, errors });
        }
    }
}
