using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using System.Text;
using HarmonyLib;
using UnderrailBalance.Plugin;

namespace WeaponModFixture
{
    internal static class WorldAssemblyProbe
    {
        private static void Check(bool ok,string message){if(!ok)throw new InvalidOperationException(message);}
        internal static void Run()
        {
            var path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"underrail.exe");
            Assembly.LoadFrom(path);
            var module=SteamBuild.Resolve(path).GetDamage.Module;
            var harmony=new Harmony("underrailbalance.fixture.world");
            MethodInfo original=null;
            try
            {
                WorldContentPlugin.Install(harmony,module,out original);
                Check(Harmony.GetPatchInfo(original).Owners.Contains(harmony.Id),"Native selector hook missing");
                var type=module.Assembly.GetType("b58",true);
                var def=FormatterServices.GetUninitializedObject(type);
                var flags=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
                var id=type.GetField("a",flags);
                var category=type.GetField("b",flags);
                foreach(var row in new[]{
                    new[]{"frlstat","startds","testing"},
                    new[]{"dun_lup-a","startqf","testing"},
                    new[]{"ccs5_1","coreCity_sewers","testing"},
                    new[]{"dun_up_utilityTowerDom","dominating_frags","testing"},
                    new[]{"gc_gypsy","playerBuff_frags","testing"},
                    new[]{"xpbl_ww_jetEater","waterWays_frags","testing"},
                    new[]{"ccs4_dom","dominating_frags","dominating_frags"},
                    new[]{"frlstat","startqf","startqf"},
                    new[]{"unknown","startds","startds"}})
                {
                    id.SetValue(def,row[0]);category.SetValue(def,row[1]);
                    Check(WorldContentPlugin.Category(def,true)==row[2],"Wrong campaign category "+row[0]);
                    Check(WorldContentPlugin.Category(def,false)==row[1],"Save load category changed "+row[0]);
                    Check((string)category.GetValue(def)==row[1],"Native fragment category mutated");
                }
                foreach(int v in new[]{0,1})
                    Check(FishingSettings.Read(new MemoryStream(Encoding.UTF8.GetBytes("schemaVersion=1\nexpandedWorldContent="+v+"\n")))["expandedWorldContent"]==v,"World config invalid");
                bool rejected=false;
                try{FishingSettings.Read(new MemoryStream(Encoding.UTF8.GetBytes("schemaVersion=1\nexpandedWorldContent=2\n")));}catch(InvalidDataException){rejected=true;}
                Check(rejected,"Out of range world setting accepted");
            }
            finally{if(original!=null)harmony.Unpatch(original,HarmonyPatchType.All,harmony.Id);}
            Console.WriteLine("WorldAssemblyProbe passed");
        }
    }
}
