using System;
using System.IO;
using System.Text;
using UnderrailBalance.Plugin;
namespace WeaponModFixture
{
    internal static class LootFixture
    {
        private static LootSettings Parse(string text)=>LootSettings.Read(new MemoryStream(Encoding.UTF8.GetBytes(text)));
        private static void Check(bool ok){if(!ok)throw new Exception("Loot assertion failed.");}
        internal static void Run()
        {
            const string h="schemaVersion=1\n";
            Check(!Parse(h).Enabled);
            var p=Parse(h+"currencyPercent=200\nammoPercent=150\nconsumablePercent=50\n");
            Check(p.Enabled && p.Quantity("a54","currency.sc",100,9999)==200 && p.Quantity("dgr","Ammo.Caliber_5_Std",100,9999)==150 && p.Quantity("dgn","med.healthHypo",100,9999)==50);
            Check(p.Quantity("dj3","currency.sc",100,9999)==100 && p.Quantity("dgr","Ammo.Caliber_5_W2C",100,9999)==100 && p.Quantity("dj3","plot.balorsEye",100,9999)==100);
            foreach(var bad in new[]{"", "schemaVersion=2",h+"currencyPercent=24",h+"ammoPercent=301",h+"ammoPercent=100\nammoPercent=90",h+"unknown=100"})
            {bool rejected=false;try{Parse(bad);}catch(InvalidDataException){rejected=true;}Check(rejected);}
            Console.WriteLine("LootFixture passed");
        }
    }
}
