using System;
using System.IO;
using System.Reflection;
using HarmonyLib;
using BepInEx;
using BepInEx.NET.Common;

namespace UnderrailBalance.Plugin
{
    [BepInPlugin("underrailbalance.economy","Underrail Balance: Merchant Economy","0.3.0")]
    public sealed class EconomyPlugin : BasePlugin
    {
        private static EconomySettings settings;
        public override void Load()
        {
            MethodInfo buy=null,sell=null,restock=null;
            try
            {
                var path=Path.Combine(Paths.ConfigPath,"underrailbalance.economy.cfg");
                if(!File.Exists(path)) return;
                using(var stream=File.OpenRead(path)) settings=EconomySettings.Read(stream);
                if(settings.BuyPercent==100 && settings.SellPercent==100 && settings.RestockPercent==100 && settings.CurrencyPercent==100 && settings.DemandPercent==100) return;
                var module=SteamBuild.Resolve(Paths.ExecutablePath).GetDamage.Module;
                buy=Map(module,0x06006d52,"71e13c36c1d22b521410df1cd63c7ec57013c48f7527e45d117db08574edbbc9","dvp","aqd");
                sell=Map(module,0x0600244c,"8b39774270577daac157957bae4080f0aed788dd3108926e5c0860df1f91dc91","b6o","d");
                if(buy.GetParameters().Length!=1 || buy.GetParameters()[0].ParameterType.FullName!="efk" || sell.GetParameters().Length!=0)
                    throw new InvalidDataException("Unexpected trade signatures.");
                if(settings.BuyPercent!=100)
                    HarmonyInstance.Patch(buy,postfix:new HarmonyMethod(typeof(EconomyPlugin).GetMethod("Buy",BindingFlags.Static|BindingFlags.NonPublic)));
                if(settings.SellPercent!=100)
                    HarmonyInstance.Patch(sell,postfix:new HarmonyMethod(typeof(EconomyPlugin).GetMethod("Sell",BindingFlags.Static|BindingFlags.NonPublic)));
                if(settings.RestockPercent!=100)
                {
                    restock=SteamBuild.Verify(module,0x060029ca,"64401ea56b49b4e354c5d758c19bf39115d0049ac2e8de86442f67539b621c55") as MethodInfo;
                    SteamBuild.Verify(module,0x06006d50,"c7f92d49c7f11aaa01695b3347a050eadb6b4581c59241158746e8a328711939");
                    if(restock==null || restock.IsStatic || restock.DeclaringType.FullName!="p9" || restock.Name!="c" ||
                       restock.ReturnType!=typeof(int?) || restock.GetParameters().Length!=0) throw new InvalidDataException("Unexpected restock mapping.");
                    HarmonyInstance.Patch(restock,postfix:new HarmonyMethod(typeof(EconomyPlugin).GetMethod("Restock",BindingFlags.Static|BindingFlags.NonPublic)));
                }
                MerchantStockPatch.Install(HarmonyInstance,module,settings);
                Log.LogInfo("Merchant economy patch installed. Buy "+settings.BuyPercent+"%; sell "+settings.SellPercent+"%; restock "+settings.RestockPercent+"%; currency "+settings.CurrencyPercent+"%; demand "+settings.DemandPercent+"%.");
            }
            catch(Exception error)
            {
                MerchantStockPatch.Uninstall(HarmonyInstance);
                if(buy!=null) HarmonyInstance.Unpatch(buy,HarmonyPatchType.Postfix,HarmonyInstance.Id);
                if(sell!=null) HarmonyInstance.Unpatch(sell,HarmonyPatchType.Postfix,HarmonyInstance.Id);
                if(restock!=null) HarmonyInstance.Unpatch(restock,HarmonyPatchType.Postfix,HarmonyInstance.Id);
                Log.LogError("Merchant economy patch not enabled: "+error);
            }
        }
        private static MethodInfo Map(Module module,int token,string hash,string type,string name)
        {
            var m=SteamBuild.Verify(module,token,hash) as MethodInfo;
            if(m==null || m.IsStatic || m.ReturnType!=typeof(float) || m.DeclaringType.FullName!=type || m.Name!=name)
                throw new InvalidDataException("Unexpected economy mapping.");
            return m;
        }
        private static void Buy(ref float __result) { __result=Scale(__result,settings.BuyPercent); }
        private static void Sell(ref float __result) { __result=Scale(__result,settings.SellPercent); }
        private static void Restock(ref int? __result) { __result=ScaleInterval(__result,settings.RestockPercent); }
        internal static int? ScaleInterval(int? minutes,int percent)
        {
            if(!minutes.HasValue || minutes.Value<=0 || percent==100) return minutes;
            return (int)Math.Min(int.MaxValue,Math.Ceiling(minutes.Value*(double)percent/100.0));
        }
        internal static float Scale(float value,int percent) => value*(percent/100f);
    }
}
