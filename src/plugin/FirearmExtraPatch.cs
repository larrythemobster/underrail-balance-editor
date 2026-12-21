using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace UnderrailBalance.Plugin
{
    // Separate reviewed call sites; never change the serialized weapon or offense cache.
    internal static class FirearmExtraPatch
    {
        private static MethodInfo chance, bonus, precision, cachedChance, cachedBonus, optimalRange, burstPrecision, extraBurstRounds, reloadCost, maximumRange, currentWeapon, definition;
        private static readonly Dictionary<MethodBase, int[]> Sites = new Dictionary<MethodBase, int[]>();
        private static readonly string[] Replacements = { "Chance", "Bonus", "Precision", "CachedChance", "CachedBonus", "OptimalRange", "BurstPrecision", "ExtraBurstRounds", "ReloadCost" };
        internal static void Install(Harmony harmony, MethodInfo[] getters, MethodInfo current, MethodInfo typedDefinition, MethodInfo maxRange,
            MethodInfo tooltip, MethodInfo melee, MethodInfo ranged, MethodInfo accuracy, MethodInfo normalBurstPrecision, MethodInfo pistolBurstPrecision, MethodInfo normalBurstRounds, MethodInfo pistolBurstRounds, MethodInfo reloadAction, MethodInfo combatStats, bool enableMaximumRange)
        {
            chance=getters[0]; bonus=getters[1]; precision=getters[2]; cachedChance=getters[3]; cachedBonus=getters[4]; optimalRange=getters[5]; maximumRange=maxRange; burstPrecision=getters[6]; extraBurstRounds=getters[7]; reloadCost=getters[8];
            currentWeapon=current; definition=typedDefinition;
            Sites.Add(tooltip,new[]{1,1,4,0,0,3,4,4,2});
            Sites.Add(melee,new[]{1,1,0,1,1,0,0,0,0});
            Sites.Add(ranged,new[]{1,1,0,1,1,0,0,0,0});
            Sites.Add(accuracy,new[]{0,0,2,0,0,2,0,0,0});
            Sites.Add(normalBurstPrecision,new[]{0,0,0,0,0,0,1,0,0});
            Sites.Add(pistolBurstPrecision,new[]{0,0,0,0,0,0,1,0,0});
            Sites.Add(normalBurstRounds,new[]{0,0,0,0,0,0,0,2,0});
            Sites.Add(pistolBurstRounds,new[]{0,0,0,0,0,0,0,2,0});
            Sites.Add(reloadAction,new[]{0,0,0,0,0,0,0,0,4});
            // Character combat stats window: weapon critical chance and bonus. Its range reads belong to MaximumRangePatch.
            Sites.Add(combatStats,new[]{0,0,0,1,1,0,0,0,0});
            try
            {
                foreach(var site in Sites.Keys)
                    harmony.Patch(site, transpiler:new HarmonyMethod(typeof(FirearmExtraPatch).GetMethod("Rewrite",BindingFlags.Static|BindingFlags.NonPublic)));
                if(enableMaximumRange)MaximumRangePatch.Install(harmony,maxRange,optimalRange);
            }
            catch
            {
                foreach(var site in Sites.Keys)
                    harmony.Unpatch(site,typeof(FirearmExtraPatch).GetMethod("Rewrite",BindingFlags.Static|BindingFlags.NonPublic));
                Sites.Clear();
                throw;
            }
        }
        private static IEnumerable<CodeInstruction> Rewrite(IEnumerable<CodeInstruction> instructions, MethodBase original)
        {
            var getters=new[]{chance,bonus,precision,cachedChance,cachedBonus,optimalRange,burstPrecision,extraBurstRounds,reloadCost};
            var expected=Sites[original];
            var count=new int[9];
            var output=new List<CodeInstruction>();
            foreach(var instruction in instructions)
            {
                if(instruction.opcode==OpCodes.Callvirt)
                    for(int i=0;i<getters.Length;i++)
                        if(expected[i]!=0&&Equals(instruction.operand,getters[i]))
                        {
                            count[i]++;
                            instruction.opcode=OpCodes.Call;
                            instruction.operand=typeof(FirearmExtraPatch).GetMethod(Replacements[i],BindingFlags.Static|BindingFlags.NonPublic);
                            break;
                        }
                output.Add(instruction);
            }
            for(int i=0;i<count.Length;i++)
                if(count[i]!=expected[i]) throw new InvalidDataException("Extra stat call count mismatch: "+original+" "+i+" "+count[i]);
            return output;
        }
        private static double Value(MethodInfo getter,object obj) => (double)getter.Invoke(obj,null);
        private static double Chance(object obj) => PistolReadPatch.RuleFor(obj)?.CriticalChanceValue(Value(chance,obj)) ?? Value(chance,obj);
        private static double Bonus(object obj) => PistolReadPatch.RuleFor(obj)?.CriticalBonusValue(Value(bonus,obj)) ?? Value(bonus,obj);
        private static double Precision(object obj) => PistolReadPatch.RuleFor(obj)?.PrecisionValue(Value(precision,obj)) ?? Value(precision,obj);
        internal static float MaximumRange(object obj)
        {
            float native=(float)maximumRange.Invoke(obj,null);
            return PistolReadPatch.RuleFor(obj)?.MaximumRangeValue(native) ?? native;
        }
        internal static float OptimalRange(object obj)
        {
            float native=(float)optimalRange.Invoke(obj,null);
            var rule=PistolReadPatch.RuleFor(obj);
            return rule==null?native:rule.OptimalRangeValue(native,(float)maximumRange.Invoke(obj,null));
        }

        private static double BurstPrecision(object obj) => PistolReadPatch.RuleFor(obj)?.BurstPrecisionValue(Value(burstPrecision,obj)) ?? Value(burstPrecision,obj);
        private static int ExtraBurstRounds(object obj) => PistolReadPatch.RuleFor(obj)?.BurstRoundsValue((int)extraBurstRounds.Invoke(obj,null)) ?? (int)extraBurstRounds.Invoke(obj,null);
        private static double ReloadCost(object obj) => PistolReadPatch.RuleFor(obj)?.ReloadValue(Value(reloadCost,obj)) ?? Value(reloadCost,obj);

        private static object ActiveDefinition(object offense)
        {
            var weapon=currentWeapon.Invoke(offense,null);
            return weapon==null ? null : definition.Invoke(weapon,null);
        }
        private static double CachedChance(object offense)
        {
            double original=Value(cachedChance,offense);
            var obj=ActiveDefinition(offense);
            if(obj==null || PistolReadPatch.RuleFor(obj)?.CriticalChance.HasValue!=true) return original;
            return original+Chance(obj)-Value(chance,obj);
        }
        private static double CachedBonus(object offense)
        {
            double original=Value(cachedBonus,offense);
            var obj=ActiveDefinition(offense);
            if(obj==null || PistolReadPatch.RuleFor(obj)?.CriticalBonus.HasValue!=true) return original;
            return original+Bonus(obj)-Value(bonus,obj);
        }
    }
}

