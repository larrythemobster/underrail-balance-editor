using System;
using System.IO;
using System.Text;
using UnderrailBalance.Plugin;

namespace WeaponModFixture
{
    internal enum FirearmSubtype
    {
        Pistol_5, Pistol_762, Pistol_9, Pistol_44,
        Smg_5, Smg_762, Smg_86,
        AssaultRifle_762, AssaultRifle_86, AssaultRifle_9,
        Sniper_762, Sniper_86, Sniper_127, Knife, Pistol_Laser
    }

    internal static class FirearmRuleFixture
    {
        private static FirearmRules Parse(string value) =>
            FirearmRules.Read(new MemoryStream(Encoding.UTF8.GetBytes(value)));
        private static void Check(bool ok, string message)
        {
            if (!ok) throw new InvalidOperationException(message);
        }
        private static void Invalid(string value)
        {
            try { Parse(value); } catch (InvalidDataException) { return; }
            throw new InvalidOperationException("Invalid firearm profile accepted: " + value);
        }
        internal static void Run()
        {
            const string header = "schemaVersion=1\n";
            var rules = Parse(header + "[category:pistol]\ndamagePercent=150\nbaseAttackAp=12\n" +
                "[subtype:Pistol_9]\ndamagePercent=100\n[category:smg]\nbaseAttackAp=8\n" +
                "[subtype:Sniper_86]\ndamagePercent=90\n").Bind(typeof(FirearmSubtype));
            Check(rules.Count == 8, "Unexpected rule count");
            Check(rules[FirearmSubtype.Pistol_5].DamagePercent == 150 && rules[FirearmSubtype.Pistol_5].BaseAttackAp == 12, "Category");
            Check(rules[FirearmSubtype.Pistol_9].DamagePercent == 100 && rules[FirearmSubtype.Pistol_9].BaseAttackAp == 12, "Field override");
            Check(!rules[FirearmSubtype.Smg_86].DamagePercent.HasValue && rules[FirearmSubtype.Smg_86].BaseAttackAp == 8, "AP only");
            Check(rules[FirearmSubtype.Sniper_86].DamagePercent == 90 && !rules[FirearmSubtype.Sniper_86].BaseAttackAp.HasValue, "Damage only");
            Check(!rules.ContainsKey(FirearmSubtype.Knife) && !rules.ContainsKey(FirearmSubtype.Pistol_Laser), "Unexpected category");
            Check(Parse(header).Bind(typeof(FirearmSubtype)).Count == 0, "Empty profile");
            Invalid("schemaVersion=2");
            Invalid(header + "damagePercent=150");
            Invalid(header + "[category:unknown]\nbaseAttackAp=12");
            Invalid(header + "[subtype:Knife]\nbaseAttackAp=12");
            Invalid(header + "[category:pistol]");
            Invalid(header + "[category:pistol]\nbaseAttackAp=12\nbaseAttackAp=15");
            Invalid(header + "[category:pistol]\nbaseAttackAp=12\n[category:pistol]\ndamagePercent=125");
            Invalid(header + "[category:pistol]\ndamagePercent=301");
            Invalid(header + "[category:pistol]\ndamagePercent=24");
            Invalid(header + "[category:pistol]\nbaseAttackAp=51");
            Invalid(header + "[category:pistol]\nbaseAttackAp=0");
            Invalid(header + "[category:pistol]\nunknown=12");
            Invalid(header + new string('#', 32768));
            var profile = Parse(header + "[category:pistol]\nbaseAttackAp=14\n[subtype:Pistol_5]\ndamagePercent=125\n[model:Hawker]\ndamagePercent=150\n[model:Reaper]\nbaseAttackAp=27\n");
            var inherited = profile.Bind(typeof(FirearmSubtype))[FirearmSubtype.Pistol_5];
            Check(profile.HasModels, "Model profile");
            foreach (var key in new[] { "pistol.1.1", "pistol.1.1.el", "pistol.1.1.t" })
            {
                var r = profile.ResolveModel(FirearmSubtype.Pistol_5, key, null, inherited);
                Check(r.DamagePercent == 150 && r.BaseAttackAp == 14, "Model inheritance " + key);
            }
            foreach (var key in new[] { "pistol.3.1", "pistol.1.2", "pistol.1.11", "pistol.1.1.bad", "pistol.1.1.le", "pistol.1.1.", null })
                Check(ReferenceEquals(inherited, profile.ResolveModel(FirearmSubtype.Pistol_5, key, null, inherited)), "Unexpected match " + key);
            Check(ReferenceEquals(inherited, profile.ResolveModel(FirearmSubtype.Pistol_5, "pistol.1.1", "unique", inherited)), "Predefined item matched");
            Check(profile.ResolveModel(FirearmSubtype.Sniper_86, "sniper.3.2.3.im", null, null).BaseAttackAp == 27, "Model-only sniper");
            Check(profile.ResolveModel(FirearmSubtype.Sniper_86, "sniper.3.2.4", null, null) == null, "Unknown scope");
            Invalid(header + "[model:Unknown]\nbaseAttackAp=12");
            Invalid(header + "[model:Hawker]\nbaseAttackAp=12\n[model:Hawker]\ndamagePercent=120");
            var extra = Parse(header + "[category:pistol]\ncriticalChance=25\ncriticalDamageBonus=200\nprecisionBonus=-15\noptimalRangePercent=150\nburstPrecision=20\nextraBurstRounds=3\nreloadCostPercent=75\n[model:Hawker]\ncriticalChance=0\n");
            var commonExtra=extra.Bind(typeof(FirearmSubtype))[FirearmSubtype.Pistol_5];
            var modelExtra=extra.ResolveModel(FirearmSubtype.Pistol_5,"pistol.1.1",null,commonExtra);
            Check(modelExtra.CriticalChance==0 && modelExtra.CriticalBonus==200 && modelExtra.PrecisionBonus==-15 && modelExtra.OptimalRangePercent==150 && modelExtra.BurstPrecision==20 && modelExtra.ExtraBurstRounds==3 && modelExtra.ReloadCostPercent==75,"Extra stat inheritance");
            Invalid(header+"[category:pistol]\ncriticalChance=101");
            Invalid(header+"[category:pistol]\ncriticalDamageBonus=-1");
            Invalid(header+"[category:pistol]\nprecisionBonus=-101");
            Invalid(header+"[category:pistol]\noptimalRangePercent=24"); Invalid(header+"[category:pistol]\noptimalRangePercent=301");
            Invalid(header+"[category:pistol]\nburstPrecision=101"); Invalid(header+"[category:pistol]\nextraBurstRounds=-1"); Invalid(header+"[category:pistol]\nextraBurstRounds=11"); Invalid(header+"[category:pistol]\nreloadCostPercent=0");
            var exact=Parse(header+"[category:pistol]\ndamagePercent=125\n[model:Hawker]\nbaseAttackAp=12\n[variant:Hawker@Pistol_5]\nbaseAttackAp=7\n[weapon:example@Weapons.1]\ndamagePercent=200");
            var baseRule=exact.Bind(typeof(FirearmSubtype))[FirearmSubtype.Pistol_5];
            Check(exact.ResolveModel(FirearmSubtype.Pistol_5,"pistol.1.1",null,baseRule).BaseAttackAp==7,"Variant override");
            Check(exact.ResolveModel(FirearmSubtype.Pistol_762,"pistol.1.2",null,baseRule).BaseAttackAp==12,"Other caliber inherits model");
            Check(exact.ResolveModel(FirearmSubtype.Pistol_5,"Weapons.1","example",baseRule).DamagePercent==200,"Named override");
            Check(ReferenceEquals(baseRule,exact.ResolveModel(FirearmSubtype.Pistol_5,"Weapons.2","example",baseRule)),"Named visual isolation");
            Invalid(header+"[variant:Hawker@Pistol_44]\nbaseAttackAp=7");
            Invalid(header+"[weapon:bad/id@Weapons.1]\nbaseAttackAp=7");
            Console.WriteLine("FirearmRuleFixture passed");
        }
    }
}
