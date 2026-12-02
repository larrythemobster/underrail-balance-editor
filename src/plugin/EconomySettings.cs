using System;
using System.IO;
using System.Globalization;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Linq;

namespace UnderrailBalance.Plugin
{
    internal sealed class EconomySettings
    {
        internal readonly Dictionary<string,int> Individual=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
        internal bool HasField(string field)=>Individual.Keys.Any(k=>k.EndsWith("."+field,StringComparison.Ordinal));
        internal int Value(string store,string field,int fallback)=>store!=null&&Individual.TryGetValue("merchant."+store+"."+field,out int n)?n:fallback;
        internal static bool Direct(string key,out int min,out int max)
        {
            min=25;max=300;
            var match=Regex.Match(key,@"\Amerchant\.([a-z0-9_]+(?:/[a-z0-9_]+)*)\.(buy|sell|currency|demand|restock)\z",RegexOptions.CultureInvariant);
            if(!match.Success||key.Length>160)return false;
            if(match.Groups[2].Value=="restock"){min=1;max=1440;} else if(match.Groups[2].Value=="currency")max=int.MaxValue; else if(match.Groups[2].Value=="demand")max=1000;
            return true;
        }
        internal readonly int BuyPercent, SellPercent, RestockPercent, CurrencyPercent, DemandPercent;
        private EconomySettings(int buy, int sell, int restock, int currency, int demand) { BuyPercent=buy; SellPercent=sell; RestockPercent=restock; CurrencyPercent=currency; DemandPercent=demand; }
        internal static EconomySettings Read(Stream stream)
        {
            if(stream.Length>65536) throw new InvalidDataException("Economy profile too large.");
            var fields=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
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
                    if(pos<1 || !int.TryParse(line.Substring(pos+1).Trim(),NumberStyles.None,CultureInfo.InvariantCulture,out value))
                        throw new InvalidDataException("Invalid economy percentage: "+line);
                    var key=line.Substring(0,pos).Trim();
                    bool individual=Direct(key,out int min,out int max); if(key=="merchantCurrencyPercent")max=int.MaxValue; else if(key=="merchantDemandPercent")max=1000;
                    if(value<min||value>max)throw new InvalidDataException("Economy setting out of range: "+key);
                    if((!individual && key!="buyPricePercent" && key!="sellPricePercent" && key!="restockIntervalPercent" && key!="merchantCurrencyPercent" && key!="merchantDemandPercent") || fields.ContainsKey(key))
                        throw new InvalidDataException("Unknown or duplicate economy setting: "+key);
                    fields.Add(key,value);
                }
            }
            if(!schema) throw new InvalidDataException("Missing economy schema.");
            int buy,sell,restock,currency,demand;
            var result=new EconomySettings(fields.TryGetValue("buyPricePercent",out buy)?buy:100,fields.TryGetValue("sellPricePercent",out sell)?sell:100,fields.TryGetValue("restockIntervalPercent",out restock)?restock:100,fields.TryGetValue("merchantCurrencyPercent",out currency)?currency:100,fields.TryGetValue("merchantDemandPercent",out demand)?demand:100);
            foreach(var pair in fields)if(Direct(pair.Key,out _,out _))result.Individual.Add(pair.Key,pair.Value);
            return result;
        }
    }
}
