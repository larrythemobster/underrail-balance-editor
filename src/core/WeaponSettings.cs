using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace UnderrailBalance
{
    internal sealed class WeaponRule
    {
        internal readonly string Id;
        internal readonly int? Minimum;
        internal readonly int? Maximum;
        internal readonly int? BaseAttackAp;

        internal WeaponRule(string id, int? minimum, int? maximum, int? baseAttackAp)
        {
            Id = id;
            Minimum = minimum;
            Maximum = maximum;
            BaseAttackAp = baseAttackAp;
        }
    }

    internal static class WeaponSettings
    {
        internal static WeaponRule[] Read(Stream stream)
        {
            if (stream.Length > 4096)
                throw new InvalidDataException("Weapon settings exceed 4096 bytes.");

            var rules = new List<WeaponRule>(2);
            var weaponIds = new HashSet<string>();
            var hasSchema = false;
            string id = null;
            int? minimum = null, maximum = null, ap = null;

            using (var reader = new StreamReader(stream))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    line = line.Trim();
                    if (line.Length == 0 || line[0] == '#')
                        continue;

                    if (!hasSchema)
                    {
                        if (line != "schemaVersion=2")
                            throw new InvalidDataException("Expected schemaVersion=2 before weapon sections.");
                        hasSchema = true;
                        continue;
                    }

                    if (line[0] == '[' && line[line.Length - 1] == ']')
                    {
                        if (id != null)
                            AddRule(rules, id, minimum, maximum, ap);
                        id = line.Substring(1, line.Length - 2);
                        if ((id != "jackknife" && id != "boningknife") || !weaponIds.Add(id))
                            throw new InvalidDataException("Unknown or duplicate weapon section: " + id);
                        minimum = maximum = ap = null;
                        continue;
                    }

                    int separator = line.IndexOf('=');
                    int value;
                    if (id == null || separator < 1 || !int.TryParse(line.Substring(separator + 1).Trim(),
                        NumberStyles.None, CultureInfo.InvariantCulture, out value))
                        throw new InvalidDataException("Expected key=integer within a weapon section.");

                    string key = line.Substring(0, separator).Trim();
                    switch (key)
                    {
                        case "minimumDamage" when !minimum.HasValue: minimum = value; break;
                        case "maximumDamage" when !maximum.HasValue: maximum = value; break;
                        case "baseAttackAp" when !ap.HasValue: ap = value; break;
                        default: throw new InvalidDataException("Unknown or duplicate setting: " + key);
                    }
                }
            }

            if (!hasSchema)
                throw new InvalidDataException("Missing schemaVersion=2.");
            if (id != null)
                AddRule(rules, id, minimum, maximum, ap);
            return rules.ToArray();
        }

        private static void AddRule(List<WeaponRule> rules, string id, int? minimum, int? maximum, int? ap)
        {
            if (!minimum.HasValue && !maximum.HasValue && !ap.HasValue)
                throw new InvalidDataException("Empty weapon section: " + id);
            if (minimum.HasValue != maximum.HasValue ||
                (minimum.HasValue && (minimum.Value < 1 || maximum.Value > 100 || minimum.Value > maximum.Value)))
                throw new InvalidDataException("Require both damage bounds and 1 <= minimumDamage <= maximumDamage <= 100: " + id);
            if (ap.HasValue && (ap.Value < 1 || ap.Value > 50))
                throw new InvalidDataException("baseAttackAp must be between 1 and 50: " + id);
            rules.Add(new WeaponRule(id, minimum, maximum, ap));
        }
    }
}
