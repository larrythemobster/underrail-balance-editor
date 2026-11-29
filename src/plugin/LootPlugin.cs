using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using BepInEx;
using BepInEx.NET.Common;

namespace UnderrailBalance.Plugin
{
    [BepInPlugin("underrailbalance.loot","Underrail Balance: Container Loot","0.1.0")]
    public sealed class LootPlugin : BasePlugin
    {
        private static LootSettings settings;
        private static MethodInfo native,technical,maxStack,rarity,clone;
        private static PropertyInfo item,mode,definition,stacks,lootable;
        private static FieldInfo quest;
        private static ConstructorInfo entry;
        private static Type characterType,containerType,alternateContainerType;
        public override void Load()
        {
            MethodInfo target=null;
            try
            {
                var path=Path.Combine(Paths.ConfigPath,"underrailbalance.loot.cfg");
                if(!File.Exists(path)) return;
                using(var stream=File.OpenRead(path)) settings=LootSettings.Read(stream);
                if(!settings.Enabled) return;
                var module=SteamBuild.Resolve(Paths.ExecutablePath).GetDamage.Module;
                target=Map(module,0x06006da3,"72065723413cca6f81207f8f6c899eb3ca6bb674f258c1d01bbc54398b5eecd3","ery","mx");
                native=Map(module,0x06002f52,"f93f8af6cf7702fa95f60bbfe9cda8dff73194c0559c448cf15dec8dd52a0592","c9y","c");
                technical=Map(module,0x060089e2,"fd07f583ce562732939acc7ca4bf71fde94f54d60d69ef0d5fa732243df7c8be","bk3","a5");
                maxStack=Map(module,0x060089e4,"6c245411d08806403512d61a6f1482c3244f226142cd3474a15cf91d5d60cdd7","bk3","be");
                rarity=Map(module,0x060089ea,"72fbee73d48a89591c418098c93fbe25181bb175b6fc68aa9ddfdc17f3eb33ff","bk3","bc");
                var a=module.Assembly;
                var record=a.GetType("bmd",true); var itemType=a.GetType("coh",true);
                characterType=a.GetType("amc",true); containerType=a.GetType("c7j",true); alternateContainerType=a.GetType("czz",true);
                item=record.GetProperty("Item"); mode=record.GetProperty("AutoEquipMode");
                definition=itemType.GetProperty("Definition"); stacks=itemType.GetProperty("Stacks"); lootable=itemType.GetProperty("Lootable");
                clone=itemType.GetMethod("fy",Type.EmptyTypes); quest=a.GetType("bk3",true).GetField("v");
                entry=record.GetConstructor(new[]{itemType,mode.PropertyType});
                var locals=target.GetMethodBody().LocalVariables;
                if(target.ReturnType!=typeof(void) || target.GetParameters().Length!=0 || native.GetParameters().Length!=0 ||
                   native.ReturnType!=typeof(List<>).MakeGenericType(record) || locals.Count<=10 ||
                   locals[8].LocalType!=characterType || locals[9].LocalType!=containerType || locals[10].LocalType!=alternateContainerType ||
                   technical.ReturnType!=typeof(string) || maxStack.ReturnType!=typeof(int) || !rarity.ReturnType.IsEnum ||
                   item.PropertyType!=itemType || !mode.PropertyType.IsEnum || stacks.PropertyType!=typeof(int) ||
                   lootable.PropertyType!=typeof(bool) || quest.FieldType!=typeof(bool) || clone.ReturnType!=itemType || entry==null)
                    throw new InvalidDataException("Unexpected loot mapping.");
                HarmonyInstance.Patch(target,transpiler:new HarmonyMethod(typeof(LootPlugin).GetMethod("Rewrite",BindingFlags.Static|BindingFlags.NonPublic)));
                Log.LogInfo("Container loot patch installed.");
            }
            catch(Exception error)
            {
                if(target!=null) HarmonyInstance.Unpatch(target,HarmonyPatchType.Transpiler,HarmonyInstance.Id);
                Log.LogError("Container loot patch not enabled: "+error);
            }
        }
        private static MethodInfo Map(Module module,int token,string hash,string type,string name)
        {
            var method=SteamBuild.Verify(module,token,hash) as MethodInfo;
            if(method==null || method.IsStatic || method.DeclaringType.FullName!=type || method.Name!=name)
                throw new InvalidDataException("Unexpected loot mapping.");
            return method;
        }
        private static IEnumerable<CodeInstruction> Rewrite(IEnumerable<CodeInstruction> instructions)
        {
            var result=new List<CodeInstruction>();
            int count=0;
            foreach(var instruction in instructions)
            {
                if(instruction.opcode==OpCodes.Callvirt && Equals(instruction.operand,native))
                {
                    count++;
                    var first=new CodeInstruction(OpCodes.Ldloc_S,(byte)8);
                    first.labels.AddRange(instruction.labels); first.blocks.AddRange(instruction.blocks);
                    instruction.labels.Clear(); instruction.blocks.Clear();
                    result.Add(first);
                    result.Add(new CodeInstruction(OpCodes.Ldloc_S,(byte)9));
                    result.Add(new CodeInstruction(OpCodes.Ldloc_S,(byte)10));
                    instruction.opcode=OpCodes.Call;
                    instruction.operand=typeof(LootPlugin).GetMethod("Generate",BindingFlags.Static|BindingFlags.NonPublic).MakeGenericMethod(native.ReturnType);
                }
                result.Add(instruction);
            }
            if(count!=1) throw new InvalidDataException("Unexpected loot call count: "+count);
            return result;
        }
        private static T Generate<T>(object pool,object character,object container,object alternate)
        {
            var generated=(T)native.Invoke(pool,null);
            if(character!=null || (!containerType.IsInstanceOfType(container) && !alternateContainerType.IsInstanceOfType(alternate))) return generated;
            var list=(IList)(object)generated;
            if(list==null) return generated;
            for(int i=0;i<list.Count;i++)
            {
                var row=list[i];
                if(row==null || Convert.ToInt32(mode.GetValue(row,null))!=0) continue;
                var value=item.GetValue(row,null);
                if(value==null || !(bool)lootable.GetValue(value,null)) continue;
                var def=definition.GetValue(value,null);
                if(def==null || (bool)quest.GetValue(def) || Convert.ToInt32(rarity.Invoke(def,null))!=1) continue;
                int percent=settings.Percent(def.GetType().FullName,(string)technical.Invoke(def,null));
                int cap=(int)maxStack.Invoke(def,null);
                int original=(int)stacks.GetValue(value,null);
                if(percent==100 || cap<=1 || original<=0 || original>cap) continue;
                int quantity=Math.Min(cap,MerchantStockPatch.ScaleQuantity(original,percent));
                if(quantity==original) continue;
                var copy=clone.Invoke(value,null);
                if(copy==null || ReferenceEquals(copy,value)) continue;
                stacks.SetValue(copy,quantity,null);
                list[i]=entry.Invoke(new[]{copy,mode.GetValue(row,null)});
            }
            return generated;
        }
    }
}
