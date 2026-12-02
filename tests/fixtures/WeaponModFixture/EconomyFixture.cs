using System;
using System.IO;
using System.Text;
using UnderrailBalance.Plugin;
namespace WeaponModFixture
{
    internal static class EconomyFixture
    {
        private static EconomySettings Parse(string s)=>EconomySettings.Read(new MemoryStream(Encoding.UTF8.GetBytes(s)));
        private static void Check(bool ok){if(!ok)throw new Exception("Economy assertion failed.");}
        internal static void Run()
        {
            const string header="schemaVersion=1\n";
            Check(Parse(header).BuyPercent==100 && Parse(header).SellPercent==100);
            var profile=Parse(header+"buyPricePercent=50\nsellPricePercent=150\n");
            Check(profile.BuyPercent==50 && profile.SellPercent==150 && profile.RestockPercent==100);
            Check(Parse(header+"restockIntervalPercent=50\n").RestockPercent==50);
            Check(EconomyPlugin.ScaleInterval(null,50)==null && EconomyPlugin.ScaleInterval(0,50)==0 && EconomyPlugin.ScaleInterval(91,50)==46 && EconomyPlugin.ScaleInterval(1,25)==1 && EconomyPlugin.ScaleInterval(int.MaxValue,300)==int.MaxValue);
            Check(EconomyPlugin.Scale(2.5f,50)==1.25f && EconomyPlugin.Scale(1f,150)==1.5f);
            foreach(var bad in new[]{"", "schemaVersion=2",header+"buyPricePercent=24",header+"sellPricePercent=301",header+"buyPricePercent=100\nbuyPricePercent=90",header+"unknown=100"})
            {
                bool failed=false;try{Parse(bad);}catch(InvalidDataException){failed=true;}Check(failed);
            }
            Check(Parse(header+"merchantCurrencyPercent=200\nmerchantDemandPercent=50\n").CurrencyPercent==200);
            Check(Parse(header+"merchantDemandPercent=50").DemandPercent==50);
            Check(MerchantStockPatch.ScaleQuantity(-1,200)==-1 && MerchantStockPatch.ScaleQuantity(0,200)==0 && MerchantStockPatch.ScaleQuantity(1,25)==1 && MerchantStockPatch.ScaleQuantity(3,150)==4 && MerchantStockPatch.ScaleQuantity(20,200)==40);
            Check(Parse(header+"merchantCurrencyPercent=1000\nmerchantDemandPercent=1000\n").CurrencyPercent==1000);
            Check(Parse(header+"merchantCurrencyPercent=500\nmerchantDemandPercent=1000\n").DemandPercent==1000);
            Check(Parse(header+"merchant.test.currency=1000\nmerchant.test.demand=500\n").Value("test","currency",100)==1000);
            Check(Parse(header+"merchant.test.demand=1000\n").Value("test","demand",100)==1000);
            foreach(var key in new[]{"merchantDemandPercent","merchant.test.demand"})
            {
                bool rejected=false;try{Parse(header+key+"=1001");}catch(InvalidDataException){rejected=true;}Check(rejected);
            }
            Check(MerchantStockPatch.ScaleQuantity(20,1000)==200&&MerchantStockPatch.ScaleQuantity(-1,1000)==-1&&MerchantStockPatch.ScaleQuantity(int.MaxValue,1000)==int.MaxValue);
            Check(Parse(header+"merchantCurrencyPercent=1000000").CurrencyPercent==1000000);
            Check(Parse(header+"merchant.test.currency=1000000").Value("test","currency",100)==1000000);
            Check(Parse(header+"merchantCurrencyPercent=2147483647").CurrencyPercent==int.MaxValue);
            Check(Parse(header+"merchant.test.currency=2147483647").Value("test","currency",100)==int.MaxValue);
            foreach(var key in new[]{"merchantCurrencyPercent","merchant.test.currency"})
            {
                bool rejected=false;try{Parse(header+key+"=2147483648");}catch(InvalidDataException){rejected=true;}Check(rejected);
            }
            Check(MerchantStockPatch.ScaleQuantity(37,1000000)==370000);
            Check(MerchantStockPatch.ScaleQuantity(int.MaxValue,int.MaxValue)==int.MaxValue);
            Console.WriteLine("EconomyFixture passed");
        }
    }
}
