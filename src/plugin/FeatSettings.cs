using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace UnderrailBalance.Plugin
{
    internal sealed class FeatSettings
    {
        internal readonly Dictionary<string,int> Values=new Dictionary<string,int>(StringComparer.Ordinal);
        private static readonly Dictionary<string,int[]> Limits=new Dictionary<string,int[]>(StringComparer.Ordinal)
        {
            {"ripperDexterity",new[]{3,18}},{"ripperWill",new[]{3,18}},{"ripperSkill",new[]{0,160}},
            {"shieldArmStrength",new[]{3,18}},{"expertiseDamageCap",new[]{0,40}}
        };
        internal int Get(string key,int fallback)=>Values.TryGetValue(key,out var value)?value:fallback;
        internal bool Has(string key)=>Values.ContainsKey(key);
        internal static FeatSettings Read(Stream stream)
        {
            if(stream.Length>32768)throw new InvalidDataException("Feat profile too large.");
            var profile=new FeatSettings();
            bool schema=false;
            using(var reader=new StreamReader(stream))
            {
                string line;
                while((line=reader.ReadLine())!=null)
                {
                    line=line.Trim();
                    if(line.Length==0 || line[0]=='#')continue;
                    if(!schema)
                    {
                        if(line!="schemaVersion=1")throw new InvalidDataException("Expected feat schemaVersion=1.");
                        schema=true;continue;
                    }
                    int pos=line.IndexOf('='),value;
                    if(pos<1 || !int.TryParse(line.Substring(pos+1).Trim(),NumberStyles.None,CultureInfo.InvariantCulture,out value))
                        throw new InvalidDataException("Expected integer feat setting.");
                    string key=line.Substring(0,pos).Trim();
                    int min,max; if(Limits.TryGetValue(key,out var limit)){min=limit[0];max=limit[1];}else if(!DirectRules.Feat(key,out min,out max))throw new InvalidDataException("Unknown feat setting: "+key);
                    if(profile.Has(key) || value<min || value>max)
                        throw new InvalidDataException("Invalid or duplicate feat setting: "+line);
                    profile.Values.Add(key,value);
                }
            }
            if(!schema)throw new InvalidDataException("Missing feat schema.");
            return profile;
        }
    }
}
