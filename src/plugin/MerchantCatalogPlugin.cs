using System;
using System.IO;
using System.Reflection;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;
using BepInEx;
using BepInEx.NET.Common;
using HarmonyLib;
namespace UnderrailBalance.Plugin
{
    [BepInPlugin("underrailbalance.merchantcatalog","Underrail Balance: Merchant Catalog","0.1.0")]
    public sealed class MerchantCatalogPlugin:BasePlugin
    {
        private static MerchantCatalogPlugin pending;
        private MethodInfo update;
        private Module module;
        private string destination;
        public override void Load()
        {
            destination=Path.Combine(Paths.ConfigPath,"underrailbalance.merchant-catalog-v2.json");
            if(File.Exists(destination))return;
            try
            {
                module=SteamBuild.Resolve(Paths.ExecutablePath).GetDamage.Module;
                update=SteamBuild.Verify(module,0x060001B2,"6b0c360374598ac7e90fcc43850e7b763348943b3f12ca7179e08efbcbd47044") as MethodInfo;
                if(update==null||update.DeclaringType.FullName!="tb"||update.Name!="Update"||update.IsStatic||update.ReturnType!=typeof(void)||update.GetParameters().Length!=1)throw new InvalidDataException("Unexpected startup mapping.");
                pending=this;HarmonyInstance.Patch(update,postfix:new HarmonyMethod(typeof(MerchantCatalogPlugin).GetMethod(nameof(Ready),BindingFlags.Static|BindingFlags.NonPublic)));
            }catch(Exception e){pending=null;if(update!=null)HarmonyInstance.Unpatch(update,HarmonyPatchType.Postfix,HarmonyInstance.Id);Log.LogError("Merchant catalog unavailable: "+e);}
        }
        private static void Ready()
        {
            var plugin=pending;if(plugin==null)return;pending=null;
            try{plugin.Write();}
            catch(Exception e){plugin.Log.LogError("Merchant catalog unavailable: "+e);}
            finally{plugin.HarmonyInstance.Unpatch(plugin.update,HarmonyPatchType.Postfix,plugin.HarmonyInstance.Id);}
        }
        private void Write()
        {
            var load=SteamBuild.Verify(module,0x060029DC,"8ae6cee5278f8b43fa731f3d4fba9c913781cce02249b1a8061f71805b6b0b28") as MethodInfo;
            var type=module.Assembly.GetType("p9",true);
            var interval=type.GetFields(BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.DeclaredOnly).Single(f=>f.FieldType==typeof(int?));
            if(interval==null||interval.FieldType!=typeof(int?))throw new InvalidDataException("Unexpected native restock field.");
            var root=Path.Combine(Path.GetDirectoryName(Paths.ExecutablePath),"data","rules","stores");
            var rows=new List<object>();
            foreach(var file in Directory.GetFiles(root,"*.store",SearchOption.AllDirectories))
            {
                string id=file.Substring(root.Length+1);id=id.Substring(0,id.Length-6).ToLowerInvariant();string key=id.Replace('\\','/');
                if(!EconomySettings.Direct("merchant."+key+".buy",out _,out _))throw new InvalidDataException("Invalid store path.");
                var store=load.Invoke(null,new object[]{id});
                if(store==null)throw new InvalidDataException("Unable to load store "+id);
                rows.Add(new {id=key,restock=interval.GetValue(store)});
            }
            if(rows.Count==0)throw new InvalidDataException("No installed stores found.");
            var tmp=destination+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{File.WriteAllText(tmp,new JavaScriptSerializer().Serialize(new {ok=true,build="c76248ff1082ce852fbcec25349cd2e15a80696bcee3f1b7e1d74bb19daa8a7c",results=rows}),new UTF8Encoding(false));File.Move(tmp,destination);}
            finally{if(File.Exists(tmp))File.Delete(tmp);}
            Log.LogInfo("Prepared "+rows.Count+" native merchant stores.");
        }
    }
}
