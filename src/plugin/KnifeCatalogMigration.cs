using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace UnderrailBalance.Plugin
{
    // Only append missing, verified detached knife reference rows. Preserve every old row,
    // all settings and saved games. Never overwrite an invalid or concurrently changed catalog.
    internal static class KnifeCatalogMigration
    {
        private const string Build="c76248ff1082ce852fbcec25349cd2e15a80696bcee3f1b7e1d74bb19daa8a7c";
        private const int Limit=524288;
        private static readonly HashSet<string> Expected=new HashSet<string>(
            from subtype in new[]{"Knife","Dagger","SerratedKnife"}
            from metal in Enumerable.Range(1,4)
            from suffix in new[]{"",".m0",".m1"}
            select CraftedSelector.Key(subtype,"knife."+metal+"."+(subtype=="Knife"?1:subtype=="Dagger"?2:3)+suffix),StringComparer.Ordinal);
        private static JavaScriptSerializer Serializer()=>new JavaScriptSerializer{MaxJsonLength=Limit};
        private static Dictionary<string,object> Read(string json)
        {
            var root=Serializer().DeserializeObject(json) as Dictionary<string,object>;
            if(root==null||!root.ContainsKey("ok")||!Equals(root["ok"],true)||!root.ContainsKey("suite")||!Equals(root["suite"],"catalog")||
                !root.ContainsKey("build")||!Equals(root["build"],Build)||!root.ContainsKey("results")||!(root["results"] is object[]))
                throw new InvalidDataException("Invalid original weapon catalog; migration refused.");
            return root;
        }
        private static string Key(object item)
        {
            var row=item as Dictionary<string,object>;
            if(row==null||!row.TryGetValue("model",out var model)||!Equals(model,"additional")||
                !row.TryGetValue("subtype",out var subtype)||!row.TryGetValue("visual",out var visual))return null;
            return CraftedSelector.Key(subtype as string,visual as string);
        }
        private static string ReadFile(string path)
        {
            if(new FileInfo(path).Length>Limit||(File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)
                throw new InvalidDataException("Unsafe weapon catalog.");
            return File.ReadAllText(path);
        }
        internal static bool NeedsUpgrade(string path)
        {
            var root=Read(ReadFile(path));
            return !Expected.IsSubsetOf(((object[])root["results"]).Select(Key));
        }
        internal static int Apply(string path,object[] fresh)
        {
            string original=ReadFile(path);
            var root=Read(original);
            var rows=(object[])root["results"];
            var generated=(object[])Serializer().DeserializeObject(Serializer().Serialize(fresh));
            var keys=new HashSet<string>(generated.Select(Key),StringComparer.Ordinal);
            if(generated.Length!=Expected.Count||!keys.SetEquals(Expected))throw new InvalidDataException("Incomplete knife reference set.");
            var present=new HashSet<string>(rows.Select(Key),StringComparer.Ordinal);
            var additions=generated.Where(r=>!present.Contains(Key(r))).ToArray();
            if(additions.Length==0)return 0;
            root["results"]=rows.Concat(additions).ToArray();
            string json=Serializer().Serialize(root);
            if(Encoding.UTF8.GetByteCount(json)>Limit)throw new InvalidDataException("Migrated weapon catalog exceeds size limit.");
            string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            string backup=path+".pre-knife-"+Guid.NewGuid().ToString("N")+".bak";
            try
            {
                File.WriteAllText(temp,json,new UTF8Encoding(false));
                if(ReadFile(path)!=original)throw new IOException("Weapon catalog changed during migration.");
                File.Replace(temp,path,backup);
            }
            finally{if(File.Exists(temp))File.Delete(temp);}
            return additions.Length;
        }
    }
}
