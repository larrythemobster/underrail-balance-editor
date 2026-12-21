using System;
using System.Globalization;
using System.IO;

namespace UnderrailBalance.Plugin
{
    internal sealed class CraftedStatReference
    {
        internal readonly int? Ap, Rounds, DamageMin, DamageMax;
        internal readonly double? Crit, CritBonus, Precision, Burst, Reload;
        internal CraftedStatReference(int? ap,double? crit,double? critBonus,double? precision,double? burst,int? rounds,double? reload,int? damageMin=null,int? damageMax=null)
        {Ap=ap;Crit=crit;CritBonus=critBonus;Precision=precision;Burst=burst;Rounds=rounds;Reload=reload;DamageMin=damageMin;DamageMax=damageMax;}

    }

    // Independent opt-in experimental profile; existing schema 2 weapon profiles stay unchanged.
    internal sealed class PistolSettings
    {
        internal readonly int? DamagePercent, DamageMin, DamageMax, ReferenceMin, ReferenceMax;
        internal readonly CraftedStatReference StatsReference;
        internal readonly string EnhancementSuffix, CraftedFamily;
        internal readonly int RapidPercent, BipodPercent;
        internal readonly float? OptimalRangeTiles, MaximumRangeTiles;
        internal readonly int? BaseAttackAp, CriticalChance, CriticalBonus, PrecisionBonus, OptimalRangePercent, BurstPrecision, ExtraBurstRounds, ReloadCostPercent, MaximumRangePercent, BatteryCapacityPercent;

        internal PistolSettings(int? damagePercent, int? baseAttackAp, int? criticalChance = null, int? criticalBonus = null, int? precisionBonus = null, int? optimalRangePercent = null, int? burstPrecision = null, int? extraBurstRounds = null, int? reloadCostPercent = null, int? damageMin = null, int? damageMax = null, int? referenceMin = null, int? referenceMax = null, CraftedStatReference statsReference = null,string enhancementSuffix = null,string craftedFamily = null,int rapidPercent = 20,int bipodPercent = 100,int? maximumRangePercent = null,float? optimalRangeTiles=null,float? maximumRangeTiles=null,int? batteryCapacityPercent=null)
        {
            DamagePercent = damagePercent; DamageMin=damageMin; DamageMax=damageMax; ReferenceMin=referenceMin; ReferenceMax=referenceMax; StatsReference=statsReference; EnhancementSuffix=enhancementSuffix; CraftedFamily=craftedFamily; RapidPercent=rapidPercent; BipodPercent=bipodPercent;
            BaseAttackAp = baseAttackAp; CriticalChance = criticalChance; CriticalBonus = criticalBonus; PrecisionBonus = precisionBonus; OptimalRangePercent = optimalRangePercent; BurstPrecision = burstPrecision; ExtraBurstRounds = extraBurstRounds; ReloadCostPercent = reloadCostPercent; MaximumRangePercent=maximumRangePercent; OptimalRangeTiles=optimalRangeTiles; MaximumRangeTiles=maximumRangeTiles; BatteryCapacityPercent=batteryCapacityPercent;
        }

