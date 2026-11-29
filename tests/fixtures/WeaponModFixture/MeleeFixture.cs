using System;
using System.IO;
using System.Text;
using UnderrailBalance.Plugin;
namespace WeaponModFixture
{
    internal enum MeleeSubtype {Knife,Dagger,SerratedKnife,Crowbar,Sledgehammer,Glove_Leather,Glove_Metal,Glove_Boxing,Spear,Sword,Machete_Straight,Machete_Curved,Unarmed,Pistol_5}
    internal static class MeleeFixture
    {
        private static MeleeRules Parse(string text)=>MeleeRules.Read(new MemoryStream(Encoding.UTF8.GetBytes(text)));
        private static void Check(bool ok){if(!ok)throw new Exception("Melee assertion failed.");}
        internal static void Run()
        {
            const string h="schemaVersion=1\n";
            Check(Parse(h).Bind(typeof(MeleeSubtype)).Count==0);
            var p=Parse(h+"[category:knife]\ndamagePercent=150\nbaseAttackAp=9\n[subtype:Dagger]\ndamagePercent=100\n[category:blunt]\nbaseAttackAp=20").Bind(typeof(MeleeSubtype));
            Check(p.Count==5 && p[MeleeSubtype.Dagger].DamagePercent==100 && p[MeleeSubtype.Dagger].BaseAttackAp==9);
            Check(p[MeleeSubtype.Knife].DamagePercent==150 && !p[MeleeSubtype.Crowbar].DamagePercent.HasValue);
            foreach(var bad in new[]{"","schemaVersion=2",h+"[subtype:Unarmed]\ndamagePercent=100",h+"[category:knife]\ndamagePercent=301",h+"[category:knife]\ncriticalChance=50",h+"[category:knife]",h+"[category:knife]\nbaseAttackAp=9\nbaseAttackAp=8"})
            {bool rejected=false;try{Parse(bad);}catch(InvalidDataException){rejected=true;}Check(rejected);}
            Console.WriteLine("MeleeFixture passed");
        }
    }
}
