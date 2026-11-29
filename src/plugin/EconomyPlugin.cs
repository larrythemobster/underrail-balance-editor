using System;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using BepInEx;
using BepInEx.NET.Common;

namespace UnderrailBalance.Plugin
{
    [BepInPlugin("underrailbalance.economy","Underrail Balance: Merchant Economy","0.4.0")]
    public sealed class EconomyPlugin : BasePlugin
    {
        private static EconomySettings settings;
        private static MethodInfo storeId,loadStore;
        private static FieldInfo windowMerchant;
        private static readonly ConditionalWeakTable<object,string> Stores=new ConditionalWeakTable<object,string>();
        public override void Load()
        {
            MethodInfo buy=null,sell=null,restock=null;
            try
            {
                var path=Path.Combine(Paths.ConfigPath,"underrailbalance.economy.cfg");
                using(var stream=File.Exists(path)?(Stream)File.OpenRead(path):new MemoryStream(System.Text.Encoding.ASCII.GetBytes("schemaVersion=1"))) settings=EconomySettings.Read(stream);
                if(settings.Individual.Count==0 && settings.BuyPercent==100 && settings.SellPercent==100 && settings.RestockPercent==100 && settings.CurrencyPercent==100 && settings.DemandPercent==100) return;
                var module=SteamBuild.Resolve(Paths.ExecutablePath).GetDamage.Module;
                storeId=SteamBuild.Verify(module,0x06006D48,"ee110f0716b94809a4e9500cfe0a53bc2bbcd275b5c2dad4a3b01719ab146d80") as MethodInfo;
                if(storeId==null||storeId.DeclaringType.FullName!="dvp"||storeId.Name!="g"||storeId.ReturnType!=typeof(string)||storeId.GetParameters().Length!=0)throw new InvalidDataException("Unexpected merchant identity.");
                windowMerchant=module.Assembly.GetType("b6o",true).GetFields(BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.DeclaredOnly).Single(f=>f.FieldType.FullName=="eg");
                if(windowMerchant==null||windowMerchant.FieldType.FullName!="eg")throw new InvalidDataException("Unexpected merchant window identity.");
                if(settings.HasField("restock"))
                {
                    loadStore=SteamBuild.Verify(module,0x060029DC,"8ae6cee5278f8b43fa731f3d4fba9c913781cce02249b1a8061f71805b6b0b28") as MethodInfo;
                    if(loadStore==null||loadStore.DeclaringType.FullName!="c8j"||loadStore.Name!="a"||!loadStore.IsStatic||loadStore.ReturnType.FullName!="p9"||loadStore.GetParameters().Length!=1||loadStore.GetParameters()[0].ParameterType!=typeof(string))throw new InvalidDataException("Unexpected native store load.");
                    HarmonyInstance.Patch(loadStore,postfix:new HarmonyMethod(typeof(EconomyPlugin).GetMethod("RememberStore",BindingFlags.Static|BindingFlags.NonPublic)));
                }
                buy=Map(module,0x06006d52,"71e13c36c1d22b521410df1cd63c7ec57013c48f7527e45d117db08574edbbc9","dvp","aqd");
                sell=Map(module,0x0600244c,"8b39774270577daac157957bae4080f0aed788dd3108926e5c0860df1f91dc91","b6o","d");
                if(buy.GetParameters().Length!=1 || buy.GetParameters()[0].ParameterType.FullName!="efk" || sell.GetParameters().Length!=0)
                    throw new InvalidDataException("Unexpected trade signatures.");
                if(settings.BuyPercent!=100||settings.HasField("buy"))
                    HarmonyInstance.Patch(buy,postfix:new HarmonyMethod(typeof(EconomyPlugin).GetMethod("Buy",BindingFlags.Static|BindingFlags.NonPublic)));
                if(settings.SellPercent!=100||settings.HasField("sell"))
                    HarmonyInstance.Patch(sell,postfix:new HarmonyMethod(typeof(EconomyPlugin).GetMethod("Sell",BindingFlags.Static|BindingFlags.NonPublic)));
                if(settings.RestockPercent!=100||settings.HasField("restock"))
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
                if(loadStore!=null)HarmonyInstance.Unpatch(loadStore,HarmonyPatchType.Postfix,HarmonyInstance.Id);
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
        internal static string Identity(object merchant)
        {
            if(merchant==null||storeId==null||!storeId.DeclaringType.IsInstanceOfType(merchant))return null;
            return ((string)storeId.Invoke(merchant,null))?.Replace('\\','/').ToLowerInvariant();
        }
        private static void RememberStore(string __0,object __result)
        {
            if(__result!=null&&!string.IsNullOrEmpty(__0)){Stores.Remove(__result);Stores.Add(__result,__0.Replace('\\','/').ToLowerInvariant());}
        }
        private static void Buy(object __instance,ref float __result) { __result=Scale(__result,settings.Value(Identity(__instance),"buy",settings.BuyPercent)); }
        private static void Sell(object __instance,ref float __result) { __result=Scale(__result,settings.Value(Identity(windowMerchant.GetValue(__instance)),"sell",settings.SellPercent)); }
        private static void Restock(object __instance,ref int? __result)
        {
            if(!__result.HasValue||__result.Value<=0)return;
            if(__result.Value<=1440&&Stores.TryGetValue(__instance,out string id)&&settings.Value(id,"restock",0)>0)__result=settings.Value(id,"restock",0);
            else __result=ScaleInterval(__result,settings.RestockPercent);
        }
        internal static int? ScaleInterval(int? minutes,int percent)
        {
            if(!minutes.HasValue || minutes.Value<=0 || percent==100) return minutes;
            return (int)Math.Min(int.MaxValue,Math.Ceiling(minutes.Value*(double)percent/100.0));
        }
        internal static float Scale(float value,int percent) => value*(percent/100f);
    }
}
