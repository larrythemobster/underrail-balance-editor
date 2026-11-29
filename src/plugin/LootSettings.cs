using System;
using System.IO;
using System.Globalization;
using System.Collections.Generic;

namespace UnderrailBalance.Plugin
{
    internal sealed class LootSettings
    {
        internal readonly int Currency, Ammo, Consumables;
        private LootSettings(int currency,int ammo,int consumables) { Currency=currency; Ammo=ammo; Consumables=consumables; }
        internal bool Enabled => Currency!=100 || Ammo!=100 || Consumables!=100;
        internal static LootSettings Read(Stream stream)
        {
            if(stream.Length>1024) throw new InvalidDataException("Loot profile too large.");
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
                    if(pos<1 || !int.TryParse(line.Substring(pos+1).Trim(),NumberStyles.None,CultureInfo.InvariantCulture,out value) || value<25 || value>300)
                        throw new InvalidDataException("Invalid loot percentage: "+line);
                    var key=line.Substring(0,pos).Trim();
                    if((key!="currencyPercent" && key!="ammoPercent" && key!="consumablePercent") || fields.ContainsKey(key))
                        throw new InvalidDataException("Unknown or duplicate loot setting: "+key);
                    fields.Add(key,value);
                }
            }
            if(!schema) throw new InvalidDataException("Missing loot schema.");
            int c,a,m;
            return new LootSettings(fields.TryGetValue("currencyPercent",out c)?c:100,fields.TryGetValue("ammoPercent",out a)?a:100,fields.TryGetValue("consumablePercent",out m)?m:100);
        }
        internal int Percent(string type,string id)
        {
            if(type=="a54" && (id=="currency.sc" || id=="currency.sgs")) return Currency;
            if(type=="dgr")
                switch(id)
                {
                    case "Ammo.Caliber_5_Std": case "Ammo.Caliber_762_Std": case "Ammo.Caliber_9_Std":
                    case "Ammo.Caliber_44_Std": case "Ammo.Caliber_86_Std": case "Ammo.Caliber_127_Std": case "Ammo.Bolt": return Ammo;
                }
            if(type=="dgn" && (id=="med.healthHypo" || id=="med.bandage" || id=="med.antidote")) return Consumables;
            if(type=="a3e" && id=="food.cannedMeat") return Consumables;
            return 100;
        }
    }
}
