using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Web.Script.Serialization;

namespace UnderrailBalance.Plugin
{
    internal sealed class ItemTradeEligibility
    {
        private readonly Type currency;
        private readonly FieldInfo quest;
        private readonly MethodInfo properties,fixedValue;
        internal ItemTradeEligibility(Module module)
        {
            currency=module.Assembly.GetType("a54",true);
            var def=module.Assembly.GetType("bk3",true);
            quest=def.GetField("v");
            properties=SteamBuild.Verify(module,0x060089F2,"68a19ec308da7fd0a97c5f56084f13b7bef52665ea277a62b0e54ead5eadec14") as MethodInfo;
            if(properties==null||properties.DeclaringType!=def||quest.FieldType!=typeof(bool))throw new InvalidDataException("Unexpected item trade mapping.");
            fixedValue=properties.ReturnType.GetMethods().Single(m=>m.Name=="GetPrimitivePropertyValue"&&m.IsGenericMethodDefinition&&m.GetParameters().Length==2&&m.GetParameters()[0].ParameterType==typeof(string)).MakeGenericMethod(typeof(bool));
        }
        internal bool Editable(object def)
        {
            if(def==null||currency.IsInstanceOfType(def)||(bool)quest.GetValue(def))return false;
            var collection=properties.Invoke(def,null);
            if(collection==null)return true;
            return !(bool)fixedValue.Invoke(collection,new object[]{"FixedValue",false});
        }
    }
    internal static class NativeItemCatalog
    {
        internal const string FileName = "underrailbalance.item-catalog.json";

        internal static string Generate(Module module, string executable, out bool complete)
        {
            Type T(string name) => module.Assembly.GetType(name, true);
            MethodInfo Map(int token, string hash, string type, string name)
            {
                var method = SteamBuild.Verify(module, token, hash) as MethodInfo;
                if (method == null || method.DeclaringType.FullName != type || method.Name != name)
                    throw new InvalidDataException("Unexpected item catalog mapping.");
                return method;
            }
            var create = Map(0x06008903, "2230a9bcf0a95e8c3a1240312e5e019e83a57463edc021f1adc7995493823f6b", "ez2", "a");
            var displayName = Map(0x060089DA, "9cd3828324098c56dde2cbe6b6e18e99304a065b3ad09a6f8d1f455eb6cf080a", "bk3", "az");
            var technicalId = Map(0x060089E2, "fd07f583ce562732939acc7ca4bf71fde94f54d60d69ef0d5fa732243df7c8be", "bk3", "a5");
            var visual = Map(0x060089DE, "f2c628b39c5cbf77aac3565ff7a6980da3f8bf421b1b1fbb49bcd7c91ecee85f", "bk3", "a3");
            var root = Path.Combine(Path.GetDirectoryName(executable), "data", "rules", "items");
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
            var indestructible = defType.GetMethod("a9", Type.EmptyTypes);
            var currency = T("a54");
            var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var trade=new ItemTradeEligibility(module);
            var armor=new NativeArmorStats(module);
            var results = new List<object>();
            var skipped = new List<string>();
            var errors = new List<object>();
            foreach (string group in ItemSettings.Groups)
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
                        var display = def == null ? null : (string)displayName.Invoke(def, null);
                        if (string.IsNullOrWhiteSpace(display) || display == "Unknown" || (bool)questFlag.GetValue(def) || currency.IsInstanceOfType(def))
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
                        if (!ItemSettings.IsLibraryPath(key) || !string.Equals(key, path, StringComparison.OrdinalIgnoreCase) || !keys.Add(key))
                            throw new InvalidDataException("Item library path does not uniquely match its definition file.");
                        results.Add(new {
                            path, key, group, name = display, type = def.GetType().Name, id = technicalId.Invoke(def, null), model = visual.Invoke(def, null),
                            weight = weight.GetValue(instance, null), value = value.GetValue(instance, null), baseValue = baseValue.Invoke(def, null), tradeEditable=trade.Editable(def),
                            armor=armor.Catalog(def), stackLimit = maxStack.Invoke(def, null), durability = !(bool)indestructible.Invoke(def, null) ? maxDurability.GetValue(instance, null) : null, energy = EnergyWeaponPower.Native(() => maxEnergy.GetValue(instance, null))
                        });
                    }
                    catch (Exception e) { errors.Add(new { path, error = e.GetBaseException().Message }); }
                }
            }
            complete = results.Count != 0 && errors.Count == 0;
            return new JavaScriptSerializer().Serialize(new { ok = complete, suite = "item-catalog", catalogVersion=4, build = "c76248ff1082ce852fbcec25349cd2e15a80696bcee3f1b7e1d74bb19daa8a7c", results, skipped, errors });
        }
    }
}
