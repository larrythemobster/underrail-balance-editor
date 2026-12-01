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
        internal const string WeightSuffix = ".weight", PriceSuffix = ".value";
        internal const int MaximumPrice = 1000000;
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

        internal static bool WeightKey(string key,out string path)=>Key(key,WeightSuffix,out path);
        internal static bool PriceKey(string key,out string path)=>Key(key,PriceSuffix,out path);
        private static bool Key(string key,string suffix,out string path)
        {
            const string prefix="item.";
            path=null;
            if(!key.StartsWith(prefix,StringComparison.Ordinal)||!key.EndsWith(suffix,StringComparison.Ordinal)||key.Length<=prefix.Length+suffix.Length)return false;
            path=key.Substring(prefix.Length,key.Length-prefix.Length-suffix.Length);
            return IsLibraryPath(path);
        }

        internal static bool ArmorKey(string key,out string path,out string property,out int max)
        {
            path=null;property=null;max=0;
            if(!key.StartsWith("item.armor\\",StringComparison.OrdinalIgnoreCase))return false;
            int split=key.LastIndexOf('.');
            if(split<=5)return false;
            path=key.Substring(5,split-5);property=key.Substring(split+1);
            if(!IsLibraryPath(path))return false;
            if(property=="armorPenalty"){max=100;return true;}
            var match=System.Text.RegularExpressions.Regex.Match(property,@"\A(?:resistance|threshold)(Mechanical|Heat|Cold|Electricity|Acid|Bio|Energy|Psi)\z");
            if(!match.Success)return false;
            max=property.StartsWith("resistance",StringComparison.Ordinal)?100:500;
            return true;
        }
        internal static readonly string[] GeneratedArmorGroups={"all","body","head","feet","leather","metal","tacticalVest","riotGear","metalHelmet","balaclava","greaves","boots","tabi"};
        internal static string GeneratedArmorSlot(string group)
        {
            switch(group)
            {
                case "body":case "leather":case "metal":case "tacticalVest":case "riotGear":return "body";
                case "head":case "metalHelmet":case "balaclava":return "head";
                case "feet":case "greaves":case "boots":case "tabi":return "feet";
                default:return null;
            }
        }
        // The pinned recipes construct these visual families. Restrict them
        // to the native definition slot; unknown appearances use slot rules.
        internal static string GeneratedArmorGroup(string slot,string visual)
        {
            if(string.IsNullOrEmpty(visual))return slot;
            bool Prefix(string prefix)=>visual.Length>prefix.Length&&visual.StartsWith(prefix,StringComparison.Ordinal);
            switch(slot)
            {
                case "body":
                    if(Prefix("Armor.Leather."))return "leather";
                    if(Prefix("Armor.Metal."))return "metal";
                    if(Prefix("Armor.Vest."))return "tacticalVest";
                    if(Prefix("riotGearVest.")||Prefix("riotGearCoat."))return "riotGear";
                    break;
                case "head":
                    if(Prefix("Helmet.Metal."))return "metalHelmet";
                    if(Prefix("balaclava."))return "balaclava";
                    break;
                case "feet":
                    if(Prefix("Greaves."))return "greaves";
                    if(Prefix("Boots."))return "boots";
                    // The cloth recipe also emits a numeric atlas identifier.
                    // Match only the observed black-cloth variant, not the
                    // entire shared Armors atlas or speculative index ranges.
                    if(Prefix("TabiBoots.")||visual=="Armors.210")return "tabi";
                    break;
            }
            return slot;
        }
        internal static int ResolveGeneratedArmorPercent(Dictionary<string,int> values,string group,string property,int fallback=100)
        {
            int value;
            if(values.TryGetValue("generatedArmor."+group+"."+property,out value))return value;
            var slot=GeneratedArmorSlot(group);
            if(slot!=null&&slot!=group&&values.TryGetValue("generatedArmor."+slot+"."+property,out value))return value;
            return values.TryGetValue("generatedArmor.all."+property,out value)?value:fallback;
        }
        internal static readonly string[] GeneratedArmorProperties={"resistancePercent","thresholdPercent","penaltyPercent"};
        internal static bool GeneratedArmorKey(string key)=>GeneratedArmorKey(key,out _);
        internal static bool GeneratedArmorKey(string key,out int max)
        {
            max=0;
            var parts=key.Split('.');
            if(parts.Length!=3||parts[0]!="generatedArmor"||Array.IndexOf(GeneratedArmorGroups,parts[1])<0)return false;
            if(Array.IndexOf(GeneratedArmorProperties,parts[2])>=0){max=300;return true;}
            if(TryArmorReference(parts[1],parts[2],out _))
            {
                max=parts[2].StartsWith("q40Threshold",StringComparison.Ordinal)?500:100;
                return true;
            }
            return false;
        }

        // Measured unmodified quality-40 reference recipes, pinned Steam 1.3.1.2.
        // These are sample-relative targets, not absolute values for every material.
        internal static string ArmorReferenceName(string group)
        {
            switch(group)
            {
                case "leather":return "Rathound leather";
                case "metal":return "Steel plates / sturdy vest";
                case "tacticalVest":return "Sturdy vest / laminated fabric";
                case "riotGear":return "Sturdy vest / laminated fabric";
                case "greaves":return "Steel / soft foam";
                case "boots":return "Rathound leather / soft foam / rubber soles";
                case "metalHelmet":return "Steel / soft foam / visor";
                case "balaclava":return "Black cloth";
                default:return null;
            }
        }
        internal static readonly string[] ArmorTargetProperties={
            "q40ResistanceMechanical","q40ThresholdMechanical","q40ResistanceCold","q40ThresholdCold",
            "q40ResistanceEnergy","q40ThresholdEnergy","q40ThresholdHeat","q40ThresholdAcid","q40Penalty"};
        internal static bool TryArmorReference(string group,string property,out int value)
        {
            value=0;
            // Order: mechanical resistance/threshold, cold R/T, energy R/T,
            // heat threshold, acid threshold, penalty; percentages are whole points.
            int[] sample;
            switch(group)
            {
                case "leather":sample=new[]{20,5,8,2,0,0,0,0,10};break;
                case "metal":sample=new[]{32,12,0,0,24,8,5,5,65};break;
                case "tacticalVest":sample=new[]{18,5,0,0,0,0,0,0,10};break;
                case "riotGear":sample=new[]{18,7,0,0,0,0,0,0,20};break;
                case "greaves":sample=new[]{2,1,0,0,2,1,0,0,10};break;
                case "boots":sample=new[]{2,1,1,0,0,0,0,0,2};break;
                case "metalHelmet":sample=new[]{2,1,0,0,2,1,0,0,20};break;
                case "balaclava":sample=new[]{0,0,10,0,0,0,0,0,0};break;
                default:return false;
            }
            int i=Array.IndexOf(ArmorTargetProperties,property);
            if(i<0||sample[i]<=0)return false;
            value=sample[i];return true;
        }
        internal static double ResolveArmorFactor(Dictionary<string,int> values,string group,string targetProperty,string multiplierProperty)
        {
            if(values.TryGetValue("generatedArmor."+group+"."+targetProperty,out int target)&&
                TryArmorReference(group,targetProperty,out int reference))
                return (double)target/reference;
            return ResolveGeneratedArmorPercent(values,group,multiplierProperty)/100d;
        }
        internal static Dictionary<string,int> ReadArmor(Stream stream)
        {
            var all=ReadAll(stream);
            var values=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
            foreach(var p in all)if(ArmorKey(p.Key,out _,out _,out _)||GeneratedArmorKey(p.Key))values.Add(p.Key,p.Value);
            return values;
        }
        internal static Dictionary<string,double> Read(Stream stream)=>Read(stream,false);
        internal static Dictionary<string,double> ReadPrices(Stream stream)=>Read(stream,true);
        private static Dictionary<string,double> Read(Stream stream,bool prices)
        {
            var values=new Dictionary<string,double>(StringComparer.OrdinalIgnoreCase);
            foreach(var pair in ReadAll(stream))
            {
                string path;
                if(prices?PriceKey(pair.Key,out path):WeightKey(pair.Key,out path))values.Add(path,prices?pair.Value:pair.Value*.01);
            }
            return values;
        }
        private static Dictionary<string,int> ReadAll(Stream stream)
        {
            if (stream.Length > MaximumProfileBytes) throw new InvalidDataException("Item settings exceed 128 KiB.");
            var values = new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
            var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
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
                    if(eq<1)throw new InvalidDataException("Invalid item setting.");
                    var key=line.Substring(0,eq).Trim();
                    bool isPrice=PriceKey(key,out string path);
                    bool isArmor=ArmorKey(key,out _,out _,out int armorMax);
                    if(GeneratedArmorKey(key,out int generatedMax)){isArmor=true;armorMax=generatedMax;}
                    if(!isPrice&&!isArmor&&!WeightKey(key,out path))throw new InvalidDataException("Unrecognized item setting.");
                    int max=isArmor?armorMax:isPrice?MaximumPrice:MaximumWeight;
                    if(!int.TryParse(line.Substring(eq+1).Trim(),NumberStyles.None,CultureInfo.InvariantCulture,out int value)||value<0||value>max)
                        throw new InvalidDataException("Item property out of range: "+key);
                    if(!seen.Add(key))throw new InvalidDataException("The same item property is set more than once.");
                    values.Add(key,value);
                }
                if (!schema) throw new InvalidDataException("Missing item settings version.");
            }
            return values;
        }
    }
}
