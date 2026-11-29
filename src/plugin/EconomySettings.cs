using System;
using System.IO;
using System.Globalization;
using System.Collections.Generic;

namespace UnderrailBalance.Plugin
{
    internal sealed class EconomySettings
    {
        internal readonly int BuyPercent, SellPercent, RestockPercent, CurrencyPercent, DemandPercent;
        private EconomySettings(int buy, int sell, int restock, int currency, int demand) { BuyPercent=buy; SellPercent=sell; RestockPercent=restock; CurrencyPercent=currency; DemandPercent=demand; }
        internal static EconomySettings Read(Stream stream)
        {
            if(stream.Length>1024) throw new InvalidDataException("Economy profile too large.");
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
                        if(line!="schemaVersion=1") throw new InvalidDataException("Expected economy schemaVersion=1.");
                        schema=true; continue;
                    }
                    int pos=line.IndexOf('=');
                    int value;
                    if(pos<1 || !int.TryParse(line.Substring(pos+1).Trim(),NumberStyles.None,CultureInfo.InvariantCulture,out value) || value<25 || value>300)
                        throw new InvalidDataException("Invalid economy percentage: "+line);
                    var key=line.Substring(0,pos).Trim();
                    if((key!="buyPricePercent" && key!="sellPricePercent" && key!="restockIntervalPercent" && key!="merchantCurrencyPercent" && key!="merchantDemandPercent") || fields.ContainsKey(key))
                        throw new InvalidDataException("Unknown or duplicate economy setting: "+key);
                    fields.Add(key,value);
                }
            }
            if(!schema) throw new InvalidDataException("Missing economy schema.");
            int buy,sell,restock,currency,demand;
            return new EconomySettings(fields.TryGetValue("buyPricePercent",out buy)?buy:100,fields.TryGetValue("sellPricePercent",out sell)?sell:100,fields.TryGetValue("restockIntervalPercent",out restock)?restock:100,fields.TryGetValue("merchantCurrencyPercent",out currency)?currency:100,fields.TryGetValue("merchantDemandPercent",out demand)?demand:100);
        }
    }
}
