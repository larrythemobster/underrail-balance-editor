using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace UnderrailBalance.Plugin
{
    internal static class ZoneSettings
    {
        internal const string FileName="underrailbalance.zones.cfg";
        internal const int MaximumBytes=65536;
        internal static readonly string[] Levels={"Uncontrolled","PartiallyControlled","Controlled"};

        internal static bool IsKey(string key)
        {
            if(!key.StartsWith("zone.",StringComparison.Ordinal)||key.Length<=5||key.Length>69)return false;
            for(int i=5;i<key.Length;i++)
            {
                char c=key[i];
                if(!(c>='a'&&c<='z'||c>='0'&&c<='9'||c=='-'||c=='_'))return false;
            }
            return true;
        }

        internal static Dictionary<string,int> Read(Stream stream)
        {
            if(stream.Length>MaximumBytes)throw new InvalidDataException("Zone profile exceeds 64 KiB.");
            var result=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
            using(var reader=new StreamReader(stream,new UTF8Encoding(false,true)))
            {
                bool version=false;
                string raw;
                while((raw=reader.ReadLine())!=null)
                {
                    string line=raw.Trim();
                    if(line.Length==0||line[0]=='#')continue;
                    if(!version&&line=="schemaVersion=1"){version=true;continue;}
                    int pos=line.IndexOf('=');
                    if(!version||pos<0)throw new InvalidDataException("Expected zone schemaVersion=1 and area settings.");
                    string key=line.Substring(0,pos).Trim(),value=line.Substring(pos+1).Trim();
                    if(!IsKey(key)||value.Length!=1||value[0]<'0'||value[0]-'0'>=Levels.Length||result.ContainsKey(key.Substring(5)))
                        throw new InvalidDataException("Invalid or duplicate zone setting: "+key);
                    result.Add(key.Substring(5),value[0]-'0');
                }
                if(!version)throw new InvalidDataException("Missing zone profile version.");
            }
            return result;
        }
    }
}
