using System;
using System.IO;
using System.Globalization;
using System.Collections.Generic;

namespace UnderrailBalance.Plugin
{
    internal sealed class LootSettings
    {
        internal const int Limit = 9999;
        internal sealed class ItemRule
        {
            internal readonly string Type, Id, Name, Group, MinimumKey, MaximumKey;
            internal ItemRule(string type,string id,string name,string group)
            {
                Type=type; Id=id; Name=name; Group=group;
                MinimumKey="loot."+id+".min"; MaximumKey="loot."+id+".max";
            }
        }

        internal static readonly ItemRule[] Items =
        {
            new ItemRule("a54","currency.sc","Charons","currencyPercent"),
            new ItemRule("a54","currency.sgs","SGS Credits","currencyPercent"),
            new ItemRule("dgr","Ammo.Caliber_5_Std","5mm Standard Round","ammoPercent"),
            new ItemRule("dgr","Ammo.Caliber_762_Std","7.62mm Standard Round","ammoPercent"),
            new ItemRule("dgr","Ammo.Caliber_9_Std","9mm Standard Round","ammoPercent"),
            new ItemRule("dgr","Ammo.Caliber_44_Std",".44 Standard Round","ammoPercent"),
            new ItemRule("dgr","Ammo.Caliber_86_Std","8.6mm Standard Round","ammoPercent"),
            new ItemRule("dgr","Ammo.Caliber_127_Std","12.7mm Standard Round","ammoPercent"),
            new ItemRule("dgr","Ammo.Bolt","Bolt","ammoPercent"),
            new ItemRule("dgn","med.healthHypo","Health Hypo","consumablePercent"),
            new ItemRule("dgn","med.bandage","Bandage","consumablePercent"),
            new ItemRule("dgn","med.antidote","Antidote","consumablePercent"),
            new ItemRule("a3e","food.cannedMeat","Canned Meat","consumablePercent")
        };
        private static readonly Dictionary<string,ItemRule> ById = Index();
        private readonly Dictionary<string,int> fields;

        private LootSettings(Dictionary<string,int> fields) { this.fields=fields; }

        internal bool Enabled
        {
            get
            {
                foreach(var setting in fields)
                    if(setting.Value!=100||IsBound(setting.Key))return true;
                return false;
            }
        }

        private static Dictionary<string,ItemRule> Index()
        {
            var result=new Dictionary<string,ItemRule>(StringComparer.Ordinal);
            foreach(var item in Items)result.Add(item.Id,item);
            return result;
        }

        internal static bool IsBound(string key)
        {
            if(!key.StartsWith("loot.",StringComparison.Ordinal))return false;
            int last=key.LastIndexOf('.');
            return last>5 && (key.EndsWith(".min",StringComparison.Ordinal)||key.EndsWith(".max",StringComparison.Ordinal))
                && ById.ContainsKey(key.Substring(5,last-5));
        }
        internal static LootSettings Read(Stream stream)
        {
            if(stream.Length>4096) throw new InvalidDataException("Loot settings exceed 4 KiB.");
            var fields=new Dictionary<string,int>(StringComparer.Ordinal);
            bool schema=false;
            using(var reader=new StreamReader(stream))
            {
                string line;
                while((line=reader.ReadLine())!=null)
                {
                    line=line.Trim();
                    if(line.Length==0 || line[0]=='#') continue;
                    if(!schema)
                    {
                        if(line!="schemaVersion=1") throw new InvalidDataException("Expected loot schemaVersion=1.");
                        schema=true; continue;
                    }
                    int pos=line.IndexOf('='),value;
                    if(pos<1 || !int.TryParse(line.Substring(pos+1).Trim(),NumberStyles.None,CultureInfo.InvariantCulture,out value))
                        throw new InvalidDataException("Enter a whole number for loot quantities or percentages.");
                    var key=line.Substring(0,pos).Trim();
                    if(fields.ContainsKey(key))throw new InvalidDataException("A loot setting appears more than once.");
                    if(IsBound(key))
                    {
                        if(value<1||value>Limit)throw new InvalidDataException("Loot stack limits must be between 1 and "+Limit+".");
                    }
                    else if((key!="currencyPercent"&&key!="ammoPercent"&&key!="consumablePercent")||value<25||value>300)
                        throw new InvalidDataException("Loot percentages must be between 25 and 300.");
                    fields.Add(key,value);
                }
            }
            if(!schema) throw new InvalidDataException("Missing loot schema.");
            foreach(var item in Items)
                if(fields.TryGetValue(item.MinimumKey,out int minimum)&&fields.TryGetValue(item.MaximumKey,out int maximum)&&minimum>maximum)
                    throw new InvalidDataException(item.Name+": minimum stack cannot exceed maximum stack.");
            return new LootSettings(fields);
        }
        internal int Quantity(string type,string id,int original,int cap)
        {
            if(id==null||!ById.TryGetValue(id,out var item)||item.Type!=type)return original;
            bool hasMin=fields.TryGetValue(item.MinimumKey,out int minimum);
            bool hasMax=fields.TryGetValue(item.MaximumKey,out int maximum);
            if(hasMin||hasMax)
                return Math.Min(cap,Math.Max(hasMin?minimum:1,Math.Min(hasMax?maximum:cap,original)));
            int percent;
            if(!fields.TryGetValue(item.Group,out percent)||percent==100)return original;
            return Math.Min(cap,(int)Math.Min(int.MaxValue,Math.Max(1,Math.Round((double)original*percent/100.0))));
        }
    }
}
