using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace UnderrailBalance.Plugin
{
    internal static class ProgressionSettings
    {
        internal sealed class Rule
        {
            internal readonly string Key, Label, Detail;
            internal readonly int Original, Min, Max;

            internal Rule(string key, string label, int original, int min, int max, string detail)
            {
                Key = key; Label = label; Original = original; Min = min; Max = max; Detail = detail;
            }
        }

        internal static readonly Rule[] Creation =
        {
            new Rule("startingAttributes", "Starting attribute points", 5, 0, int.MaxValue, "Extra points above your starting attributes."),
            new Rule("startingSkills", "Starting skill points", 120, 0, int.MaxValue - 15, "Skilled still adds 15 points if you select it."),
            new Rule("startingFeats", "Starting feat selections", 2, 0, int.MaxValue, "You must qualify for every feat you choose.")
        };

        internal static readonly Rule[] Leveling =
        {
            new Rule("levelAttributes", "Attribute points per award", 1, 0, int.MaxValue, "Originally awarded at levels 4, 8, 12, 16, 20 and 24."),
            new Rule("attributeInterval", "Levels between attribute awards", 4, 1, int.MaxValue, "Awards stop before level 25, even with a custom interval."),
            new Rule("levelSkills", "Skill points per level", 40, 0, int.MaxValue - 5, "Awarded from level 2. Skilled still adds 5 points."),
            new Rule("levelFeats", "Feat selections per award", 1, 0, int.MaxValue, "Originally awarded at even levels. Prerequisites still apply."),
            new Rule("featInterval", "Levels between feat awards", 2, 1, int.MaxValue, "The first award is at the interval you set."),
            new Rule("levelSpecializations", "Specialization points per award", 1, 0, int.MaxValue - 1, "Requires Expedition. The first award is at level 16."),
            new Rule("specializationInterval", "Levels between specialization awards", 1, 1, int.MaxValue, "Count from level 16. Bonus points from feats are unchanged.")
        };

        internal static readonly Rule[] Limits =
        {
            new Rule("startingAttributeCap", "Starting attribute limit", 10, 3, int.MaxValue, "Only for new characters. The minimum stays at 3."),
            new Rule("startingSkillCap", "Starting limit per skill", 15, 0, int.MaxValue, "Applies to points you allocate, not bonuses from other skills or gear."),
            new Rule("skillCapGrowth", "Increase in skill limit per level", 5, 0, int.MaxValue, "Added to the starting limit for each level after level 1.")
        };

        internal static readonly string[] SkillAttributeNames={"Strength","Dexterity","Agility","Perception","Will","Intelligence"};
        internal static readonly Rule[] SkillEffects=Array.ConvertAll(SkillAttributeNames,name=>
            new Rule("skill"+name+"EffectPercent",name+": linked skill effect (%)",100,0,1000,
                "100 = native effect, 200 = double native bonus or penalty, 0 = no attribute contribution. Native skill links and other bonuses remain. Only affects skills linked to this attribute."));
        internal static readonly Rule[] Effects =
        {
            new Rule("healthBase","Health: base HP",30,1,100000,"Native formula: base HP + Constitution * HP per CON + level * (HP per level + Constitution * HP per CON per level). Other native modifiers remain."),
            new Rule("healthPerConstitution","Constitution: base HP per point (tenths)",40,0,100000,"40 = 4 HP per Constitution point before level and difficulty modifiers."),
            new Rule("healthPerLevel","Health: HP per level (tenths)",40,0,100000,"40 = 4 HP per character level, before the Constitution contribution."),
            new Rule("healthPerConstitutionLevel","Constitution: HP per point per level (tenths)",12,0,100000,"12 = 1.2 extra HP per Constitution point per level."),
            new Rule("psiSlotsBase","Psi slots: base slots",2,0,8,"Original 2, plus the governing attribute divided by the divisor. Native slot maximum and feats remain."),
            new Rule("psiSlotsAttributeDivisor","Psi slots: attribute points per slot",2,1,30,"Original 2 Intelligence points per slot (Will when the native feat changes the governing attribute)."),
            new Rule("constitutionFortitudeWeight","Constitution: fortitude weight (%)",60,0,200,"Original 60% of Constitution contributes to the native fortitude calculation."),
            new Rule("willFortitudeWeight","Will: fortitude weight (%)",20,0,200,"Original 20% of Will contributes to the native fortitude calculation."),
            new Rule("strengthFortitudeWeight","Strength: fortitude weight (%)",20,0,200,"Original 20% of Strength contributes to the native fortitude calculation."),
            new Rule("strengthCarryBase","Strength: base carrying capacity",100,0,100000,"Base carry weight before Strength and difficulty modifiers."),
            new Rule("strengthCarryPerPoint","Strength: carry weight per point",10,0,10000,"Original 10 per Strength point. Difficulty and equipment bonuses remain."),
            new Rule("dexterityExtendedWeapons","Dexterity: extend attack AP reduction",0,0,1,"1 enables assault rifles, crossbows, sniper rifles, shotguns and energy pistols; native light weapon eligibility remains. 0 retains the original categories."),
            new Rule("dexterityApThreshold","Dexterity: AP reduction threshold",5,0,30,"Only points above this value reduce AP for eligible weapons."),
            new Rule("dexterityApReduction","Dexterity: AP reduction per point (%)",3,0,100,"Percentage points per Dexterity above threshold. Minimum AP and feat modifiers remain; extended eligibility is optional."),
            new Rule("agilityMovementThreshold","Agility: movement bonus threshold",5,0,30,"Only points above this value add movement points."),
            new Rule("agilityMovementPerPoint","Agility: movement points per point",3,0,10000,"Bonus movement points per Agility above threshold. Armor penalties remain.")
        };

        internal static Dictionary<string, int> Read(Stream stream)
        {
            if (stream.Length > 2048) throw new InvalidDataException("Character progression settings are too large.");
            var values = new Dictionary<string, int>(StringComparer.Ordinal);
            using (var reader = new StreamReader(stream))
            {
                bool schema = false;
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    line = line.Trim();
                    if (line.Length == 0 || line[0] == '#') continue;
                    if (!schema)
                    {
                        if (line != "schemaVersion=1") throw new InvalidDataException("Unrecognized character progression settings format.");
                        schema = true;
                        continue;
                    }
                    int split = line.IndexOf('=');
                    if (split < 1) throw new InvalidDataException("Invalid character progression setting.");
                    string key = line.Substring(0, split).Trim();
                    Rule rule = Find(key);
                    if (rule == null) throw new InvalidDataException("Unknown character progression setting: " + key);
                    int value;
                    if (!int.TryParse(line.Substring(split + 1).Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out value) || value < rule.Min || value > rule.Max)
                        throw new InvalidDataException(rule.Label + " must be between " + rule.Min + " and " + rule.Max + ".");
                    if (values.ContainsKey(key)) throw new InvalidDataException(rule.Label + " appears more than once.");
                    values.Add(key, value);
                }
                if (!schema) throw new InvalidDataException("Missing character progression settings version.");
            }
            return values;
        }

        // Native base skills are stored as signed 32-bit integers. Saturate
        // rather than letting a large growth value wrap into a negative cap.
        internal static int SkillCap(int start, int growth, int level)
        {
            return (int)Math.Min(int.MaxValue, (long)start + Math.Max(0L, (long)level - 1) * growth);
        }

        private static Rule Find(string key)
        {
            foreach (Rule rule in Creation) if (rule.Key == key) return rule;
            foreach (Rule rule in Leveling) if (rule.Key == key) return rule;
            foreach (Rule rule in Limits) if (rule.Key == key) return rule;
            foreach (Rule rule in Effects) if (rule.Key == key) return rule; foreach (Rule rule in SkillEffects) if (rule.Key == key) return rule;
            return null;
        }
    }
}
