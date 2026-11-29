using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;
using BepInEx;
using BepInEx.NET.Common;
using HarmonyLib;
namespace UnderrailBalance.Plugin
{
    [BepInPlugin("underrailbalance.psi","Underrail Balance: Psionics","0.2.0")]
    public sealed class PsiPlugin:BasePlugin
    {
        private static readonly Dictionary<Type,Dictionary<string,int>> Custom=new Dictionary<Type,Dictionary<string,int>>();
        private static readonly Dictionary<Type,PsiRules.Rule> Mapped=new Dictionary<Type,PsiRules.Rule>();
        private static MethodInfo clone=typeof(object).GetMethod("MemberwiseClone",BindingFlags.Instance|BindingFlags.NonPublic);
        private static FieldInfo cooldownKey,cooldownTime;
        private static Type listType;
        private static PsiPlugin pending;
        private static bool reference;
        private MethodInfo update;
        private Module module;
        public override void Load()
        {
            var patched=new List<MethodInfo>();
            try
            {
                module=SteamBuild.Resolve(Paths.ExecutablePath).GetDamage.Module;
                var a=module.Assembly;var active=a.GetType("ce5",true);var aura=a.GetType("aoc",true);var arg=a.GetType("cnm",true);var mode=a.GetType("v5",true);var cd=a.GetType("cfd",true);
                cooldownKey=cd.GetField("a");cooldownTime=cd.GetField("b");
                if(cooldownKey.FieldType!=typeof(string)||cooldownTime.FieldType!=typeof(int))throw new InvalidDataException("Unexpected psi cooldown mapping.");
                listType=typeof(List<>).MakeGenericType(cd);
                foreach(var r in PsiRules.Rules)
                {
                    var type=a.GetType(r.Id,true);
                    if(type.IsAbstract||(!active.IsAssignableFrom(type)&&!aura.IsAssignableFrom(type)))throw new InvalidDataException("Unexpected psionic ability.");
                    Mapped.Add(type,r);
                }
                var path=Path.Combine(Paths.ConfigPath,"underrailbalance.psi.cfg");
                Dictionary<string,int> rules=new Dictionary<string,int>();
                if(File.Exists(path))using(var stream=File.OpenRead(path))rules=PsiRules.Read(stream);
                PsiDamagePatch.Install(HarmonyInstance,module,rules,patched);
                foreach(var p in rules)
                {
                    PsiRules.Field(p.Key,out var r,out var field,out _,out _);
                    if(PsiRules.DamageOriginal(r.Id,field).HasValue)continue;
                    var t=a.GetType(r.Id,true);
                    if(!Custom.TryGetValue(t,out var fields)){fields=new Dictionary<string,int>();Custom.Add(t,fields);}
                    fields.Add(field,p.Value);
                    var method=field=="cooldown"?t.GetMethod("bq",BindingFlags.Public|BindingFlags.Instance|BindingFlags.DeclaredOnly,null,new[]{arg,mode},null):
                        t.GetMethod(field=="ap"?"hi":"cj",BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.DeclaredOnly,null,new[]{arg},null);
                    if(method==null||!method.IsVirtual||method.ReturnType!=(field=="ap"?typeof(int):field=="cost"?typeof(float):typeof(IList<>).MakeGenericType(cd)))throw new InvalidDataException("Unexpected psi ability method: "+r.Id);
                    var hook=typeof(PsiPlugin).GetMethod(field=="ap"?nameof(AP):field=="cost"?nameof(Cost):nameof(Cooldown),BindingFlags.NonPublic|BindingFlags.Static);
                    if(field=="cooldown")hook=hook.MakeGenericMethod(method.ReturnType);
                    patched.Add(method);HarmonyInstance.Patch(method,postfix:new HarmonyMethod(hook));
                }
                Log.LogInfo("Psionic rules loaded: "+rules.Count+" settings.");
                var dest=Path.Combine(Paths.ConfigPath,"underrailbalance.psi-catalog.json");
                if(!File.Exists(dest))
                {
                    update=SteamBuild.Verify(module,0x060001B2,"6b0c360374598ac7e90fcc43850e7b763348943b3f12ca7179e08efbcbd47044") as MethodInfo;
                    if(update==null||update.DeclaringType.FullName!="tb"||update.Name!="Update"||update.IsStatic||update.ReturnType!=typeof(void)||update.GetParameters().Length!=1)throw new InvalidDataException("Unexpected startup method.");
                    pending=this;patched.Add(update);
                    HarmonyInstance.Patch(update,postfix:new HarmonyMethod(typeof(PsiPlugin).GetMethod(nameof(Ready),BindingFlags.Static|BindingFlags.NonPublic)));
                }
            }
            catch(Exception e){pending=null;foreach(var m in patched)HarmonyInstance.Unpatch(m,HarmonyPatchType.All,HarmonyInstance.Id);Log.LogError("Psionic settings not applied: "+e);}
        }
        private static bool Delta(object instance,string field,out int delta)
        {
            delta=0;var type=instance.GetType();
            if(reference||!Custom.TryGetValue(type,out var fields)||!fields.TryGetValue(field,out int value))return false;
            delta=value-Mapped[type].Original(field).Value;return true;
        }
        private static void AP(object __instance,ref int __result){if(Delta(__instance,"ap",out int delta))__result=Math.Max(0,__result+delta);}
        private static void Cost(object __instance,ref float __result){if(Delta(__instance,"cost",out int delta))__result=Math.Max(0,__result+delta);}
        private static void Cooldown<T>(object __instance,ref T __result) where T:class
        {
            if(!Delta(__instance,"cooldown",out int delta)||delta==0||!(__result is IList original))return;
            var key=Mapped[__instance.GetType()].CooldownKey;
            var list=(IList)Activator.CreateInstance(listType);bool changed=false;
            foreach(var item in original)
            {
                if(item!=null&&Equals(cooldownKey.GetValue(item),key))
                {
                    var copy=clone.Invoke(item,null);int duration=Math.Max(0,(int)cooldownTime.GetValue(copy)+delta*5000);
                    if(duration>0){cooldownTime.SetValue(copy,duration);list.Add(copy);}changed=true;
                }
                else list.Add(item);
            }
            if(changed)__result=(T)list;
        }
        private static void Ready()
        {
            var plugin=pending;if(plugin==null)return;pending=null;
            try{plugin.WriteCatalog();}
            catch(Exception e){plugin.Log.LogError("Could not prepare the psionics list: "+e);}
            finally{plugin.HarmonyInstance.Unpatch(plugin.update,HarmonyPatchType.Postfix,plugin.HarmonyInstance.Id);}
        }
        private void WriteCatalog()
        {
            reference=true;
            try
            {
                var a=module.Assembly;var baseType=a.GetType("c3n",true);var active=a.GetType("ce5",true);var aura=a.GetType("aoc",true);
                var registry=a.GetType("dgk",true).GetMethod("b",BindingFlags.Public|BindingFlags.Static,null,Type.EmptyTypes,null);
                var rows=new List<object>();
                foreach(var ability in (IEnumerable)registry.Invoke(null,null))
                {
                    var t=ability.GetType();if(!Mapped.TryGetValue(t,out var rule))continue;
                    var school=active.IsAssignableFrom(t)?active.GetProperty("School").GetValue(ability,null):aura.GetMethod("ch",Type.EmptyTypes).Invoke(ability,null);
                    rows.Add(new {id=t.Name,name=baseType.GetProperty("LocalizedName").GetValue(ability,null),school=school.ToString(),aura=aura.IsAssignableFrom(t)});
                }
                if(rows.Count!=Mapped.Count)throw new InvalidDataException("Incomplete native psi catalog.");
                var dest=Path.Combine(Paths.ConfigPath,"underrailbalance.psi-catalog.json");var temp=dest+"."+Guid.NewGuid().ToString("N")+".tmp";
                try
                {
                    File.WriteAllText(temp,new JavaScriptSerializer().Serialize(new {ok=true,build="c76248ff1082ce852fbcec25349cd2e15a80696bcee3f1b7e1d74bb19daa8a7c",results=rows}),new UTF8Encoding(false));
                    if(File.Exists(dest))File.Replace(temp,dest,null);else File.Move(temp,dest);
                }finally{if(File.Exists(temp))File.Delete(temp);}
                Log.LogInfo("Prepared "+rows.Count+" original psionic abilities.");
            }finally{reference=false;}
        }
    }
}