        internal bool AbsoluteDamage=>DamageMin.HasValue||DamageMax.HasValue;
        internal bool Any => AbsoluteDamage || DamagePercent.HasValue || BaseAttackAp.HasValue || CriticalChance.HasValue || CriticalBonus.HasValue || PrecisionBonus.HasValue || OptimalRangePercent.HasValue || MaximumRangePercent.HasValue || OptimalRangeTiles.HasValue || MaximumRangeTiles.HasValue || BurstPrecision.HasValue || ExtraBurstRounds.HasValue || ReloadCostPercent.HasValue || BatteryCapacityPercent.HasValue;
        internal static PistolSettings Merge(PistolSettings specific, PistolSettings common) =>
            new PistolSettings(specific?.DamagePercent ?? common?.DamagePercent, specific?.BaseAttackAp ?? common?.BaseAttackAp,
                specific?.CriticalChance ?? common?.CriticalChance, specific?.CriticalBonus ?? common?.CriticalBonus,
                specific?.PrecisionBonus ?? common?.PrecisionBonus, specific?.OptimalRangeTiles.HasValue==true?null:specific?.OptimalRangePercent ?? common?.OptimalRangePercent, specific?.BurstPrecision ?? common?.BurstPrecision, specific?.ExtraBurstRounds ?? common?.ExtraBurstRounds, specific?.ReloadCostPercent ?? common?.ReloadCostPercent, specific?.DamageMin ?? common?.DamageMin, specific?.DamageMax ?? common?.DamageMax, specific?.DamageMin.HasValue==true?specific.ReferenceMin:common?.ReferenceMin, specific?.DamageMax.HasValue==true?specific.ReferenceMax:common?.ReferenceMax,maximumRangePercent:specific?.MaximumRangeTiles.HasValue==true?null:specific?.MaximumRangePercent??common?.MaximumRangePercent,optimalRangeTiles:specific?.OptimalRangeTiles??(specific?.OptimalRangePercent.HasValue==true?null:common?.OptimalRangeTiles),maximumRangeTiles:specific?.MaximumRangeTiles??(specific?.MaximumRangePercent.HasValue==true?null:common?.MaximumRangeTiles),batteryCapacityPercent:specific?.BatteryCapacityPercent??common?.BatteryCapacityPercent);
        internal PistolSettings WithReference(int min,int max) =>
            new PistolSettings(DamagePercent,BaseAttackAp,CriticalChance,CriticalBonus,PrecisionBonus,OptimalRangePercent,BurstPrecision,ExtraBurstRounds,ReloadCostPercent,DamageMin,DamageMax,min,max,StatsReference,EnhancementSuffix,CraftedFamily,RapidPercent,BipodPercent,MaximumRangePercent,OptimalRangeTiles,MaximumRangeTiles,BatteryCapacityPercent);
        internal bool HasAbsoluteStats=>BaseAttackAp.HasValue||CriticalChance.HasValue||CriticalBonus.HasValue||PrecisionBonus.HasValue||BurstPrecision.HasValue||ExtraBurstRounds.HasValue||ReloadCostPercent.HasValue;
        internal PistolSettings WithStatsReference(CraftedStatReference reference,string suffix,string family,int rapidPercent,int bipodPercent=100) =>
            new PistolSettings(DamagePercent,BaseAttackAp,CriticalChance,CriticalBonus,PrecisionBonus,OptimalRangePercent,BurstPrecision,ExtraBurstRounds,ReloadCostPercent,DamageMin,DamageMax,ReferenceMin,ReferenceMax,reference,suffix,family,rapidPercent,bipodPercent,MaximumRangePercent,OptimalRangeTiles,MaximumRangeTiles,BatteryCapacityPercent);
        // Recognized crafted weapons use the catalog baseline, including the
        // mandatory standard scope for snipers. Named items retain exact rules.
        internal static int RapidReduction(int ap,int percent)=>Math.Max(1,(int)(ap*(percent/100.0)));
        internal int AttackAp(int native)
        {
            if(!BaseAttackAp.HasValue)return native;
            int target=BaseAttackAp.Value;
            // Without a trusted original reference we cannot distinguish native
            // attachment changes. Retain the documented exact-value fallback.
            if(StatsReference?.Ap.HasValue!=true)return target;
            if(target==StatsReference.Ap.Value)return native;
            if(CraftedFamily!=null&&CraftedFamily.StartsWith("named:",StringComparison.Ordinal))
                return NamedRetrofitAp(native,target);
            if(EnhancementSuffix==null||EnhancementSuffix.IndexOf('r')<0)
                return Math.Max(1,target+(StatsReference?.Ap.HasValue==true?native-StatsReference.Ap.Value:0));
            int baseline=StatsReference.Ap.Value;
            if(CraftedFamily=="shotgun"&&EnhancementSuffix.IndexOf('c')>=0)
            {
                baseline=Math.Max(1,baseline-5);
                target=Math.Max(1,target-5);
            }
            bool bipod=EnhancementSuffix.IndexOf('i')>=0;
            // Native Rifle Bipod has ApModifier=5; assault rifles divide it
            // twice by two, snipers use the full integer value.
            int tuned=(int)Math.Round(5*BipodPercent/100.0,MidpointRounding.AwayFromZero);
            int currentPenalty=bipod?(CraftedFamily=="sniper"?tuned:tuned/4):0;
            int vanillaPenalty=bipod?(CraftedFamily=="sniper"?5:1):0;
            int rate=RapidPercent,flat=currentPenalty;
            if(native!=baseline-RapidReduction(baseline,rate)+flat)
            {
                // First recognize the complete active construction, then the
                // complete vanilla construction. For older weapons try the
                // vanilla bipod penalty before the current customized penalty.
                // Integer AP alone cannot distinguish every historical rate.
                if(native==baseline-RapidReduction(baseline,20)+vanillaPenalty)
                {rate=20;flat=vanillaPenalty;}
                else if(TryRecoverRapid(baseline,native-vanillaPenalty,rate,out int historical))
                {rate=historical;flat=vanillaPenalty;}
                else if(TryRecoverRapid(baseline,native-currentPenalty,rate,out historical))
                {rate=historical;flat=currentPenalty;}
                else
                {
                    // Unknown historical combination: retain the stored delta
                    // instead of inventing a negative bipod penalty.
                    return Math.Max(1,target+native-baseline);
                }
            }
            return Math.Max(1,target-RapidReduction(target,rate)+flat);
        }

        // For a named weapon the retrofit record retains installation order.
        // Replay that order on the edited baseline only when it reproduces the
        // actual stored native AP. Otherwise preserve the measured flat delta.
        private int NamedRetrofitAp(int native,int target)
        {
            int original=StatsReference.Ap.Value;
            int Apply(int start,int rapid,int bipod)
            {
                int ap=start;
                foreach(char part in EnhancementSuffix??"")
                {
                    if(part=='r')ap-=RapidReduction(ap,rapid);
                    else if(part=='p')ap-=4;
                    else if(part=='c')ap-=5;
                    else if(part=='i')
                    {
                        int penalty=(int)Math.Round(5*bipod/100.0,MidpointRounding.AwayFromZero);
                        ap+=CraftedFamily=="named:sniper"?penalty:penalty/4;
                    }
                    ap=Math.Max(1,ap);
                }
                return ap;
            }
            if(Apply(original,RapidPercent,BipodPercent)==native)return Apply(target,RapidPercent,BipodPercent);
            if(Apply(original,20,100)==native)return Apply(target,20,100);
            return Math.Max(1,target+native-original);
        }

