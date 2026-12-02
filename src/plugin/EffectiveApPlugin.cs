using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.NET.Common;
using HarmonyLib;

namespace UnderrailBalance.Plugin
{
    [BepInPlugin("underrailbalance.effectiveap","Underrail Balance: Effective weapon AP tooltip","0.1.0")]
    public sealed class EffectiveApPlugin:BasePlugin
    {
        private static MethodInfo current,ap,line;
        private static PropertyInfo offense;
        private static FieldInfo lines,color;
        private static BepInEx.Logging.ManualLogSource logger;
        private static bool warned;
        public override void Load()
        {
            MethodInfo original=null;
            try
            {
                logger=Log;
                Install(HarmonyInstance,SteamBuild.Resolve(Paths.ExecutablePath).GetDamage.Module,out original);
                Log.LogInfo("Effective AP tooltip enabled for the currently selected weapon.");
            }
            catch(Exception e)
            {
                if(original!=null)HarmonyInstance.Unpatch(original,HarmonyPatchType.All,HarmonyInstance.Id);
                Log.LogError("Effective AP tooltip not enabled: "+e);
            }
        }
        internal static void Install(Harmony harmony,Module module,out MethodInfo original)
        {
            original=null;
            var a=module.Assembly;
            var target=SteamBuild.Verify(module,0x0600BEF2,"be029b6012a5dd66323e7d15c8a04001554976be4cbf4089e09c6890138abc01") as MethodInfo;
            ap=SteamBuild.Verify(module,0x06009CB1,"eba0a4450e4fc07dd013c97560170509b89da1bde7ff52674f3045577686149d") as MethodInfo;
            current=a.GetType("dcu",true).GetMethod("u",Type.EmptyTypes);
            offense=a.GetType("efk",true).GetProperty("Offense");
            lines=a.GetType("ecs",true).GetField("a");
            color=a.GetType("cq4",true).GetField("e",BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic);
            line=a.GetType("cq4",true).GetMethod("a",new[]{typeof(string),color.FieldType,typeof(string)});
            if(target==null||!target.IsStatic||target.DeclaringType.FullName!="cq4"||target.Name!="g"||target.ReturnType!=typeof(void)||
                !target.GetParameters().Select(p=>p.ParameterType.FullName).SequenceEqual(new[]{"ecs","coh","efk"})||
                ap==null||ap.ReturnType!=typeof(int)||current==null||current.ReturnType.FullName!="cd1"||offense==null||offense.PropertyType!=ap.DeclaringType||
                lines==null||!typeof(IList).IsAssignableFrom(lines.FieldType)||line==null||line.ReturnType.FullName!="dl6")
                throw new InvalidDataException("Unexpected effective AP tooltip mapping.");
            original=target;
            harmony.Patch(target,postfix:new HarmonyMethod(typeof(EffectiveApPlugin).GetMethod(nameof(Append),BindingFlags.Static|BindingFlags.NonPublic)));
        }
        internal static int? Effective(object weapon,object actor)
        {
            if(actor==null||weapon==null||!current.ReturnType.IsInstanceOfType(weapon))return null;
            var value=offense.GetValue(actor,null);
            if(value==null||!ReferenceEquals(current.Invoke(value,null),weapon))return null;
            return (int)ap.Invoke(value,null);
        }
        private static void Append(object __0,object __1,object __2)
        {
            try
            {
                var effective=Effective(__1,__2);
                if(effective.HasValue)
                    ((IList)lines.GetValue(__0)).Add(line.Invoke(null,new[]{(object)("Effective action points (selected weapon): "+effective.Value+" AP"),color.GetValue(null),null}));
            }
            catch(Exception e)
            {
                if(!warned){warned=true;logger?.LogWarning("Effective AP tooltip unavailable: "+e.Message);}
            }
        }
    }
}
