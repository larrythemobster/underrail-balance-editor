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
            var knives=Parse(h+"[category:knife]\ndamagePercent=125\n[crafted:Knife@knife.1.1]\nbaseAttackAp=7");
            var baseRule=knives.Bind(typeof(MeleeSubtype))[MeleeSubtype.Knife];
            Check(knives.ResolveNamed(MeleeSubtype.Knife,null,"knife.1.1",baseRule).BaseAttackAp==7);
            Check(knives.ResolveNamed(MeleeSubtype.Knife,null,"knife.2.1",baseRule).BaseAttackAp==null);
            Check(knives.ResolveNamed(MeleeSubtype.Knife,null,"knife.1.1.m0",baseRule).BaseAttackAp==null); Check(MeleeRules.IsCrafted("crafted:Knife@knife.1.1.m0")); Check(MeleeRules.IsCrafted("crafted:Knife@knife.1.1.m1")); Check(!MeleeRules.IsCrafted("crafted:Knife@knife.1.1.m2"));
            Check(knives.ResolveNamed(MeleeSubtype.Knife,"named","knife.1.1",baseRule).BaseAttackAp==null);
            Check(knives.ResolveNamed(MeleeSubtype.Knife,null,"knife.1.1",baseRule).DamagePercent==125);
            foreach(var type in new[]{"Knife","Dagger","SerratedKnife"})
                for(int metal=1;metal<=4;metal++){
                    int shape=type=="Knife"?1:type=="Dagger"?2:3;
                    string key="crafted:"+type+"@knife."+metal+"."+shape;
                    Check(MeleeRules.IsCrafted(key));
                    Check(Parse(h+"["+key+"]\ndamagePercent=140").HasNamed);
                    bool refused=false;try{FirearmRules.Read(new MemoryStream(Encoding.UTF8.GetBytes(h+"["+key+"]\ndamagePercent=140")));}catch(InvalidDataException){refused=true;}Check(refused);
                }
            Check(!MeleeRules.IsCrafted("crafted:Knife@knife.1.2"));
            Console.WriteLine("MeleeFixture passed");
        }
    }
}
