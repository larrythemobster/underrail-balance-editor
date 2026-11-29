using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace UnderrailBalance.Plugin
{
    internal static class FishingSettings
    {
        internal const string FileName="underrailbalance.gameplay.cfg";
        internal static readonly ProgressionSettings.Rule[] Rules={
            new ProgressionSettings.Rule("fishingWaitSeconds","Time between bite checks",5,1,30,"Average seconds between checks. A bite is not guaranteed."),
            new ProgressionSettings.Rule("fishingReelSeconds","Time to reel in a fish",4,1,60,"Average seconds a fish remains on the line. Fish selection and catch conditions are unchanged.")
        };
        internal static Dictionary<string,int> Read(Stream stream)
        {
            if(stream.Length>2048)throw new InvalidDataException("Gameplay settings are too large.");
            var result=new Dictionary<string,int>(StringComparer.Ordinal);
            bool schema=false;
            using(var reader=new StreamReader(stream))
            {
                string line;
                while((line=reader.ReadLine())!=null)
                {
                    line=line.Trim();
                    if(line.Length==0||line[0]=='#')continue;
                    if(!schema){if(line!="schemaVersion=1")throw new InvalidDataException("Invalid gameplay settings version.");schema=true;continue;}
                    int split=line.IndexOf('=');
                    if(split<1)throw new InvalidDataException("Invalid gameplay setting.");
                    var key=line.Substring(0,split).Trim();
                    var rule=Array.Find(Rules,r=>r.Key==key);
                    int value;
                    if(rule==null||!int.TryParse(line.Substring(split+1).Trim(),NumberStyles.None,CultureInfo.InvariantCulture,out value)||value<rule.Min||value>rule.Max||result.ContainsKey(key))
                        throw new InvalidDataException("Invalid or duplicate gameplay setting: "+key);
                    result.Add(key,value);
                }
            }
            if(!schema)throw new InvalidDataException("Missing gameplay settings version.");
            return result;
        }
    }
}
