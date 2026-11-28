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
        private static readonly Dictionary<string, string[]> Families =
            new Dictionary<string, string[]>(StringComparer.Ordinal)
            {
                { "pistol", new[] { "Pistol_5", "Pistol_762", "Pistol_9", "Pistol_44" } },
                { "smg", new[] { "Smg_5", "Smg_762", "Smg_86" } },
                { "assaultRifle", new[] { "AssaultRifle_762", "AssaultRifle_86", "AssaultRifle_9" } },
                { "sniper", new[] { "Sniper_762", "Sniper_86", "Sniper_127" } }
            };
        private readonly Dictionary<string, PistolSettings> sections =
            new Dictionary<string, PistolSettings>(StringComparer.Ordinal);

        internal static FirearmRules Read(Stream stream)
        {
            if (stream.Length > 8192) throw new InvalidDataException("Firearm profile exceeds 8192 bytes.");
            var result = new FirearmRules();
            var allowed = new HashSet<string>(StringComparer.Ordinal);
            foreach (var family in Families)
            {
                allowed.Add("category:" + family.Key);
                foreach (var subtype in family.Value) allowed.Add("subtype:" + subtype);
            }

            bool schema = false;
            string section = null;
            int? damage = null, ap = null;
            Action finish = () =>
            {
                if (section == null) return;
                if (!damage.HasValue && !ap.HasValue) throw new InvalidDataException("Empty firearm section: " + section);
                if (result.sections.ContainsKey(section)) throw new InvalidDataException("Duplicate firearm section: " + section);
                result.sections.Add(section, new PistolSettings(damage, ap));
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
                        if (!allowed.Contains(section)) throw new InvalidDataException("Unsupported firearm selector: " + section);
                        damage = ap = null;
                        continue;
                    }
                    int pos = line.IndexOf('=');
                    int value;
                    if (section == null || pos < 1 || !int.TryParse(line.Substring(pos + 1).Trim(),
                        NumberStyles.None, CultureInfo.InvariantCulture, out value))
                        throw new InvalidDataException("Expected key=integer within a firearm section.");
                    switch (line.Substring(0, pos).Trim())
                    {
                        case "damagePercent" when !damage.HasValue && value >= 25 && value <= 300: damage = value; break;
                        case "baseAttackAp" when !ap.HasValue && value >= 1 && value <= 50: ap = value; break;
                        default: throw new InvalidDataException("Unknown, duplicate or out-of-range firearm setting: " + line);
                    }
                }
            }
            if (!schema) throw new InvalidDataException("Missing firearm schema.");
            finish();
            return result;
        }

        internal Dictionary<object, PistolSettings> Bind(Type enumType)
        {
            var bound = new Dictionary<object, PistolSettings>();
            foreach (var family in Families)
            {
                sections.TryGetValue("category:" + family.Key, out var common);
                foreach (var subtype in family.Value)
                {
                    sections.TryGetValue("subtype:" + subtype, out var specific);
                    var damage = specific?.DamagePercent ?? common?.DamagePercent;
                    var ap = specific?.BaseAttackAp ?? common?.BaseAttackAp;
                    if (!damage.HasValue && !ap.HasValue) continue;
                    if (!Enum.IsDefined(enumType, subtype))
                        throw new InvalidDataException("Missing mapped firearm subtype: " + subtype);
                    bound.Add(Enum.Parse(enumType, subtype), new PistolSettings(damage, ap));
                }
            }
            return bound;
        }
    }
}
