#if !NET10_0_OR_GREATER
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace UnderrailBalance.Plugin
{
    // The local catalog is generated with all balance profiles disabled. Do
    // not ship game assets, guess missing baselines, or alter saved definitions.
    internal static class CraftedDamageReferences
    {
        private const string Build="c76248ff1082ce852fbcec25349cd2e15a80696bcee3f1b7e1d74bb19daa8a7c";
        internal static void Bind(Dictionary<string,PistolSettings> rules,string path)
        {
            var keys=rules.Where(p=>p.Value.AbsoluteDamage&&(p.Key.StartsWith("variant:",StringComparison.Ordinal)||p.Key.StartsWith("crafted:",StringComparison.Ordinal))).Select(p=>p.Key).ToArray();
            if(keys.Length==0)return;
            if(!File.Exists(path)||new FileInfo(path).Length>524288)throw new InvalidDataException("Original weapon catalog required for scaled damage. Back up profiles and regenerate the original catalog.");
            var root=new JavaScriptSerializer{MaxJsonLength=524288}.DeserializeObject(File.ReadAllText(path)) as Dictionary<string,object>;
            if(root==null||!Equals(root["ok"],true)||!Equals(root["suite"],"catalog")||!string.Equals(root["build"] as string,Build,StringComparison.OrdinalIgnoreCase)||!(root["results"] is object[] rows))throw new InvalidDataException("Invalid original weapon catalog.");
            var references=new Dictionary<string,Tuple<int,int>>(StringComparer.Ordinal);
            foreach(var row in rows.OfType<Dictionary<string,object>>())
            {
                var model=row["model"] as string;
                if(model==null)continue;
                var subtype=row["subtype"] as string;
                string key=model=="additional"?CraftedSelector.Key(subtype,row["visual"] as string):"variant:"+model+"@"+subtype;
                if(key==null||!keys.Contains(key)||references.ContainsKey(key))continue;
                var match=Regex.Match(row["damage"] as string??"",@"^(\d+)-(\d+) [^|]+$");
                if(!match.Success)continue;
                int lo,hi;
                if(!int.TryParse(match.Groups[1].Value,out lo)||!int.TryParse(match.Groups[2].Value,out hi)||hi<lo)continue;
                references.Add(key,Tuple.Create(lo,hi));
            }
            foreach(string key in keys)
            {
                if(!references.TryGetValue(key,out var reference))throw new InvalidDataException("Original damage reference missing for "+key);
                rules[key]=rules[key].WithReference(reference.Item1,reference.Item2);
            }
        }
    }
}
#endif
