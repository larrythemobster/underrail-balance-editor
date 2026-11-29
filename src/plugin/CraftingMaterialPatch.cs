using System;
using System.IO;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace UnderrailBalance.Plugin
{
    internal static class CraftingMaterialPatch
    {
        private static MethodInfo consumption,slotFactory,stackSetter,stackGetter;
        private static readonly List<MethodInfo> SolePatches=new List<MethodInfo>();
        private static PropertyInfo category;
        private static FieldInfo count,actor,blueprint,nonConsumed;
        private static int percent; private static Dictionary<string,int> direct; private static PropertyInfo slots;
        private static readonly MethodInfo clone=typeof(object).GetMethod("MemberwiseClone",BindingFlags.Instance|BindingFlags.NonPublic);
        internal static void Install(Harmony harmony,Module module,int value,Dictionary<string,int> rules)
        {
            percent=value;direct=rules;
            if(percent==100&&!direct.Keys.Any(k=>k.Contains(".ingredient.")||k.Contains(".output.")))return;
            consumption=SteamBuild.Verify(module,0x060097e0,"89a2db4183c189863c975248896cfe88044d81e9f1a1e30bcef8c01ed53a030d") as MethodInfo;
            slotFactory=SteamBuild.Verify(module,0x0600c465,"1f3ccc0100e578aae4414ae2fcf651ab80145c9d2862d1a023ac12c19be7407d") as MethodInfo;
            SteamBuild.Verify(module,0x0600c461,"a8a3b125e119867d2bd291cadb5c9d759aad9cc693adc16b2e90d149035b9a63");
            var assembly=module.Assembly;
            var slot=assembly.GetType("cgo",true);
            var recipe=assembly.GetType("cwp",true);
            var flags=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.DeclaredOnly;
            category=recipe.GetProperty("Category");slots=recipe.GetProperty("Slots");
            count=slot.GetField("d");nonConsumed=slot.GetField("f");stackSetter=assembly.GetType("coh",true).GetProperty("Stacks").GetSetMethod();stackGetter=assembly.GetType("coh",true).GetProperty("Stacks").GetGetMethod();
            actor=slotFactory.DeclaringType.GetFields(flags).Single(f=>f.FieldType.FullName=="efk");
            blueprint=slotFactory.DeclaringType.GetFields(flags).Single(f=>f.FieldType==recipe);
            var args=consumption.GetParameters();
            if(consumption.DeclaringType!=recipe || consumption.Name!="a" || consumption.IsStatic || args.Length!=5 ||
                args[0].ParameterType.FullName!="efk" || slotFactory.DeclaringType.FullName!="ahu" ||
                slotFactory.Name!="a" || slotFactory.ReturnType.FullName!="emy" ||
                slotFactory.GetParameters().Length!=2 || slotFactory.GetParameters()[1].ParameterType!=slot ||
                category==null || !category.PropertyType.IsEnum || count.FieldType!=typeof(int) ||
                actor.FieldType.FullName!="efk" || blueprint.FieldType!=recipe)
                throw new InvalidDataException("Unexpected material mapping.");
            var rewrite=typeof(CraftingMaterialPatch).GetMethod("Rewrite",BindingFlags.Static|BindingFlags.NonPublic);
            var ui=typeof(CraftingMaterialPatch).GetMethod("UiSlot",BindingFlags.Static|BindingFlags.NonPublic).MakeGenericMethod(slot);
            harmony.Patch(consumption,transpiler:new HarmonyMethod(rewrite));
            harmony.Patch(slotFactory,prefix:new HarmonyMethod(ui));
            if(direct.ContainsKey("recipe.d46.ingredient.soles"))InstallSole(harmony,module,0x06009A89,"8981d8f1109f73b1831891a38ee3e391db41c792cc184a6b704d037363b43dff","d46");
            if(direct.ContainsKey("recipe.aw7.ingredient.soles"))InstallSole(harmony,module,0x06009B2A,"a59f57efbfa7031c66e0638667089cdf799577ca97959bcbf94b14c04a179f0a","aw7");
        }
        internal static void Uninstall(Harmony harmony)
        {
            if(consumption!=null)harmony.Unpatch(consumption,HarmonyPatchType.All,harmony.Id);
            if(slotFactory!=null)harmony.Unpatch(slotFactory,HarmonyPatchType.All,harmony.Id);
            foreach(var method in SolePatches)harmony.Unpatch(method,HarmonyPatchType.All,harmony.Id);SolePatches.Clear();
            consumption=slotFactory=null;
        }
        private static void InstallSole(Harmony harmony,Module module,int token,string hash,string type)
        {
            var method=SteamBuild.Verify(module,token,hash) as MethodInfo;
            if(method==null||method.DeclaringType.FullName!=type||method.Name!="by"||method.GetParameters().Length!=3)throw new InvalidDataException("Unexpected sole recipe mapping.");
            SolePatches.Add(method);
            harmony.Patch(method,transpiler:new HarmonyMethod(typeof(CraftingMaterialPatch).GetMethod("RewriteSole",BindingFlags.Static|BindingFlags.NonPublic)));
        }
        private static int SoleCount(object recipe,object character)
        {
            if(character==null)return 2;
            return direct.TryGetValue("recipe."+recipe.GetType().Name+".ingredient.soles",out var exact)?Math.Min(2,exact):2;
        }
        private static IEnumerable<CodeInstruction> RewriteSole(IEnumerable<CodeInstruction> instructions)
        {
            var input=instructions.ToList();var output=new List<CodeInstruction>();int seen=0;
            for(int i=0;i<input.Count;i++)
            {
                var instruction=input[i];
                if(i>0 && input[i-1].opcode==OpCodes.Callvirt && Equals(input[i-1].operand,stackGetter)&&instruction.opcode==OpCodes.Ldc_I4_2)
                {
                    seen++;var first=new CodeInstruction(OpCodes.Ldarg_0);
                    first.labels.AddRange(instruction.labels);first.blocks.AddRange(instruction.blocks);
                    output.Add(first);output.Add(new CodeInstruction(OpCodes.Ldarg_1));
                    output.Add(new CodeInstruction(OpCodes.Call,typeof(CraftingMaterialPatch).GetMethod("SoleCount",BindingFlags.Static|BindingFlags.NonPublic)));
                }
                else output.Add(instruction);
            }
            if(seen!=1)throw new InvalidDataException("Unexpected sole count check.");
            return output;
        }
        private static bool Scope(object recipe,object character)
        {
            if(recipe==null || character==null)return false;
            var name=category.GetValue(recipe,null).ToString();
            return name=="Ammo" || name=="Medicine" || name=="Grenades" || name=="Traps";
        }
        private static int MaterialCount(object slot,object recipe,object character)
        {
            int raw=(int)count.GetValue(slot);
            if(recipe==null||character==null)return raw;
            bool consumable=Scope(recipe,character);string type=recipe.GetType().Name;
            foreach(DictionaryEntry entry in (IDictionary)slots.GetValue(recipe,null))
                if(ReferenceEquals(entry.Value,slot)&&direct.TryGetValue("recipe."+type+".ingredient."+entry.Key,out var exact))
                {
                    if(consumable)return exact;
                    if(raw>1&&!(bool)nonConsumed.GetValue(slot)&&DirectRules.EquipmentCost(type,(string)entry.Key))return Math.Min(raw,exact);
                }
            if(!consumable)return raw;
            var name=category.GetValue(recipe,null).ToString();
            return name=="Ammo"||name=="Medicine"?CraftingSettings.ScaleMaterial(raw,percent):raw;
        }
        private static int OutputCount(int raw,int batches,object recipe,object character,IList outputs)
        {
            if(!Scope(recipe,character)||outputs==null||outputs.Count!=1||raw<=0||batches<=0)return raw;
            return direct.TryGetValue("recipe."+recipe.GetType().Name+".output.quantity",out var exact)?checked(batches*exact):raw;
        }
        private static IEnumerable<CodeInstruction> Rewrite(IEnumerable<CodeInstruction> instructions)
        {
            var output=new List<CodeInstruction>();
            int seen=0,stackWrites=0;
            foreach(var instruction in instructions)
            {
                if(instruction.opcode==OpCodes.Ldfld && Equals(instruction.operand,count))
                {
                    seen++;
                    var first=new CodeInstruction(OpCodes.Ldarg_0);
                    first.labels.AddRange(instruction.labels); first.blocks.AddRange(instruction.blocks);
                    instruction.labels.Clear(); instruction.blocks.Clear();
                    output.Add(first);output.Add(new CodeInstruction(OpCodes.Ldarg_1));
                    instruction.opcode=OpCodes.Call;
                    instruction.operand=typeof(CraftingMaterialPatch).GetMethod("MaterialCount",BindingFlags.Static|BindingFlags.NonPublic);
                }
                if(instruction.opcode==OpCodes.Callvirt && Equals(instruction.operand,stackSetter))
                {
                    stackWrites++;
                    if(stackWrites==1)
                    {
                        var first=new CodeInstruction(OpCodes.Ldloc_0);
                        first.labels.AddRange(instruction.labels);first.blocks.AddRange(instruction.blocks);
                        instruction.labels.Clear();instruction.blocks.Clear();
                        output.Add(first);output.Add(new CodeInstruction(OpCodes.Ldarg_0));output.Add(new CodeInstruction(OpCodes.Ldarg_1));
                        output.Add(new CodeInstruction(OpCodes.Ldloc_S,(byte)4));
                        output.Add(new CodeInstruction(OpCodes.Call,typeof(CraftingMaterialPatch).GetMethod("OutputCount",BindingFlags.Static|BindingFlags.NonPublic)));
                    }
                }
                output.Add(instruction);
            }
            if(stackWrites!=3)throw new InvalidDataException("Unexpected native stack write count: "+stackWrites);
            if(seen!=3)throw new InvalidDataException("Unexpected material read count: "+seen);
            return output;
        }
        private static void UiSlot<T>(object __instance,ref T __1) where T:class
        {
            if(__1==null || blueprint.GetValue(__instance)==null || actor.GetValue(__instance)==null)return;
            int original=(int)count.GetValue(__1);
            int adjusted=MaterialCount(__1,blueprint.GetValue(__instance),actor.GetValue(__instance));
            if(original==adjusted)return;
            // The UI owns its copy; do not mutate the recipe's shared slot.
            var copy=(T)clone.Invoke(__1,null);
            count.SetValue(copy,adjusted);
            __1=copy;
        }
    }
}
