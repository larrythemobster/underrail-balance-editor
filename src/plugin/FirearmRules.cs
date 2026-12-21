using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace UnderrailBalance.Plugin
{
    // Only mechanical firearm families with the shared normal-attack read paths.
    // Other families need separate mapping/validation before they are exposed.
    internal sealed class FirearmRules
    {
        internal static readonly Dictionary<string, string[]> Families =
            new Dictionary<string, string[]>(StringComparer.Ordinal)
            {
                { "pistol", new[] { "Pistol_5", "Pistol_762", "Pistol_9", "Pistol_44" } },
                { "smg", new[] { "Smg_5", "Smg_762", "Smg_86" } },
                { "assaultRifle", new[] { "AssaultRifle_762", "AssaultRifle_86", "AssaultRifle_9" } },
                { "sniper", new[] { "Sniper_762", "Sniper_86", "Sniper_127" } },
                { "shotgun", new[] {"Shotgun_Regular","Shotgun_Combat"} },
                { "crossbow", new[] {"Crossbow"} },
                { "energy", new[] {"Pistol_Laser","Pistol_Plasma","Pistol_Electro","Pistol_Sonic"} },
                { "chemical", new[] {"Pistol_Acid_Blob","Pistol_Cryo_Blob","Pistol_Indendiary_Blob"} },
                { "machineGun", new[] {"LMG_9","LMG_44","Minigun_44","Minigun_127"} },
                { "launcher", new[] {"GrenadeLauncher_25","GrenadeLauncher_40","RocketLauncher_84","RocketLauncher_40","RocketLauncher_66"} },
                { "fusion", new[] {"FusionCannon"} }
            };
        // Verified frame/caliber combinations from the live catalog. Model names are stable profile aliases.
        private static readonly Dictionary<string, string> Models = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            {"pistol.1", "Hawker"}, {"pistol.2", "Hammerer"}, {"pistol.3", "Neo Luger"}, {"pistol.4", "Falchion"},
            {"smg.1", "Jaguar"}, {"smg.2", "Steel Cat"}, {"smg.3", "Jackrabbit"}, {"smg.4", "Impala"},
            {"rifle.1", "Marauder"}, {"rifle.2", "Huszar"}, {"rifle.3", "Hornet"}, {"rifle.4", "Chimera"},
            {"sniper.1", "Corsair"}, {"sniper.2", "Harbinger"}, {"sniper.3", "Reaper"}, {"sniper.4", "Spearhead"}
        };
        private static readonly Dictionary<string, string> Compatible = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            {"pistol.1","12"}, {"pistol.2","234"}, {"pistol.3","13"}, {"pistol.4","23"},
            {"smg.1","12"}, {"smg.2","23"}, {"smg.3","1"}, {"smg.4","12"},
            {"rifle.1","12"}, {"rifle.2","23"}, {"rifle.3","123"}, {"rifle.4","23"},
            {"sniper.1","123"}, {"sniper.2","23"}, {"sniper.3","12"}, {"sniper.4","1"}
        };
        private readonly Dictionary<string, PistolSettings> sections =
            new Dictionary<string, PistolSettings>(StringComparer.Ordinal);

        internal static bool AllDamageTypes(string subtype)
        {
            return Array.IndexOf(Families["energy"],subtype)>=0 || Array.IndexOf(Families["chemical"],subtype)>=0 || subtype=="FusionCannon";
        }
        internal static string SubtypeFor(string family,char caliber)
        {
            var prefix=family.Split('.')[0];
            return Families[prefix=="rifle"?"assaultRifle":prefix][caliber-'1'];
        }
        internal static IEnumerable<string> Variants()
        {
            foreach(var family in Models)foreach(char c in Compatible[family.Key])yield return "variant:"+family.Value+"@"+SubtypeFor(family.Key,c);
        }
        internal static bool Individual(string section)=>section.StartsWith("weapon:",StringComparison.Ordinal)||section.StartsWith("variant:",StringComparison.Ordinal)||section.StartsWith("crafted:",StringComparison.Ordinal);
        internal static FirearmRules Read(Stream stream)
        {
            if (stream.Length > 32768) throw new InvalidDataException("Firearm profile exceeds 32768 bytes.");
            var result = new FirearmRules();
            var allowed = new HashSet<string>(StringComparer.Ordinal);
            foreach (var family in Families)
            {
                allowed.Add("category:" + family.Key);
                foreach (var subtype in family.Value) allowed.Add("subtype:" + subtype);
            }

            foreach (var model in Models.Values) allowed.Add("model:" + model);
            foreach(var family in Models) foreach(char c in Compatible[family.Key]) allowed.Add("variant:"+family.Value+"@"+SubtypeFor(family.Key,c));

            bool schema = false;
            string section = null;
            int? min=null,max=null;
            float? optimalTiles=null,maximumTiles=null;
            int? damage = null, ap = null, chance = null, bonus = null, precision = null, optimal = null, maximum = null, burstPrecision = null, burstRounds = null, reload = null, battery = null;
            Action finish = () =>
            {
                if (section == null) return;
                if(min.HasValue&&max.HasValue&&min.Value>max.Value)throw new InvalidDataException("Minimum damage exceeds maximum: "+section);
                var parsed = new PistolSettings(damage, ap, chance, bonus, precision, optimal, burstPrecision, burstRounds, reload,min,max,maximumRangePercent:maximum,optimalRangeTiles:optimalTiles,maximumRangeTiles:maximumTiles,batteryCapacityPercent:battery);
                if (!parsed.Any) throw new InvalidDataException("Empty firearm section: " + section);
                if (result.sections.ContainsKey(section)) throw new InvalidDataException("Duplicate firearm section: " + section);
                result.sections.Add(section, parsed);
            };

            using (var reader = new StreamReader(stream))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    line = line.Trim();
                    if (line.Length == 0 || line[0] == '#') continue;
                    if (!schema)
                    {
                        if (line != "schemaVersion=1") throw new InvalidDataException("Expected firearm schemaVersion=1.");
                        schema = true;
                        continue;
                    }
                    if (line[0] == '[' && line[line.Length - 1] == ']')
                    {
                        finish();
                        section = line.Substring(1, line.Length - 2);
                        if (!allowed.Contains(section) && !NamedSelector.Valid(section) && !(CraftedSelector.Valid(section) && !MeleeRules.IsCrafted(section))) throw new InvalidDataException("Unsupported firearm selector: " + section);
                        optimalTiles=maximumTiles=null;
                        min=max=damage = ap = chance = bonus = precision = optimal = maximum = burstPrecision = burstRounds = reload = battery = null;
                        continue;
                    }
                    int pos = line.IndexOf('=');
                    if(section!=null && pos>0 && (line.Substring(0,pos).Trim()=="optimalRangeTiles" || line.Substring(0,pos).Trim()=="maximumRangeTiles"))
                    {
                        var key=line.Substring(0,pos).Trim();
                        if(!decimal.TryParse(line.Substring(pos+1).Trim(),NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var tiles)||tiles<1||tiles>100||decimal.Round(tiles,2)!=tiles)throw new InvalidDataException("Invalid range in tiles: "+line);
                        if(key=="optimalRangeTiles"&&!optimalTiles.HasValue)optimalTiles=(float)tiles;
                        else if(key=="maximumRangeTiles"&&!maximumTiles.HasValue)maximumTiles=(float)tiles;
                        else throw new InvalidDataException("Duplicate range setting: "+line);
                        continue;
                    }
                    int value;
                    if (section == null || pos < 1 || !int.TryParse(line.Substring(pos + 1).Trim(),
                        NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out value))
                        throw new InvalidDataException("Expected key=integer within a firearm section.");
                    switch (line.Substring(0, pos).Trim())
                    {
                        case "damageMin" when !min.HasValue && value>=0 && value<=1000 && Individual(section): min=value; break;
                        case "damageMax" when !max.HasValue && value>=0 && value<=1000 && Individual(section): max=value; break;
                        case "damagePercent" when !damage.HasValue && value >= 25 && value <= 300: damage = value; break;
                        case "baseAttackAp" when !ap.HasValue && value >= 1 && value <= 50: ap = value; break;
                        case "criticalChance" when !chance.HasValue && value >= 0 && value <= 100: chance = value; break;
                        case "criticalDamageBonus" when !bonus.HasValue && value >= 0 && value <= 500: bonus = value; break;
                        case "precisionBonus" when !precision.HasValue && value >= -100 && value <= 100: precision = value; break;
                        case "optimalRangePercent" when !optimal.HasValue && value >= 25 && value <= 300: optimal = value; break;
                        case "maximumRangePercent" when !maximum.HasValue && value >= 25 && value <= 300: maximum = value; break;
                        case "burstPrecision" when !burstPrecision.HasValue && value >= -100 && value <= 100: burstPrecision = value; break;
                        case "extraBurstRounds" when !burstRounds.HasValue && value >= 0 && value <= 10: burstRounds = value; break;
                        case "reloadCostPercent" when !reload.HasValue && value >= 25 && value <= 300: reload = value; break;
                        case "batteryCapacityPercent" when !battery.HasValue && value >= 25 && value <= 500: battery = value; break;
                        default: throw new InvalidDataException("Unknown, duplicate or out-of-range firearm setting: " + line);
                    }
                }
            }
            if (!schema) throw new InvalidDataException("Missing firearm schema.");
            finish();
            return result;
        }

