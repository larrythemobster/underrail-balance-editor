using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace UnderrailBalance.Testing
{
    public sealed partial class Runner
    {
        private static string ItemWeight()
        {
            var context = T("bpo").GetMethods(BindingFlags.Public | BindingFlags.Static)
                .Single(m => m.Name == "GetServiceOrThrow" && m.IsGenericMethodDefinition && m.GetParameters().Length == 0)
                .MakeGenericMethod(T("cnk")).Invoke(null, null);
            var settings = T("d6f").GetField("g", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
            var prior = settings.GetValue(context);
            if (prior != null) return MeasureItemWeight();
            // At the main menu the native tooltip needs world UI settings. Use its ordinary defaults on the game thread.
            settings.SetValue(context, Activator.CreateInstance(settings.FieldType));
            try { return MeasureItemWeight(); }
            finally { settings.SetValue(context, prior); }
        }

        private static string MeasureItemWeight()
        {
            var create = Map(0x06008903, "2230a9bcf0a95e8c3a1240312e5e019e83a57463edc021f1adc7995493823f6b", "ez2", "a");
            var tip = Map(0x0600BEF9, "d12d14d47ebe8851499aace406bcb4dc8f94d8e723e884ce3ec81924e704e61a", "cq4", "a");
            var inventory = Map(0x06008A41, "a9b5467848720b71b34c626d896e670748ba97290ee41fa32d5e67d926122dd4", "dcw", "a");
            var carry = Map(0x06002B71, "2692b53ab29702e3a3278ce24c770e71788d88418b91689e9df75689c0da5dca", "efk", "k");
            var inspect = T("coh");
            var stacks = inspect.GetProperty("Stacks");
            var single = inspect.GetProperty("SingleItemWeight");
            var total = inspect.GetProperty("Weight");
            var value = inspect.GetProperty("ItemValue");
            var insert = M(T("dcw"), "z3", inspect, typeof(bool));
            var player = T("e3q");
            var getBag = M(T("efk"), "m");
            var carriedWeight = T("efk").GetField("bc", BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly);
            var actor = Activator.CreateInstance(player);
            var bag = getBag.Invoke(actor, null);
            var equipped = M(T("efk"), "w").Invoke(actor, null);
            var weapons = (IDictionary)M(T("acd"), "j").Invoke(equipped, null);
            var slot = weapons.Values.Cast<object>().First();
            var results = new List<object>();
            foreach (var spec in new[] {
                new { Name = "ammo", Path = "Ammo\\Caliber_5_Std", Count = 20 },
                new { Name = "medicine", Path = "Consumables\\Medicine\\HealthHypo", Count = 3 },
                new { Name = "equipped", Path = "Weapons\\Jackknife", Count = 1 },
                new { Name = "control", Path = "Weapons\\SteelCrowbar", Count = 1 },
                new { Name = "currency", Path = "Currency\\StygianCoin", Count = 30 },
                new { Name = "crafted", Path = "", Count = 1 }
            })
            {
                var item = spec.Path.Length == 0 ? MakeWeapon("ezh", "PistolFrame1", "5", false, 40) : create.Invoke(null, new object[] { spec.Path });
                stacks.SetValue(item, spec.Count, null);
                var body = Activator.CreateInstance(T("ecs"));
                tip.Invoke(null, new[] { body, item, (object)true, null, null });
                var description = ((string)M(T("ecs"), "a").Invoke(body, null)).Split('\r', '\n');
                var holder = Activator.CreateInstance(player);
                var row = getBag.Invoke(holder, null);
                insert.Invoke(row, new[] { item, (object)true });
                carry.Invoke(holder, null);
                results.Add(new {
                    name = spec.Name,
                    single = single.GetValue(item, null),
                    total = total.GetValue(item, null),
                    value = value.GetValue(item, null),
                    inventory = inventory.Invoke(row, null),
                    carried = carriedWeight.GetValue(holder),
                    tooltip = Array.Find(description, s => s.StartsWith("Weight:", StringComparison.OrdinalIgnoreCase))
                });
                if (spec.Name == "equipped") slot.GetType().GetField("a", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).SetValue(slot, item);
                else if (spec.Name == "ammo" || spec.Name == "medicine") insert.Invoke(bag, new[] { item, (object)true });
            }
            carry.Invoke(actor, null);
            double carried = (double)carriedWeight.GetValue(actor);
            return Json(new { ok = true, suite = "item-weight", carried, results });
        }
    }
}
