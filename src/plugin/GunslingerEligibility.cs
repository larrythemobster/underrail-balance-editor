using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace UnderrailBalance.Plugin
{
    // The native feat gates effect construction on the equipped weapon and
    // separately restricts the resulting AP effect to the pistol category.
    // Keep both checks local to this feat; never reclassify a weapon globally.
    internal static class GunslingerEligibility
    {
        private static MethodInfo offense,currentWeapon,definition,category,nativeFirearm,subtype;
        private static bool energySelected;
        private static readonly bool[] Selected=new bool[6];
        private static readonly string[] Keys={"gunslingerPistols","gunslingerSmgs","gunslingerRifles","gunslingerSnipers","gunslingerShotguns","gunslingerCrossbows"};
        internal static void Install(Harmony harmony,Module module,FeatSettings settings,List<MethodInfo> patched)
        {
            if(!Keys.Any(settings.Has)&&!settings.Has("gunslingerEnergyPistols"))return;
            energySelected=settings.Get("gunslingerEnergyPistols",0)==1;
            for(int i=0;i<Keys.Length;i++)Selected[i]=settings.Get(Keys[i],i==0?1:0)==1;
            var method=SteamBuild.Verify(module,0x0600AA28,"0b85baa48c502a06b8977cfd7864ce51c921d2f9996acc0427471b2c6fa8f081") as MethodInfo;
            var assembly=module.Assembly;
            if(method==null||method.DeclaringType.FullName!="dtc"||method.Name!="cy")throw new InvalidDataException("Unexpected Gunslinger mapping.");
            MethodInfo Find(string type,string name,string result,params Type[] args)
            {
                return assembly.GetType(type,true).GetMethods(BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static|BindingFlags.Instance)
                    .Single(m=>m.Name==name&&m.ReturnType.FullName==result&&m.GetParameters().Select(p=>p.ParameterType).SequenceEqual(args));
            }
            offense=Find("efk","u","dcu");currentWeapon=Find("dcu","u","cd1");
            definition=Find("cd1","fu","bke");category=Find("bke","e","btz");
            nativeFirearm=Find("euf","m","System.Boolean",assembly.GetType("cd1",true));
            subtype=assembly.GetType("euf",true).GetMethod("d",new[]{definition.ReturnType});
            if(subtype==null||!subtype.IsStatic||Nullable.GetUnderlyingType(subtype.ReturnType)?.FullName!="TimelapseVertigo.Rules.Combat.WeaponSubtype")
                throw new InvalidDataException("Unexpected Gunslinger subtype mapping.");
            if(Enum.GetUnderlyingType(category.ReturnType)!=typeof(int))throw new InvalidDataException("Unexpected Gunslinger weapon category.");
            patched.Add(method);
            harmony.Patch(method,transpiler:new HarmonyMethod(typeof(GunslingerEligibility).GetMethod(nameof(Rewrite),BindingFlags.Static|BindingFlags.NonPublic)));
        }
        private static int Category(object weapon)
        {
            var def=weapon==null?null:definition.Invoke(weapon,null);
            return def==null?-1:Convert.ToInt32(category.Invoke(def,null));
        }
        private static bool Eligible(object weapon)
        {
            int kind=Category(weapon);
            if(kind<0||kind>=Selected.Length)return false;
            if(kind!=0)return Selected[kind];
            // Keep conventional and energy pistol switches independent.
            if((bool)nativeFirearm.Invoke(null,new[]{weapon}))return Selected[0];
            var def=definition.Invoke(weapon,null);
            return energySelected&&Array.IndexOf(FirearmRules.Families["energy"],subtype.Invoke(null,new[]{def})?.ToString())>=0;
        }
        private static int EquippedCategory(object actor)
        {
            return Category(currentWeapon.Invoke(offense.Invoke(actor,null),null));
        }
        private static IEnumerable<CodeInstruction> Rewrite(IEnumerable<CodeInstruction> instructions)
        {
            var list=instructions.ToList();
            int gates=0,eligibility=0,filters=0;
            for(int index=0;index<list.Count;index++)
            {
                var i=list[index];
                if(i.opcode==OpCodes.Callvirt&&Equals(i.operand,category))
                {
                    if(index+1>=list.Count||list[index+1].opcode!=OpCodes.Brtrue)throw new InvalidDataException("Unexpected Gunslinger category branch.");
                    // The subsequent weapon predicate performs the complete configured check.
                    list[index+1].opcode=OpCodes.Pop;list[index+1].operand=null;gates++;
                }
                else if(i.opcode==OpCodes.Call&&Equals(i.operand,nativeFirearm))
                {
                    i.operand=typeof(GunslingerEligibility).GetMethod(nameof(Eligible),BindingFlags.Static|BindingFlags.NonPublic);eligibility++;
                }
                else if(i.opcode==OpCodes.Callvirt&&i.operand is MethodInfo add&&add.Name=="Add"&&add.DeclaringType.IsGenericType&&add.DeclaringType.GetGenericTypeDefinition()==typeof(List<>)&&add.DeclaringType.GetGenericArguments()[0]==category.ReturnType)
                {
                    if(index==0||list[index-1].opcode!=OpCodes.Ldc_I4_0)throw new InvalidDataException("Unexpected Gunslinger AP category filter.");
                    list[index-1].opcode=OpCodes.Ldarg_1;list[index-1].operand=null;
                    list.Insert(index,new CodeInstruction(OpCodes.Call,typeof(GunslingerEligibility).GetMethod(nameof(EquippedCategory),BindingFlags.Static|BindingFlags.NonPublic)));
                    index++;filters++;
                }
            }
            if(gates!=1||eligibility!=1||filters!=1)throw new InvalidDataException("Unexpected Gunslinger eligibility read counts.");
            return list;
        }
    }
}
