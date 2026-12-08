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
    [BepInPlugin("underrailbalance.effectiveap","Underrail Balance: Effective weapon attribute tooltip","0.2.0")]
    public sealed class EffectiveApPlugin:BasePlugin
    {
        private static MethodInfo current,ap,line,critical,baseCrit,energyWeapon,technicalBonus,hasFeat;
        private static PropertyInfo offense,definition,feats;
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
            critical=(MethodInfo)SteamBuild.Verify(module,0x06009c95,"6bf0e14a06f36af8ecfc7c5084a1d30e36701343296c565d1ce89fb0a8d8552f");
            baseCrit=(MethodInfo)SteamBuild.Verify(module,0x06008980,"0c72e7bc93e426cf463928eb59941b814c3d10152f5994523903be26c03165d7");
            energyWeapon=(MethodInfo)SteamBuild.Verify(module,0x06009d0b,"e9bb033f2da4d0717415f856607016e6bff0aad56892ee0da63a2e1c4617e498");
            technicalBonus=(MethodInfo)SteamBuild.Verify(module,0x06009e7f,"7357e4c6e05e622a64bbd7c60f9b9da86896039666f18a990b6dd381cf130f84");
            hasFeat=(MethodInfo)SteamBuild.Verify(module,0x0600aade,"1a26733dff8297eebc4f9e8344bb3a618322782597faa81544daaa8548d96162");
            definition=a.GetType("cd1",true).GetProperty("TypedDefinition");
            feats=a.GetType("efk",true).GetProperty("Feats");
            if(critical.DeclaringType.FullName!="dcu"||critical.ReturnType!=typeof(double)||baseCrit.DeclaringType.FullName!="bke"||
                energyWeapon.ReturnType!=typeof(bool)||technicalBonus.ReturnType!=typeof(double)||hasFeat.ReturnType!=typeof(bool)||
                definition==null||feats==null)throw new InvalidDataException("Unexpected attribute tooltip mappings.");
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
                {
                    var off=offense.GetValue(__2,null);
                    var def=definition.GetValue(__1,null);
                    double native=(double)baseCrit.Invoke(def,null);
                    double adjusted=(double)critical.Invoke(off,null);
                    var rule=PistolReadPatch.RuleFor(def);
                    if(rule?.CriticalChance.HasValue==true)adjusted+=rule.CriticalChanceValue(native)-native;
                    string critText="Effective critical chance (before target modifiers): "+(adjusted*100).ToString("0.##",System.Globalization.CultureInfo.InvariantCulture)+"%";
                    ((IList)lines.GetValue(__0)).Add(line.Invoke(null,new[]{(object)critText,color.GetValue(null),null}));
                    if((bool)energyWeapon.Invoke(null,new[]{__1})&&(bool)hasFeat.Invoke(feats.GetValue(__2,null),new object[]{technicalBonus.DeclaringType}))
                    {
                        double bonus=(double)technicalBonus.Invoke(null,new[]{__2});
                        string bonusText="High-Technicalities damage bonus: +"+(bonus*100).ToString("0.##",System.Globalization.CultureInfo.InvariantCulture)+"%";
                        ((IList)lines.GetValue(__0)).Add(line.Invoke(null,new[]{(object)bonusText,color.GetValue(null),null}));
                    }
                }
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