        private static bool TryRecoverRapid(int baseline,int stored,int preferred,out int rate)
        {
            rate=preferred;
            int distance=int.MaxValue;
            for(int p=1;p<=80;p++)
                if(baseline-RapidReduction(baseline,p)==stored&&Math.Abs(p-preferred)<distance)
                {rate=p;distance=Math.Abs(p-preferred);}
            return distance!=int.MaxValue;
        }

        // Keep the native difference for other attachment-adjusted statistics.
        internal double CriticalChanceValue(double native)=>CriticalChance.HasValue?Math.Max(0,Math.Min(1,Offset(native,CriticalChance.Value/100.0,StatsReference?.Crit))):native;
        internal double CriticalBonusValue(double native)=>CriticalBonus.HasValue?Math.Max(0,Offset(native,CriticalBonus.Value/100.0,StatsReference?.CritBonus)):native;
        internal double PrecisionValue(double native)=>PrecisionBonus.HasValue?Offset(native,PrecisionBonus.Value/100.0,StatsReference?.Precision):native;
        internal double BurstPrecisionValue(double native)=>BurstPrecision.HasValue?Offset(native,BurstPrecision.Value/100.0,StatsReference?.Burst):native;
        internal int BurstRoundsValue(int native)=>ExtraBurstRounds.HasValue?Math.Max(0,ExtraBurstRounds.Value+(StatsReference?.Rounds.HasValue==true?native-StatsReference.Rounds.Value:0)):native;
        internal double ReloadValue(double native)=>ReloadCostPercent.HasValue?Math.Max(0,StatsReference?.Reload>0?native*(ReloadCostPercent.Value/100.0)/StatsReference.Reload.Value:ReloadCostPercent.Value/100.0):native;
        internal float MaximumRangeValue(float native) => native<=0 || float.IsNaN(native) || float.IsInfinity(native) ? native : MaximumRangeTiles ?? (!MaximumRangePercent.HasValue || MaximumRangePercent.Value==100 ? native : Math.Max(.25f,native*MaximumRangePercent.Value/100f));
        internal float OptimalRangeValue(float native,float nativeMax)
        {
            bool custom=OptimalRangeTiles.HasValue || (OptimalRangePercent.HasValue && OptimalRangePercent.Value!=100);
            bool maxCustom=MaximumRangeTiles.HasValue || (MaximumRangePercent.HasValue && MaximumRangePercent.Value!=100);
            if(!custom && !maxCustom)return native;
            float max=MaximumRangeValue(nativeMax);
            if(max<=0 || float.IsNaN(max) || float.IsInfinity(max))return native;
            if(!custom)return native>0 ? Math.Min(native,max) : native;
            return Math.Min(max,OptimalRangeTiles ?? Math.Max(.25f,(native>0?native:nativeMax)*OptimalRangePercent.Value/100f));
        }
        private static double Offset(double native,double target,double? baseline)=>baseline.HasValue?target+native-baseline.Value:target;
        internal static int ScaleBound(int native,int target,int? reference)
        {
            if(!reference.HasValue)return target;
            // Zero reference has no meaningful ratio; preserve the native delta.
            double value=reference.Value==0?(double)native+target:native*(double)target/reference.Value;
            return (int)Math.Min(int.MaxValue,Math.Max(0,Math.Round(value,MidpointRounding.AwayFromZero)));
        }
        internal static PistolSettings Read(Stream stream)
        {
            if (stream.Length > 1024) throw new InvalidDataException("Pistol profile exceeds 1024 bytes.");
            bool schema = false;
            int? damage = null, ap = null;
            using (var reader = new StreamReader(stream))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    line = line.Trim();
                    if (line.Length == 0 || line[0] == '#') continue;
                    if (!schema)
                    {
                        if (line != "schemaVersion=1") throw new InvalidDataException("Expected pistol schemaVersion=1.");
                        schema = true;
                        continue;
                    }
                    int pos = line.IndexOf('=');
                    int value;
                    if (pos < 1 || !int.TryParse(line.Substring(pos + 1).Trim(), NumberStyles.None,
                        CultureInfo.InvariantCulture, out value))
                        throw new InvalidDataException("Expected key=integer.");
                    switch (line.Substring(0, pos).Trim())
                    {
                        case "damagePercent" when !damage.HasValue && value >= 25 && value <= 300: damage = value; break;
                        case "baseAttackAp" when !ap.HasValue && value >= 1 && value <= 50: ap = value; break;
                        default: throw new InvalidDataException("Unknown, duplicate or out-of-range pistol setting: " + line);
                    }
                }
            }
            if (!schema) throw new InvalidDataException("Missing pistol schema.");
            return new PistolSettings(damage, ap);
        }
    }
}
