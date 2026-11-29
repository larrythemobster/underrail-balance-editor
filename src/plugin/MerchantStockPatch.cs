using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using HarmonyLib;

namespace UnderrailBalance.Plugin
{
    // Scale generated shipments and freshly rebuilt demand, never the live inventory on read.
    internal static class MerchantStockPatch
    {
        private static MethodInfo shipment, demand, accepted, demandTable, technical, clone;
        private static PropertyInfo definition, stacks;
        private static FieldInfo items;
        private static Type currencyType;
        private static EconomySettings settings;

        internal static void Install(Harmony harmony,Module module,EconomySettings profile)
        {
            settings=profile;
            if(profile.CurrencyPercent!=100||profile.HasField("currency"))
            {
                shipment=Map(module,0x060029da,"db8aaa0ef366460223a9bb54c9917601f27bdccce90765d26a70f17e177d8e25","p9","a");
                SteamBuild.Verify(module,0x06006d50,"c7f92d49c7f11aaa01695b3347a050eadb6b4581c59241158746e8a328711939");
                accepted=Map(module,0x06006d4d,"04c2048921566f36bf91dc81aeb7de7ffddbf1ae54487cf6bba8448f4873184d","dvp","aqa");
                technical=Map(module,0x060089e2,"fd07f583ce562732939acc7ca4bf71fde94f54d60d69ef0d5fa732243df7c8be","bk3","a5");
                var itemType=module.Assembly.GetType("coh",true);
                currencyType=module.Assembly.GetType("a54",true);
                definition=itemType.GetProperty("Definition");
                stacks=itemType.GetProperty("Stacks");
                clone=itemType.GetMethod("fy",Type.EmptyTypes);
                items=module.Assembly.GetType("iv",true).GetField("c");
                if(shipment.ReturnType!=items.DeclaringType || shipment.GetParameters().Length!=1 ||
                    shipment.GetParameters()[0].ParameterType.FullName!="eg" ||
                    !typeof(IList).IsAssignableFrom(items.FieldType) || stacks.PropertyType!=typeof(int) ||
                    clone.ReturnType!=itemType || accepted.ReturnType!=typeof(List<string>))
                    throw new InvalidDataException("Unexpected shipment mapping.");
                harmony.Patch(shipment,postfix:new HarmonyMethod(typeof(MerchantStockPatch).GetMethod("Shipment",BindingFlags.Static|BindingFlags.NonPublic)));
            }
            if(profile.DemandPercent!=100||profile.HasField("demand"))
            {
                demand=Map(module,0x06006d57,"b3f6634771aea998e2ebde6cd89049dd80d7eaab884b15865116d27ce4052ac3","dvp","b");
                demandTable=Map(module,0x06006d4e,"0618e57bdfa756e0a7d69bbea6051f328e9fe17039c862cdd692785ef4cf082d","dvp","aqb");
                if(demand.ReturnType!=typeof(void) || demand.GetParameters().Length!=1 ||
                    demand.GetParameters()[0].ParameterType.FullName!="p9" || !typeof(IDictionary).IsAssignableFrom(demandTable.ReturnType))
                    throw new InvalidDataException("Unexpected demand mapping.");
                harmony.Patch(demand,postfix:new HarmonyMethod(typeof(MerchantStockPatch).GetMethod("Demand",BindingFlags.Static|BindingFlags.NonPublic)));
            }
        }
        internal static void Uninstall(Harmony harmony)
        {
            if(shipment!=null) harmony.Unpatch(shipment,HarmonyPatchType.Postfix,harmony.Id);
            if(demand!=null) harmony.Unpatch(demand,HarmonyPatchType.Postfix,harmony.Id);
            shipment=demand=null;
        }
        private static MethodInfo Map(Module module,int token,string hash,string type,string name)
        {
            var method=SteamBuild.Verify(module,token,hash) as MethodInfo;
            if(method==null || method.IsStatic || method.DeclaringType.FullName!=type || method.Name!=name)
                throw new InvalidDataException("Unexpected stock mapping.");
            return method;
        }
        private static void Shipment(object __0,object __result)
        {
            if(__result==null || __0==null || !accepted.DeclaringType.IsInstanceOfType(__0)) return;
            var ids=(List<string>)accepted.Invoke(__0,null);
            if(ids==null || ids.Count==0) return;
            var stock=(IList)items.GetValue(__result);
            if(stock==null) return;
            for(int i=0;i<stock.Count;i++)
            {
                var item=stock[i];
                if(item==null) continue;
                var def=definition.GetValue(item,null);
                if(!currencyType.IsInstanceOfType(def) || !ids.Contains((string)technical.Invoke(def,null))) continue;
                int original=(int)stacks.GetValue(item,null);
                int scaled=ScaleQuantity(original,settings.Value(EconomyPlugin.Identity(__0),"currency",settings.CurrencyPercent));
                if(scaled==original) continue;
                // Native shipments may contain references to static templates; clone before scaling.
                var copy=clone.Invoke(item,null);
                if(copy==null || ReferenceEquals(copy,item)) continue;
                stacks.SetValue(copy,scaled,null);
                stock[i]=copy;
            }
        }
        private static void Demand(object __instance)
        {
            var table=(IDictionary)demandTable.Invoke(__instance,null);
            if(table==null) return;
            var keys=new List<object>();
            foreach(var key in table.Keys) keys.Add(key);
            foreach(var key in keys) table[key]=ScaleQuantity((int)table[key],settings.Value(EconomyPlugin.Identity(__instance),"demand",settings.DemandPercent));
        }
        internal static int ScaleQuantity(int quantity,int percent)
        {
            if(quantity<=0 || percent==100) return quantity;
            return (int)Math.Max(1,Math.Min(int.MaxValue,Math.Round(quantity*(double)percent/100.0)));
        }
    }
}
