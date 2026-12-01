using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using HarmonyLib;
using UnderrailBalance.Plugin;

namespace WeaponModFixture
{
    internal enum PistolSubtype { Other, Pistol5 }
    internal sealed class PistolDefinition
    {
        internal readonly List<DamageRange> Ranges = new List<DamageRange>();
        internal int Ap = 16;
        internal PistolSubtype? Subtype = PistolSubtype.Pistol5;
        [MethodImpl(MethodImplOptions.NoInlining)]
        public List<DamageRange> GetDamage() { return Ranges; }
        [MethodImpl(MethodImplOptions.NoInlining)]
        public int GetAp() { return Ap; }
        public PistolSubtype? GetSubtype() { return Subtype; }
    }

    internal static class PistolFixture
    {
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static List<DamageRange> Display(PistolDefinition d) { return d.GetDamage(); }
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static int Attack(PistolDefinition d) { return d.GetAp(); }
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void Craft(PistolDefinition d) { d.GetDamage().Add(new DamageRange(DamageType.Mechanical, 10, 17)); }

        private static PistolSettings Parse(string s) => PistolSettings.Read(new MemoryStream(Encoding.UTF8.GetBytes(s)));
        private static void Assert(bool ok, string message) { if (!ok) throw new Exception(message); }
        private static MethodInfo M(Type t, string name) => t.GetMethod(name);
        private static void Invalid(string profile)
        {
            try { Parse(profile); } catch (InvalidDataException) { return; }
            throw new Exception("Invalid pistol profile accepted.");
        }

        internal static void Run()
        {
            var settings = Parse("schemaVersion=1\ndamagePercent=150\nbaseAttackAp=12\n");
            Assert(settings.DamagePercent == 150 && settings.BaseAttackAp == 12, "Settings");
            Assert(!Parse("schemaVersion=1").DamagePercent.HasValue, "Empty profile");
            Assert(!Parse("schemaVersion=1\nbaseAttackAp=12").DamagePercent.HasValue, "AP-only");
            Assert(!Parse("schemaVersion=1\ndamagePercent=150").BaseAttackAp.HasValue, "Damage-only");
            Invalid("schemaVersion=1\ndamagePercent=24");
            Invalid("schemaVersion=1\ndamagePercent=301");
            Invalid("schemaVersion=1\nbaseAttackAp=0");
            Invalid("schemaVersion=1\nbaseAttackAp=51");
            Invalid("schemaVersion=1\nbaseAttackAp=12\nbaseAttackAp=12");
            Invalid("schemaVersion=2");
            Invalid("schemaVersion=1\nunknown=1");
            Assert(PistolReadPatch.Scale(int.MaxValue, 300) == int.MaxValue, "Overflow");
            RunReadTests(settings);
            PistolReadPatch.Uninstall(new Harmony("underrailbalance.pistol.fixture"));
            var scaled=new PistolSettings(null,null,damageMin:8,damageMax:20,referenceMin:11,referenceMax:19);
            var t=typeof(PistolDefinition);var r=typeof(DamageRange);
            var harmony=new Harmony("underrailbalance.pistol.fixture.scaled");
            PistolReadPatch.Install(harmony,M(t,"GetDamage"),M(t,"GetAp"),M(t,"GetSubtype"),M(r,"GetDamageType"),M(r,"GetMinimum"),M(r,"GetMaximum"),
                r.GetConstructor(new[]{typeof(DamageType),typeof(int),typeof(int)}),PistolSubtype.Pistol5,DamageType.Mechanical,scaled,
                new PistolReadPatch.Site(M(typeof(PistolFixture),"Display"),1,0),new PistolReadPatch.Site(M(typeof(PistolFixture),"Attack"),0,1));
            foreach(var sample in new[]{new[]{6,10,4,11},new[]{11,19,8,20},new[]{22,38,16,40}})
            {
                var def=new PistolDefinition();def.Ranges.Add(new DamageRange(DamageType.Mechanical,sample[0],sample[1]));
                var result=Display(def);
                Assert(result[0].Minimum==sample[2]&&result[0].Maximum==sample[3],"Scaled independent bounds");
                Assert(def.Ranges[0].Minimum==sample[0]&&def.Ranges[0].Maximum==sample[1],"Native stored range unchanged");
            }
            PistolReadPatch.Uninstall(harmony);
            Console.WriteLine("PistolFixture passed");
        }


        private static void RunReadTests(PistolSettings settings)
        {
            var t = typeof(PistolDefinition);
            var r = typeof(DamageRange);
            PistolReadPatch.Install(new Harmony("underrailbalance.pistol.fixture"), M(t,"GetDamage"), M(t,"GetAp"),
                M(t,"GetSubtype"), M(r,"GetDamageType"), M(r,"GetMinimum"), M(r,"GetMaximum"),
                r.GetConstructor(new[] { typeof(DamageType), typeof(int), typeof(int) }), PistolSubtype.Pistol5,
                DamageType.Mechanical, settings,
                new PistolReadPatch.Site(M(typeof(PistolFixture),"Display"),1,0),
                new PistolReadPatch.Site(M(typeof(PistolFixture),"Attack"),0,1));
            var first = new PistolDefinition();
            Craft(first);
            first.Ranges.Add(new DamageRange(DamageType.Heat, 2, 4));
            var read = Display(first);
            Assert(read[0].Minimum == 15 && read[0].Maximum == 26 && read[1].Minimum == 2, "Q20 read");
            Assert(!ReferenceEquals(read, first.Ranges), "Modified range must be a copy");
            Assert(first.Ranges[0].Minimum == 10 && first.Ranges[0].Maximum == 17, "Stored definition changed");
            Assert(Display(first)[0].Maximum == 26, "Read compounded");
            Assert(Attack(first) == 12 && first.Ap == 16, "AP stored or wrong");
            var second = new PistolDefinition();
            second.Ranges.Add(new DamageRange(DamageType.Mechanical, 13, 21));
            Assert(Display(second)[0].Minimum == 20 && Display(second)[0].Maximum == 32, "Q60 read");
            first.Subtype = PistolSubtype.Other;
            Assert(ReferenceEquals(Display(first),first.Ranges) && Attack(first)==16, "Other category changed");
            first.Subtype = null;
            Assert(ReferenceEquals(Display(first),first.Ranges) && Attack(first)==16, "Null subtype changed");
            first.Subtype = PistolSubtype.Pistol5;
            first.Ranges.Add(new DamageRange(DamageType.Mechanical, 1, 2));
            Assert(ReferenceEquals(Display(first),first.Ranges), "Ambiguous range changed");
        }
    }
}
