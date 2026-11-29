using System;
using System.IO;
using System.Text;
using UnderrailBalance.Plugin;
namespace WeaponModFixture
{
    internal static class FeatFixture
    {
        private static FeatSettings Parse(string text)=>FeatSettings.Read(new MemoryStream(Encoding.UTF8.GetBytes(text)));
        private static void Check(bool ok){if(!ok)throw new Exception("Feat assertion failed.");}
        internal static void Run()
        {
            const string h="schemaVersion=1\n";
            Check(Parse(h).Values.Count==0);
            var p=Parse(h+"ripperDexterity=7\nripperWill=4\nripperSkill=30\nshieldArmStrength=6\nexpertiseDamageCap=8");
            Check(p.Get("ripperDexterity",10)==7 && p.Get("expertiseDamageCap",20)==8 && p.Values.Count==5);
            Check(Parse(h).Get("expertiseDamageCap",20)==20);
            foreach(var bad in new[]{"","schemaVersion=2",h+"ripperDexterity=2",h+"ripperWill=19",h+"ripperSkill=161",h+"expertiseDamageCap=41",h+"expertiseDamageCap=0\nexpertiseDamageCap=8",h+"unknown=1"})
            {bool rejected=false;try{Parse(bad);}catch(InvalidDataException){rejected=true;}Check(rejected);}
            Console.WriteLine("FeatFixture passed");
        }
    }
}
