using System;
using System.Globalization;
using System.IO;

namespace UnderrailBalance.Plugin
{
    // Independent opt-in experimental profile; existing schema 2 weapon profiles stay unchanged.
    internal sealed class PistolSettings
    {
        internal readonly int? DamagePercent, DamageMin, DamageMax;
        internal readonly int? BaseAttackAp, CriticalChance, CriticalBonus, PrecisionBonus, OptimalRangePercent, BurstPrecision, ExtraBurstRounds, ReloadCostPercent;

        internal PistolSettings(int? damagePercent, int? baseAttackAp, int? criticalChance = null, int? criticalBonus = null, int? precisionBonus = null, int? optimalRangePercent = null, int? burstPrecision = null, int? extraBurstRounds = null, int? reloadCostPercent = null, int? damageMin = null, int? damageMax = null)
        {
            DamagePercent = damagePercent; DamageMin=damageMin; DamageMax=damageMax;
            BaseAttackAp = baseAttackAp; CriticalChance = criticalChance; CriticalBonus = criticalBonus; PrecisionBonus = precisionBonus; OptimalRangePercent = optimalRangePercent; BurstPrecision = burstPrecision; ExtraBurstRounds = extraBurstRounds; ReloadCostPercent = reloadCostPercent;
        }

        internal bool AbsoluteDamage=>DamageMin.HasValue||DamageMax.HasValue;
        internal bool Any => AbsoluteDamage || DamagePercent.HasValue || BaseAttackAp.HasValue || CriticalChance.HasValue || CriticalBonus.HasValue || PrecisionBonus.HasValue || OptimalRangePercent.HasValue || BurstPrecision.HasValue || ExtraBurstRounds.HasValue || ReloadCostPercent.HasValue;
        internal static PistolSettings Merge(PistolSettings specific, PistolSettings common) =>
            new PistolSettings(specific?.DamagePercent ?? common?.DamagePercent, specific?.BaseAttackAp ?? common?.BaseAttackAp,
                specific?.CriticalChance ?? common?.CriticalChance, specific?.CriticalBonus ?? common?.CriticalBonus,
                specific?.PrecisionBonus ?? common?.PrecisionBonus, specific?.OptimalRangePercent ?? common?.OptimalRangePercent, specific?.BurstPrecision ?? common?.BurstPrecision, specific?.ExtraBurstRounds ?? common?.ExtraBurstRounds, specific?.ReloadCostPercent ?? common?.ReloadCostPercent, specific?.DamageMin ?? common?.DamageMin, specific?.DamageMax ?? common?.DamageMax);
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
