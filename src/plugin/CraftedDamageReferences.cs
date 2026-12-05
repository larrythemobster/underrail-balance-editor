#if !NET10_0_OR_GREATER
using System;
using System.Collections.Generic;
using System.IO;
using System.Globalization;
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
        internal static Dictionary<string,CraftedStatReference> ReadStats(Dictionary<string,PistolSettings> rules,string path)
        {
            var result=new Dictionary<string,CraftedStatReference>(StringComparer.Ordinal);
            var keys=new HashSet<string>(FirearmRules.Variants(),StringComparer.Ordinal);
            // Older profiles may exist before a local reference catalog is generated.
            if(!rules.Values.Any(r=>r.HasAbsoluteStats||r.AbsoluteDamage))return result;
            var rows=ReadRows(path);
            foreach(var row in rows.OfType<Dictionary<string,object>>())
            {
                if(!row.TryGetValue("model",out var model)||!row.TryGetValue("subtype",out var subtype))continue;
                bool expanded=Equals(subtype,"Crossbow")||Array.IndexOf(FirearmRules.Families["energy"],subtype as string)>=0||Array.IndexOf(FirearmRules.Families["shotgun"],subtype as string)>=0;
                                string key=model==null?NamedSelector.Key(row["id"] as string,row["visual"] as string):
                    Equals(model,"additional")&&expanded?CraftedSelector.Key((string)subtype,row["visual"] as string):"variant:"+model+"@"+subtype;
                if(key==null||(!keys.Contains(key)&&!key.StartsWith("crafted:",StringComparison.Ordinal)&&!NamedSelector.Valid(key))||result.ContainsKey(key))continue;
                var bounds=Regex.Match(row["damage"] as string??"",@"^(\d+)-(\d+) [^|]+$");
                int? low=null,high=null;
                if(bounds.Success&&int.TryParse(bounds.Groups[1].Value,out int lo)&&int.TryParse(bounds.Groups[2].Value,out int hi)&&hi>=lo){low=lo;high=hi;}
                result.Add(key,new CraftedStatReference(Integer(row,"ap"),Number(row,"crit"),Number(row,"critBonus"),Number(row,"precision"),Number(row,"burst"),Integer(row,"rounds"),Number(row,"reload"),low,high));
            }
            return result;
        }
        private static double? Number(Dictionary<string,object> row,string key)
        {
            if(!row.TryGetValue(key,out var value)||value==null)return null;
            if(!double.TryParse(Convert.ToString(value,CultureInfo.InvariantCulture),NumberStyles.Float,CultureInfo.InvariantCulture,out var n)||double.IsNaN(n)||double.IsInfinity(n)||Math.Abs(n)>10000)return null;
            return n;
        }
        private static int? Integer(Dictionary<string,object> row,string key)
        {
            var n=Number(row,key);
            return n.HasValue&&n.Value>=0&&n.Value==Math.Truncate(n.Value)?(int?)n.Value:null;
        }
        private static object[] ReadRows(string path)
        {
            if(!File.Exists(path)||new FileInfo(path).Length>524288)throw new InvalidDataException("Original weapon catalog required for scaled damage. Back up profiles and regenerate the original catalog.");
            var root=new JavaScriptSerializer{MaxJsonLength=524288}.DeserializeObject(File.ReadAllText(path)) as Dictionary<string,object>;
            if(root==null||!Equals(root["ok"],true)||!Equals(root["suite"],"catalog")||!string.Equals(root["build"] as string,Build,StringComparison.OrdinalIgnoreCase)||!(root["results"] is object[] rows))throw new InvalidDataException("Invalid original weapon catalog.");
            return rows;
        }
        internal static void Bind(Dictionary<string,PistolSettings> rules,string path)
        {
            var keys=rules.Where(p=>p.Value.AbsoluteDamage&&(p.Key.StartsWith("variant:",StringComparison.Ordinal)||p.Key.StartsWith("crafted:",StringComparison.Ordinal))).Select(p=>p.Key).ToArray();
            if(keys.Length==0)return;
            var rows=ReadRows(path);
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
