using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using HarmonyLib;
using BepInEx;
using BepInEx.NET.Common;

namespace UnderrailBalance.Plugin
{
    [BepInPlugin("underrailbalance.crafting","Underrail Balance: Crafting","0.4.0")]
    public sealed class CraftingPlugin : BasePlugin
    {
        private static CraftingSettings settings;
        private static FieldInfo requirements;
        private static readonly HashSet<Type> FirearmRecipes=new HashSet<Type>();
        [ThreadStatic] private static bool qualityScope;
        public override void Load()
        {
            MethodInfo recipe=null,quality=null;
            try
            {
                var path=Path.Combine(Paths.ConfigPath,"underrailbalance.crafting.cfg");
                if(!File.Exists(path)) return;
                using(var stream=File.OpenRead(path)) settings=CraftingSettings.Read(stream);
                if(!settings.Enabled) return;
                var module=SteamBuild.Resolve(Paths.ExecutablePath).GetDamage.Module;
                recipe=Map(module,0x060097d2,"0232b5bdb256d2366484995aa3803ceb4452f85a26c0813065a98b2e588d6164","cwp","a");
                SteamBuild.Verify(module,0x060097df,"d95562c17a24b91efc0a4c3e3491dbc375e08bbd97793fa1c8071631f97fbd93");
                SteamBuild.Verify(module,0x060097b2,"adf2f3916221af205848f1689d4a02dbcb468ecb8256c435c05ba16d3827e54a");
                requirements=module.Assembly.GetType("cfe",true).GetField("b");
                var args=recipe.GetParameters();
                if(recipe.IsStatic || recipe.ReturnType.FullName!="cfe" || args.Length!=2 || args[0].ParameterType.FullName!="efk" ||
                    args[1].ParameterType!=typeof(Dictionary<,>).MakeGenericType(typeof(string),module.Assembly.GetType("coh",true)) ||
                    requirements.FieldType!=typeof(Dictionary<string,int>))
                    throw new InvalidDataException("Unexpected crafting result mapping.");
                if(settings.FirearmQualityPercent!=100)
                {
                    quality=Map(module,0x060097d6,"91a1a4ea21b9b2d9ac9386d240a6e60e367c4af2a2d749daee50c863ae2ed492","cwp","a");
                    SteamBuild.Verify(module,0x060097d7,"cb30e5ea9e4d7f58426a16eba0654902b1573e9bdbd8d9f7533387265dff7da2");
                    if(!quality.IsStatic || quality.ReturnType!=typeof(double) || quality.GetParameters().Length!=1 ||
                        quality.GetParameters()[0].ParameterType.FullName!="fv") throw new InvalidDataException("Unexpected quality mapping.");
                    foreach(var name in new[]{"ezh","d81","dp","coo"})
                    {
                        var type=module.Assembly.GetType(name,true);
                        if(!recipe.DeclaringType.IsAssignableFrom(type))throw new InvalidDataException("Unexpected recipe type.");
                        FirearmRecipes.Add(type);
                    }
                    HarmonyInstance.Patch(quality,postfix:Hook("Quality"));
                }
                HarmonyInstance.Patch(recipe,prefix:Hook("Begin"),postfix:Hook("Result"),finalizer:Hook("End"));
                CraftingMaterialPatch.Install(HarmonyInstance,module,settings.MaterialPercent,settings.Direct);
                Log.LogInfo("Crafting patch installed. Skill "+settings.SkillPercent+"%; firearm quality effect "+settings.FirearmQualityPercent+"%; consumable material "+settings.MaterialPercent+"%.");
            }
            catch(Exception error)
            {
                CraftingMaterialPatch.Uninstall(HarmonyInstance);
                if(recipe!=null) HarmonyInstance.Unpatch(recipe,HarmonyPatchType.All,HarmonyInstance.Id);
                if(quality!=null) HarmonyInstance.Unpatch(quality,HarmonyPatchType.All,HarmonyInstance.Id);
                FirearmRecipes.Clear();
                Log.LogError("Crafting patch not enabled: "+error);
            }
        }
        private static HarmonyMethod Hook(string name)=>new HarmonyMethod(typeof(CraftingPlugin).GetMethod(name,BindingFlags.Static|BindingFlags.NonPublic));
        private static MethodInfo Map(Module module,int token,string hash,string type,string name)
        {
            var method=SteamBuild.Verify(module,token,hash) as MethodInfo;
            if(method==null || method.DeclaringType.FullName!=type || method.Name!=name)
                throw new InvalidDataException("Unexpected crafting mapping.");
            return method;
        }
        private static void Begin(object __instance,object __0,out bool __state)
        {
            __state=qualityScope;
            qualityScope=__0!=null && FirearmRecipes.Contains(__instance.GetType());
        }
        private static void Result(object __instance,object __0,object __result)
        {
            if(__0==null || __result==null) return;
            var table=(Dictionary<string,int>)requirements.GetValue(__result);
            if(table==null) return;
            foreach(var key in new List<string>(table.Keys))
                if(CraftingSettings.IsCraftingSkill(key)) table[key]=settings.Direct.TryGetValue("recipe."+__instance.GetType().Name+".skill."+key,out var exact)?exact:CraftingSettings.ScaleRequirement(table[key],settings.SkillPercent);
        }
        private static void End(bool __state) { qualityScope=__state; }
        private static void Quality(ref double __result)
        {
            if(qualityScope) __result=Math.Max(0.2,__result*settings.FirearmQualityPercent/100.0);
        }
    }
}
