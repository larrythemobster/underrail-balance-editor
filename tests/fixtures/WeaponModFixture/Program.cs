using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.IO;
using System.Text;
using UnderrailBalance;
using HarmonyLib;
using UnderrailBalance.Plugin;

namespace WeaponModFixture
{
    public enum DamageType { Mechanical, Heat }

    public struct DamageRange
    {
        public DamageType Type;
        public int Minimum;
        public int Maximum;

        public DamageRange(DamageType type, int minimum, int maximum)
        {
            Type = type;
            Minimum = minimum;
            Maximum = maximum;
        }

        public DamageType GetDamageType() { return Type; }
        public int GetMinimum() { return Minimum; }
        public int GetMaximum() { return Maximum; }
    }

    public class Definition { }

    public sealed class WeaponDefinition : Definition
    {
        public IList Damage;
        public IList GetDamage() { return Damage; }
        public int AttackAp = 12;
        public void SetAttackAp(int value) { AttackAp = value; }
    }

    public static class DefinitionLoader
    {
        public static Definition Current;

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static Definition Load(string path, bool logError) { return Current; }
    }

    internal static class Program
    {
        private static readonly DamageRange Original = new DamageRange(DamageType.Mechanical, 5, 9);
        private static readonly DamageRange Other = new DamageRange(DamageType.Heat, 2, 4);

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new Exception(message);
        }

        private static WeaponDefinition Weapon(IList ranges) { return new WeaponDefinition { Damage = ranges }; }
        private static List<DamageRange> Ranges(params DamageRange[] ranges) { return new List<DamageRange>(ranges); }
        private static void Load(Definition definition, string path)
        {
            DefinitionLoader.Current = definition;
            DefinitionLoader.Load(path, false);
        }

        private static void ExpectRange(DamageRange actual, DamageType type, int min, int max, string message)
        {
            Assert(actual.Type == type && actual.Minimum == min && actual.Maximum == max, message);
        }

        private static void ExpectInvalidConfig(string settings)
        {
            try
            {
                WeaponSettings.Read(new MemoryStream(Encoding.UTF8.GetBytes(settings)));
            }
            catch (InvalidDataException)
            {
                return;
            }
            throw new Exception("Accepted invalid weapon settings: " + settings);
        }