#if !NET10_0_OR_GREATER
        private Dictionary<string,CraftedStatReference> statReferences;
        private int rapidPercent=20,bipodPercent=100;
        internal void BindDamageReferences(string catalogPath,Action<string> warning=null,int rapidRate=20,int bipodRate=100)
        {
            CraftedDamageReferences.Bind(sections,catalogPath);
            rapidPercent=rapidRate;bipodPercent=bipodRate;
            try
            {
                statReferences=CraftedDamageReferences.ReadStats(sections,catalogPath);
                if(statReferences.Count>0&&statReferences.Count<new List<string>(Variants()).Count)
                    warning?.Invoke("Some crafted stat references are missing; unmatched weapons retain exact override semantics.");
            }
            catch(Exception e){warning?.Invoke("Optional crafted stat references unavailable; using exact overrides where no reference exists: "+e.Message);}
        }
#endif
        internal Dictionary<object, PistolSettings> Bind(Type enumType)
        {
            var bound = new Dictionary<object, PistolSettings>();
            foreach (var family in Families)
            {
                sections.TryGetValue("category:" + family.Key, out var common);
                foreach (var subtype in family.Value)
                {
                    sections.TryGetValue("subtype:" + subtype, out var specific);
                    var merged = PistolSettings.Merge(specific, common);
                    if (!merged.Any) continue;
                    if (!Enum.IsDefined(enumType, subtype))
                        throw new InvalidDataException("Missing mapped firearm subtype: " + subtype);
                    bound.Add(Enum.Parse(enumType, subtype), merged);
                }
            }
            return bound;
        }

        internal bool HasExtra { get { foreach (var rule in sections.Values) if (rule.CriticalChance.HasValue || rule.CriticalBonus.HasValue || rule.PrecisionBonus.HasValue || rule.OptimalRangePercent.HasValue || rule.MaximumRangePercent.HasValue || rule.OptimalRangeTiles.HasValue || rule.MaximumRangeTiles.HasValue || rule.BurstPrecision.HasValue || rule.ExtraBurstRounds.HasValue || rule.ReloadCostPercent.HasValue) return true; return false; } }

        internal bool HasBattery { get { foreach(var rule in sections.Values)if(rule.BatteryCapacityPercent.HasValue&&rule.BatteryCapacityPercent.Value!=100)return true;return false; } }
        internal bool HasMaximumRange { get { foreach(var rule in sections.Values)if(rule.MaximumRangeTiles.HasValue || (rule.MaximumRangePercent.HasValue && rule.MaximumRangePercent.Value!=100))return true;return false; } }
        internal bool HasCraftedStats { get { foreach(var rule in sections.Values)if(rule.HasAbsoluteStats)return true;return false; } }
        internal bool HasModels
        {
            get
            {
                foreach (var key in sections.Keys)
                    if (key.StartsWith("model:", StringComparison.Ordinal) || key.StartsWith("variant:",StringComparison.Ordinal) || key.StartsWith("weapon:",StringComparison.Ordinal) || key.StartsWith("crafted:",StringComparison.Ordinal)) return true;
                return false;
            }
        }

        private static bool ValidEnhancementSuffix(string family, string suffix)
        {
            if (string.IsNullOrEmpty(suffix)) return false;
            string previous = null;
            int count = 0;
            bool hasScope = false;
            for (int i = 0; i < suffix.Length; i++)
            {
                char c = suffix[i];
                if ("abegilmrst".IndexOf(c) < 0) return false;
                string token = c.ToString();
                if (family == "rifle" && c == 's' && i + 1 < suffix.Length && "1234".IndexOf(suffix[i + 1]) >= 0)
                {
                    if (hasScope) return false;
                    hasScope = true;
                    token += suffix[++i];
                }
                if (++count > 5 || (previous != null && String.CompareOrdinal(previous, token) >= 0)) return false;
                previous = token;
            }
            return true;
        }

        internal PistolSettings ResolveModel(object subtype, string visualKey, string technicalId, PistolSettings fallback, bool rapid=false,string[] retrofitParts=null)
        {
            if(subtype!=null && !string.IsNullOrEmpty(technicalId))
            {
                bool supported=false; foreach(var members in Families.Values) if(Array.IndexOf(members,subtype.ToString())>=0) supported=true;
                                if(!supported)return fallback;
                string namedKey=NamedSelector.Key(technicalId,visualKey);
                sections.TryGetValue(namedKey,out var named);
                if(named==null&&fallback==null)return null;
                var resolved=PistolSettings.Merge(named,fallback);
#if !NET10_0_OR_GREATER
                // Preserve original exact edits until a named weapon is retrofitted.
                if(retrofitParts!=null&&retrofitParts.Length>0&&statReferences!=null&&statReferences.TryGetValue(namedKey,out var original))
                {
                    string namedFamily=Array.IndexOf(Families["sniper"],subtype.ToString())>=0?"sniper":
                        Array.IndexOf(Families["assaultRifle"],subtype.ToString())>=0?"rifle":"other";
                    string suffix="";
                    foreach(string part in retrofitParts)
                    {
                        if(part=="rapidReloader")suffix+="r";
                        else if(part=="crossbowReloader")suffix+="p";
                        else if(part=="forwardGrip"&&subtype.ToString()=="Shotgun_Regular")suffix+="c";
                        else if(part=="rifleBipod")suffix+="i";
                    }
                    resolved=resolved.WithStatsReference(original,suffix,"named:"+namedFamily,rapidPercent,bipodPercent);
                    if(resolved.AbsoluteDamage&&original.DamageMin.HasValue&&original.DamageMax.HasValue)
                        resolved=resolved.WithReference(original.DamageMin.Value,original.DamageMax.Value);
                }
#endif
                return resolved;
            }
            if(subtype!=null && subtype.ToString()=="RocketLauncher_84" && string.IsNullOrEmpty(technicalId) && visualKey=="xphw_Weapons.240" && sections.TryGetValue(NamedSelector.DisposableLauncher,out var disposable))return PistolSettings.Merge(disposable,fallback);
            if(subtype!=null && string.IsNullOrEmpty(technicalId) && !MeleeRules.IsMeleeSubtype(subtype.ToString()))
            {
                var crafted=CraftedSelector.Key(subtype.ToString(),visualKey);
                if(crafted!=null)
                {
                    sections.TryGetValue(crafted,out var exact);
                    if(exact!=null||((subtype.ToString()=="Crossbow"||Array.IndexOf(Families["energy"],subtype.ToString())>=0||Array.IndexOf(Families["shotgun"],subtype.ToString())>=0)&&fallback!=null))
                    {
                        var resolved=PistolSettings.Merge(exact,fallback);
#if !NET10_0_OR_GREATER
                        // Pneumatic reloaders subtract a flat native AP amount, not a percentage.
                        if((subtype.ToString()=="Crossbow"||Array.IndexOf(Families["energy"],subtype.ToString())>=0||Array.IndexOf(Families["shotgun"],subtype.ToString())>=0)&&resolved.HasAbsoluteStats)
                        {
                            CraftedStatReference reference=null;
                            statReferences?.TryGetValue(crafted,out reference);
                            string suffix=rapid?"r":null;
                            // A regular shotgun's native grip subtracts five AP before the rapid reloader.
                            var visualParts=visualKey.Split('.');
                            if(suffix!=null&&subtype.ToString()=="Shotgun_Regular"&&visualParts.Length==4&&visualParts[3].IndexOf('c')>=0)suffix+="c";
                            resolved=resolved.WithStatsReference(reference,suffix,subtype.ToString()=="Crossbow"?"crossbow":Array.IndexOf(Families["energy"],subtype.ToString())>=0?"energy":"shotgun",rapidPercent,bipodPercent);
                        }
#endif
                        return resolved;
                    }
                }
            }
            // Crafted model rules target recipe definitions only.
            if (subtype == null || !string.IsNullOrEmpty(technicalId) || string.IsNullOrEmpty(visualKey) || visualKey.Length > 64)
                return fallback;
            var parts = visualKey.Split('.');
            if (parts.Length < 3) return fallback;
            var family = parts[0] + "." + parts[1];
            if (!Models.TryGetValue(family, out var name) || parts[2].Length != 1 ||
                Compatible[family].IndexOf(parts[2][0]) < 0) return fallback;
            int caliber = parts[2][0] - '1';
            string expected;
            int required = 3;
            switch (parts[0])
            {
                case "pistol": expected = Families["pistol"][caliber]; break;
                case "smg": expected = Families["smg"][caliber]; break;
                case "rifle": expected = Families["assaultRifle"][caliber]; break;
                case "sniper":
                    expected = Families["sniper"][caliber];
                    required = 4;
                    if (parts.Length < required || parts[3].Length != 1 || "123".IndexOf(parts[3][0]) < 0) return fallback;
                    break;
                default: return fallback;
            }
            if (!string.Equals(expected, subtype.ToString(), StringComparison.Ordinal)) return fallback;
            if (parts.Length != required)
            {
                // Native visual keys sort enhancement tokens, not individual characters.
                // Rifle scopes use a numbered token (s1...s4); expanded recipes may
                // contain up to five enhancements. Identity still requires exact
                // family, caliber, subtype and an empty technical ID.
                if (parts.Length != required + 1 || !ValidEnhancementSuffix(parts[0], parts[required])) return fallback;
            }
            sections.TryGetValue("model:" + name, out var specific);
            sections.TryGetValue("variant:" + name+"@"+expected,out var variant);
            if(specific==null && variant==null && fallback==null)return fallback;
            var merged=PistolSettings.Merge(variant,PistolSettings.Merge(specific,fallback));
#if !NET10_0_OR_GREATER
            if(merged.HasAbsoluteStats)
            {
                CraftedStatReference reference=null;
                statReferences?.TryGetValue("variant:"+name+"@"+expected,out reference);
                string suffix=parts.Length>required?parts[required]:"";
                merged=merged.WithStatsReference(reference,suffix,parts[0],rapidPercent,bipodPercent);
            }

#endif
            return merged;
        }
    }
}
