using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace UnderrailBalance.Plugin
{
    internal static class ItemSettings
    {
        internal const string FileName = "underrailbalance.items.cfg";
        internal const int MaximumProfileBytes = 128 * 1024;
        internal const int MaximumWeight = 60000;
        internal const string WeightSuffix = ".weight";
        internal static readonly string[] Groups =
        {
            "ammo", "armor", "components", "consumables", "devices", "expendables", "grenades", "luxury", "misc", "traps", "vehicleparts", "weapons"
        };

        internal static bool IsLibraryPath(string path)
        {
            if (string.IsNullOrEmpty(path) || path.Length > 180 || path.IndexOf("..", StringComparison.Ordinal) >= 0) return false;
            int slash = path.IndexOf('\\');
            if (slash < 1 || slash == path.Length - 1 || Array.IndexOf(Groups, path.Substring(0, slash).ToLowerInvariant()) < 0) return false;
            foreach (var ch in path)
                if (!(ch >= 'a' && ch <= 'z' || ch >= 'A' && ch <= 'Z' || ch >= '0' && ch <= '9' || ch == '.' || ch == '\\' || ch == '-' || ch == '_' || ch == ' ')) return false;
            return !path.EndsWith("\\", StringComparison.Ordinal) && !path.EndsWith(".item", StringComparison.OrdinalIgnoreCase) && path.IndexOf("\\\\", StringComparison.Ordinal) < 0;
        }

        internal static bool WeightKey(string key, out string path)
        {
            const string prefix = "item.";
            path = null;
            if (!key.StartsWith(prefix, StringComparison.Ordinal) || !key.EndsWith(WeightSuffix, StringComparison.Ordinal) || key.Length <= prefix.Length + WeightSuffix.Length) return false;
            path = key.Substring(prefix.Length, key.Length - prefix.Length - WeightSuffix.Length);
            return IsLibraryPath(path);
        }

        internal static Dictionary<string, double> Read(Stream stream)
        {
            if (stream.Length > MaximumProfileBytes) throw new InvalidDataException("Item settings exceed 128 KiB.");
            var values = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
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
                        if (line != "schemaVersion=1") throw new InvalidDataException("Unrecognized item settings version.");
                        schema = true;
                        continue;
                    }
                    int eq = line.IndexOf('=');
                    string path;
                    int weight;
                    if (eq < 1 || !WeightKey(line.Substring(0, eq).Trim(), out path) ||
                        !int.TryParse(line.Substring(eq + 1).Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out weight) || weight < 0 || weight > MaximumWeight)
                        throw new InvalidDataException("Item weight must be between 0 and 600 with at most two decimal places.");
                    if (values.ContainsKey(path)) throw new InvalidDataException("The same item weight is set more than once.");
                    values.Add(path, weight * .01);
                }
                if (!schema) throw new InvalidDataException("Missing item settings version.");
            }
            return values;
        }
    }
}