        private static void Main(string[] args)
        {
            if(args.Length==1&&args[0]=="--probe-world-assembly"){WorldAssemblyProbe.Run();return;}if(args.Length==1&&args[0]=="--probe-armor-assembly"){ArmorAssemblyProbe.Run();return;}
            if(args.Length==1&&args[0]=="--probe-taser-assembly"){TaserAssemblyProbe.Run();return;}
            if(args.Length==1&&args[0]=="--probe-preset-assembly"){PresetAssemblyProbe.Run();return;}
            if(args.Length==1&&args[0]=="--probe-feat-assembly"){FeatAssemblyProbe.Run();return;}
            if (args.Length == 1 && (args[0] == "--probe-game-assembly" || args[0] == "--probe-firearm-assembly"))
            {
                GameAssemblyProbe.Run(args[0] == "--probe-firearm-assembly");
                return;
            }

            GeneratedArmorFixture.Run(); FirearmRuleFixture.Run(); EconomyFixture.Run(); LootFixture.Run(); CraftingFixture.Run(); MeleeFixture.Run(); FeatFixture.Run();
            const string valid = "schemaVersion=2\n[jackknife]\nminimumDamage=30\nmaximumDamage=45\n[boningknife]\nbaseAttackAp=20\n";
            var rules = WeaponSettings.Read(new MemoryStream(Encoding.UTF8.GetBytes(valid)));
            ExpectInvalidConfig(valid.Replace("schemaVersion=2", "schemaVersion=1"));
            ExpectInvalidConfig(valid.Replace("minimumDamage=30", "minimumDamage=0"));
            ExpectInvalidConfig(valid.Replace("maximumDamage=45", "maximumDamage=101"));
            ExpectInvalidConfig(valid.Replace("maximumDamage=45", "maximumDamage=29"));
            ExpectInvalidConfig(valid.Replace("maximumDamage=45\n", ""));
            ExpectInvalidConfig(valid.Replace("baseAttackAp=20", "baseAttackAp=0"));
            ExpectInvalidConfig(valid.Replace("baseAttackAp=20", "baseAttackAp=51"));
            ExpectInvalidConfig(valid.Replace("[boningknife]", "[jackknife]"));
            ExpectInvalidConfig(valid.Replace("[boningknife]", "[other]"));
            ExpectInvalidConfig(valid + "baseAttackAp=30\n");
            ExpectInvalidConfig(valid + "other=1\n");

            var notices = new List<string>();
            var harmony = new Harmony("underrailbalance.fixture");
            WeaponPatch.Install(harmony, typeof(DefinitionLoader).GetMethod("Load"),
                typeof(WeaponDefinition).GetMethod("GetDamage"), typeof(DamageRange).GetMethod("GetDamageType"),
                typeof(WeaponDefinition).GetMethod("SetAttackAp"),
                typeof(DamageRange).GetConstructor(new[] { typeof(DamageType), typeof(int), typeof(int) }),
                DamageType.Mechanical, rules, notices.Add);

            var unrelated = Weapon(Ranges(Original));
            Load(unrelated, null);
            ExpectRange((DamageRange)unrelated.Damage[0], DamageType.Mechanical, 5, 9, "Null path changed an item.");
            Load(unrelated, @"weapons\other");
            ExpectRange((DamageRange)unrelated.Damage[0], DamageType.Mechanical, 5, 9, "Unrelated item changed.");
            Load(unrelated, @"weapons\jackknife.item");
            ExpectRange((DamageRange)unrelated.Damage[0], DamageType.Mechanical, 5, 9, "A suffixed path matched.");
            Assert(unrelated.AttackAp == 12, "Unmatched keys changed AP.");

            var weapon = Weapon(Ranges(Other, Original));
            Load(weapon, @"WEAPONS\JACKKNIFE");
            ExpectRange((DamageRange)weapon.Damage[0], DamageType.Heat, 2, 4, "Non-mechanical range changed.");
            ExpectRange((DamageRange)weapon.Damage[1], DamageType.Mechanical, 30, 45, "Mechanical range was not configured.");
            Load(weapon, "weapons/jackknife");
            ExpectRange((DamageRange)weapon.Damage[1], DamageType.Mechanical, 30, 45, "Repeated lookup changed the configured range.");
            Assert(weapon.Damage.Count == 2, "Repeated lookup changed range count.");
            Assert(weapon.AttackAp == 12, "Damage-only profile changed AP.");

            var apOnly = Weapon(Ranges(Original));
            Load(apOnly, @"weapons\boningknife");
            Assert(apOnly.AttackAp == 20, "AP-only profile did not change AP.");
            ExpectRange((DamageRange)apOnly.Damage[0], DamageType.Mechanical, 5, 9, "AP-only profile changed damage.");
            Load(apOnly, "weapons/boningknife");
            Assert(apOnly.AttackAp == 20, "Repeated lookup compounded the AP override.");

            Load(null, "weapons/jackknife");
            Load(new Definition(), "weapons/jackknife");
            Load(Weapon(null), "weapons/jackknife");
            var noMechanical = Weapon(Ranges(Other));
            Load(noMechanical, "weapons/jackknife");
            ExpectRange((DamageRange)noMechanical.Damage[0], DamageType.Heat, 2, 4, "Non-mechanical-only list changed.");
            var duplicate = Weapon(Ranges(Original, Original));
            Load(duplicate, "weapons/jackknife");
            var readOnly = Weapon(ArrayList.ReadOnly(new ArrayList { Original }));
            Load(readOnly, "weapons/jackknife");
            ExpectRange((DamageRange)readOnly.Damage[0], DamageType.Mechanical, 5, 9, "Read-only list changed.");
            ExpectRange((DamageRange)duplicate.Damage[0], DamageType.Mechanical, 5, 9, "Ambiguous list changed.");
            ExpectRange((DamageRange)duplicate.Damage[1], DamageType.Mechanical, 5, 9, "Ambiguous list changed.");
            var nullRange = Weapon(new ArrayList { Original, null });
            Load(nullRange, "weapons/jackknife");
            ExpectRange((DamageRange)nullRange.Damage[0], DamageType.Mechanical, 5, 9, "List with null range changed.");
            var wrongRange = Weapon(new ArrayList { Original, "not a range" });
            Load(wrongRange, "weapons/jackknife");
            ExpectRange((DamageRange)wrongRange.Damage[0], DamageType.Mechanical, 5, 9, "List with wrong range type changed.");
            Assert(notices.Count == 3, "Expected two successes and one shape warning, got " + notices.Count);
            PistolFixture.Run();
            Console.WriteLine("WeaponModFixture passed");
        }
    }
}
