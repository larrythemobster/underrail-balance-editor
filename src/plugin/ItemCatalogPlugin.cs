using System;
using System.IO;
using System.Reflection;
using System.Text;
using BepInEx;
using BepInEx.NET.Common;
using HarmonyLib;

namespace UnderrailBalance.Plugin
{
    [BepInPlugin("underrailbalance.itemcatalog", "Underrail Balance: Item Catalog", "0.1.0")]
    public sealed class ItemCatalogPlugin : BasePlugin
    {
        private static ItemCatalogPlugin pending;
        private Module game;
        private MethodInfo update;
        private string destination;

        public override void Load()
        {
            destination = Path.Combine(Paths.ConfigPath, NativeItemCatalog.FileName);
            if (CurrentCatalog()) return;
            try
            {
                game = SteamBuild.Resolve(Paths.ExecutablePath).GetDamage.Module;
                update = SteamBuild.Verify(game, 0x060001B2, "6b0c360374598ac7e90fcc43850e7b763348943b3f12ca7179e08efbcbd47044") as MethodInfo;
                if (update == null || update.IsStatic || update.DeclaringType.FullName != "tb" || update.Name != "Update" ||
                    update.ReturnType != typeof(void) || update.GetParameters().Length != 1 ||
                    update.GetParameters()[0].ParameterType.FullName != "Microsoft.Xna.Framework.GameTime")
                    throw new InvalidDataException("Unexpected game startup signature.");
                var callback = typeof(ItemCatalogPlugin).GetMethod(nameof(GameReady), BindingFlags.Static | BindingFlags.NonPublic);
                pending = this;
                HarmonyInstance.Patch(update, postfix: new HarmonyMethod(callback));
            }
            catch (Exception error)
            {
                pending = null;
                if (update != null) HarmonyInstance.Unpatch(update, HarmonyPatchType.Postfix, HarmonyInstance.Id);
                Log.LogError("Could not prepare the item list: " + error);
            }
        }

        private static void GameReady()
        {
            var plugin = pending;
            if (plugin == null) return;
            pending = null;
            try { plugin.WriteCatalog(); }
            catch (Exception error) { plugin.Log.LogError("Could not create the item list: " + error); }
            finally { plugin.HarmonyInstance.Unpatch(plugin.update, HarmonyPatchType.Postfix, plugin.HarmonyInstance.Id); }
        }

        private bool CurrentCatalog()
        {
            if(!File.Exists(destination))return false;
            try
            {
                var json=new System.Web.Script.Serialization.JavaScriptSerializer().DeserializeObject(File.ReadAllText(destination)) as System.Collections.Generic.Dictionary<string,object>;
                return json!=null&&json.TryGetValue("catalogVersion",out object version)&&version is int&&(int)version==3&&
                    json.TryGetValue("build",out object build)&&Equals(build,"c76248ff1082ce852fbcec25349cd2e15a80696bcee3f1b7e1d74bb19daa8a7c")&&
                    json.TryGetValue("ok",out object ok)&&Equals(ok,true);
            }
            catch{return false;}
        }
        private void WriteCatalog()
        {
            if (CurrentCatalog()) return;
            var catalog = NativeItemCatalog.Generate(game, Paths.ExecutablePath, out bool complete);
            if (!complete) throw new InvalidDataException("The installed item definitions did not produce a complete catalog.");
            var temporary = destination + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temporary, catalog, new UTF8Encoding(false));
                if(File.Exists(destination))File.Replace(temporary,destination,null);else File.Move(temporary,destination);
                Log.LogInfo("Created the local item catalog.");
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }
    }
}
