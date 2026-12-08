using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using BepInEx;
using BepInEx.NET.Common;
using HarmonyLib;

namespace UnderrailBalance.Plugin
{
    [BepInPlugin("underrailbalance.balancecatalog","Underrail Balance: Weapon, Crafting and Feat Catalogs","0.2.0")]
    public sealed class BalanceCatalogPlugin:BasePlugin
    {
        private static BalanceCatalogPlugin pending;
        private Module game;
        private MethodInfo update,readiness;
        private int ticks;
        private string weaponPath,balancePath;
        private const string Build="c76248ff1082ce852fbcec25349cd2e15a80696bcee3f1b7e1d74bb19daa8a7c";
        private static readonly string[] Profiles={"firearms","melee","pistol","weapon","crafting","feats","progression","items","economy","loot","psi","gameplay"};
        private static bool OriginalProfiles(string root)
        {
            foreach(string name in Profiles)
            {
                string path=Path.Combine(root,"underrailbalance."+name+".cfg");
                if(!File.Exists(path))continue;
                if(new FileInfo(path).Length>131072)return false;
                foreach(string line in File.ReadLines(path))
                {
                    var s=line.Trim();
                    if(s.Length==0||s.StartsWith("#",StringComparison.Ordinal)||s=="schemaVersion=1"||s=="schemaVersion=2")continue;
                    return false;
                }
            }
            return true;
        }
        public override void Load()
        {
            weaponPath=Path.Combine(Paths.ConfigPath,"underrailbalance.weapon-catalog.json");
            balancePath=Path.Combine(Paths.ConfigPath,"underrailbalance.balance-catalog.json");

            try
            {
                bool upgrade=File.Exists(weaponPath)&&KnifeCatalogMigration.NeedsUpgrade(weaponPath);
                if(!upgrade&&File.Exists(weaponPath)&&File.Exists(balancePath))return;
                if(!upgrade&&!OriginalProfiles(Paths.ConfigPath))
                {
                    Log.LogWarning("Original catalogs are missing. Back up and reset balance settings before generating references.");
                    return;
                }
                game=SteamBuild.Resolve(Paths.ExecutablePath).GetDamage.Module;
                update=SteamBuild.Verify(game,0x060001B2,"6b0c360374598ac7e90fcc43850e7b763348943b3f12ca7179e08efbcbd47044") as MethodInfo;
                if(update==null||update.DeclaringType.FullName!="tb"||update.Name!="Update"||update.IsStatic||update.ReturnType!=typeof(void)||update.GetParameters().Length!=1||update.GetParameters()[0].ParameterType.FullName!="Microsoft.Xna.Framework.GameTime")throw new InvalidDataException("Unexpected startup mapping.");
                readiness=game.Assembly.GetType("cq4",true).GetMethod("c",BindingFlags.Static|BindingFlags.Public,null,Type.EmptyTypes,null);
                if(readiness==null||readiness.ReturnType!=typeof(string))throw new InvalidDataException("Unexpected tooltip readiness method.");
                pending=this;HarmonyInstance.Patch(update,postfix:new HarmonyMethod(typeof(BalanceCatalogPlugin).GetMethod(nameof(Ready),BindingFlags.Static|BindingFlags.NonPublic)));
            }catch(Exception e){pending=null;if(update!=null)HarmonyInstance.Unpatch(update,HarmonyPatchType.Postfix,HarmonyInstance.Id);Log.LogError("Original catalogs unavailable: "+e);}
        }
        private static void Ready()
        {
            var plugin=pending;if(plugin==null)return;
            if(++plugin.ticks%60!=0)return;
            try{plugin.readiness.Invoke(null,null);}
            catch(Exception error){if(plugin.ticks<3600)return;pending=null;plugin.HarmonyInstance.Unpatch(plugin.update,HarmonyPatchType.Postfix,plugin.HarmonyInstance.Id);plugin.Log.LogError("Original catalog startup timed out: "+error.GetBaseException());return;}
            pending=null;
            try{plugin.Generate();}
            catch(Exception e){plugin.Log.LogError("Original catalogs unavailable: "+e);}
            finally{plugin.HarmonyInstance.Unpatch(plugin.update,HarmonyPatchType.Postfix,plugin.HarmonyInstance.Id);}
        }
        private void Generate()
        {

            var source=new NativeBalanceCatalog(game,Paths.ExecutablePath);
            if(File.Exists(weaponPath)&&KnifeCatalogMigration.NeedsUpgrade(weaponPath))
                Log.LogInfo("Migrated original weapon catalog: "+KnifeCatalogMigration.Apply(weaponPath,source.KnifeRows())+" knife references added.");
            if(!OriginalProfiles(Paths.ConfigPath))return;
            if(!File.Exists(weaponPath))Write(weaponPath,source.WeaponCatalog(),"catalog","results",null);
            if(!File.Exists(balancePath))Write(balancePath,source.BalanceCatalog(),"balance-catalog","feats","recipes");
        }
        private void Write(string path,string json,string suite,string first,string second)
        {
            var data=new JavaScriptSerializer{MaxJsonLength=1048576}.DeserializeObject(json) as Dictionary<string,object>;
            if(data==null||!Equals(data["ok"],true)||!Equals(data["build"],Build)||!Equals(data["suite"],suite)||!(data[first] is object[] rows)||rows.Length==0||
                (second!=null&&(!(data[second] is object[] other)||other.Length==0||!(data["errors"] is object[] errors)||errors.Length!=0)))
                throw new InvalidDataException("Incomplete original "+suite+" reference.");
            var temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{File.WriteAllText(temp,json,new UTF8Encoding(false));File.Move(temp,path);}
            finally{if(File.Exists(temp))File.Delete(temp);}
            Log.LogInfo("Prepared original "+suite+" reference ("+rows.Length+" records).");
        }
    }
}
