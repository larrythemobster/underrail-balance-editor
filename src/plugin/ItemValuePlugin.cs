using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx;
using BepInEx.NET.Common;
using HarmonyLib;

namespace UnderrailBalance.Plugin
{
    [BepInPlugin("underrailbalance.itemvalue","Underrail Balance: Item Trade Value","0.1.0")]
    public sealed class ItemValuePlugin : BasePlugin
    {
        private static Dictionary<string,double> rules;
        private static MethodInfo nativeStack,nativeSingle,tooltip,basket,condition,definition,provider,stacks,baseValue,noCondition,valueProvider,componentBase,componentValue;
        private static ItemTradeEligibility eligibility;
        private static Type componentInstance;
        private static readonly ConcurrentDictionary<Type,FieldInfo> paths=new ConcurrentDictionary<Type,FieldInfo>();
        private static readonly string Library="TimelapseVertigo.Rules.Items.LibraryItemDefinitionProvider`1";
        public override void Load()
        {
            var installed=new List<MethodInfo>();
            try
            {
                var profile=Path.Combine(Paths.ConfigPath,ItemSettings.FileName);
                if(!File.Exists(profile))return;
                using(var stream=File.OpenRead(profile))rules=ItemSettings.ReadPrices(stream);
                if(rules.Count==0)return;
                var module=SteamBuild.Resolve(Paths.ExecutablePath).GetDamage.Module;
                nativeStack=Map(module,0x060000C7,"46d2d86d6460afc473dfffd732e00d7424a6ffab8c63b1c50bf9fa2756afc788","coh","o",typeof(int));
                nativeSingle=Map(module,0x060000C8,"c28dbf7eaca97da76a5df3138048b6feb07d0ff83a77fece653f409868e2279e","coh","k",typeof(int));
                condition=Map(module,0x060000E4,"8e12ec0bc538c0761f9475afb3c39c8218b01ee1063ab6444df09a82bcd5d81a","coh","afc",typeof(double));
                definition=Map(module,0x060000C1,"dd3ababdf74ace049b9e2b06bd132d02565c26cc9f4e54d36b6fac7d818b048a","coh","agj",module.Assembly.GetType("bk3",true));
                provider=Map(module,0x060000C2,"1b921c0466887e4d1e3e6262b5996f7a950ffd95a276e8b76ff4d75ba60ccc10","coh","i",module.Assembly.GetType("bit",true));
                stacks=Map(module,0x060000BD,"8454a5567f378fefcb0f0f34396748fc2a28302619cd8a65b2e8d67f61f258ea","coh","agg",typeof(int));
                baseValue=Map(module,0x060089EE,"8e6fec61a22fee33010798836ba88128e30768dda9be70e13f02716f542a03a5","bk3","bf",typeof(double?));
                noCondition=Map(module,0x060089F5,"f073a0617b639a64c27563675ee5ad48fa0c6a2277d0ddf5242c527a00c8749f","bk3","a9",typeof(bool));
                valueProvider=Map(module,0x060089F0,"a6a3d33598cd44261da8149872f0bd406f37878e8d099c1d7b9ed36264b96b11","bk3","a6",module.Assembly.GetType("d76",true));
                componentBase=Map(module,0x06008AC5,"49083b1f25d652eea46a0d8ccc00967404e35fd22021439bb769400acb53f771","a1k","k",typeof(int));
                componentValue=Map(module,0x06008ACB,"4eec0e89b6f3a57b2a53f1ed9e1790da2a4d1facd0d59ec3c710477bea83a041","a1k","tj",typeof(int));
                componentInstance=module.Assembly.GetType("fv",true);
                if(valueProvider.IsStatic||valueProvider.GetParameters().Length!=0||componentBase.IsStatic||componentBase.GetParameters().Length!=0||
                    componentValue.IsStatic||componentValue.GetParameters().Length!=1||componentValue.GetParameters()[0].ParameterType!=nativeSingle.DeclaringType)
                    throw new InvalidDataException("Unexpected calculated component value mapping.");
                eligibility=new ItemTradeEligibility(module);
                tooltip=Map(module,0x0600BEF9,"d12d14d47ebe8851499aace406bcb4dc8f94d8e723e884ce3ec81924e704e61a","cq4","a",typeof(void));
                basket=Map(module,0x06008890,"1bafd1b1ee20eb0558821346fc6a22c1bd0c00fed9019e77eb5a719bea148d57","e7a","a",typeof(int));
                if(!tooltip.IsStatic||tooltip.GetParameters().Length!=5||!basket.IsStatic||basket.GetParameters().Length!=3)throw new InvalidDataException("Unexpected trade call signature.");
                foreach(var target in new[]{tooltip,basket})
                {
                    installed.Add(target);
                    HarmonyInstance.Patch(target,transpiler:new HarmonyMethod(typeof(ItemValuePlugin).GetMethod("Rewrite",BindingFlags.Static|BindingFlags.NonPublic)));
                }
                Log.LogInfo("Item trade value settings loaded for "+rules.Count+" item(s).");
            }
            catch(Exception error)
            {
                foreach(var target in installed)HarmonyInstance.Unpatch(target,HarmonyPatchType.All,HarmonyInstance.Id);
                Log.LogError("Item trade value settings not applied: "+error);
            }
        }
        private static MethodInfo Map(Module module,int token,string hash,string type,string name,Type result)
        {
            var method=SteamBuild.Verify(module,token,hash) as MethodInfo;
            if(method==null||method.DeclaringType.FullName!=type||method.Name!=name||method.ReturnType!=result)
                throw new InvalidDataException("Unexpected item value method.");
            return method;
        }
        private static IEnumerable<CodeInstruction> Rewrite(IEnumerable<CodeInstruction> instructions,MethodBase __originalMethod)
        {
            var result=instructions.ToList();int total=0,single=0;
            var stackHook=typeof(ItemValuePlugin).GetMethod("StackValue",BindingFlags.Static|BindingFlags.NonPublic);
            var singleHook=typeof(ItemValuePlugin).GetMethod("SingleValue",BindingFlags.Static|BindingFlags.NonPublic);
            foreach(var i in result)
            {
                if(i.opcode!=OpCodes.Callvirt)continue;
                if(Equals(i.operand,nativeStack))
                {
                    total++;
                    // All tooltip reads, but only the ordinary-price branch of the basket.
                    if(__originalMethod==tooltip||total==3){i.opcode=OpCodes.Call;i.operand=stackHook;}
                }
                else if(Equals(i.operand,nativeSingle)){single++;i.opcode=OpCodes.Call;i.operand=singleHook;}
            }
            if(total!=(__originalMethod==tooltip?5:3)||single!=(__originalMethod==tooltip?2:0))
                throw new InvalidDataException("Unexpected number of native trade value reads: "+total+"/"+single);
            return result;
        }
        private static bool TryValue(object item,out int value)
        {
            value=0;
            var source=provider.Invoke(item,null);
            if(source==null)return false;
            var type=source.GetType();
            if(!type.IsGenericType||type.GetGenericTypeDefinition().FullName!=Library)return false;
            var field=paths.GetOrAdd(type,t=>t.GetField("a",BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.DeclaredOnly));
            var key=(string)field.GetValue(source);
            if(key==null||!rules.TryGetValue(key,out double price))return false;
            var def=definition.Invoke(item,null);
            if(!eligibility.Editable(def))return false;
            // Components with native computed prices have a zero-quality base
            // plus a quality-dependent contribution. Replace only that base.
            if(baseValue.Invoke(def,null)==null&&componentInstance.IsInstanceOfType(item)&&
                componentBase.DeclaringType.IsInstanceOfType(def)&&valueProvider.Invoke(def,null)==null)
            {
                double native=(int)componentValue.Invoke(def,new[]{item});
                price+=native-(int)componentBase.Invoke(def,null);
            }
            // Other calculated values use the configured absolute trade base.
            price=Math.Max(0,price);
            if(!(bool)noCondition.Invoke(def,null))price=Math.Max(1,price*(double)condition.Invoke(item,null));
            value=(int)Math.Min(int.MaxValue,price);
            return true;
        }
        private static int SingleValue(object item)=>TryValue(item,out int value)?value:(int)nativeSingle.Invoke(item,null);
        private static int StackValue(object item)
        {
            if(!TryValue(item,out int value))return (int)nativeStack.Invoke(item,null);
            // Avoid overflowing the native signed integer on unusually large stacks.
            return (int)Math.Min(100000000L,(long)value*(int)stacks.Invoke(item,null));
        }
    }
}
