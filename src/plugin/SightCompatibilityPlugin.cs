using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.NET.Common;
using HarmonyLib;

namespace UnderrailBalance.Plugin
{
    [BepInPlugin("underrailbalance.sightcompatibility","Underrail Balance: Expanded sight compatibility","0.1.0")]
    public sealed class SightCompatibilityPlugin : BasePlugin
    {
        private const BindingFlags Instance=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
        private static MethodInfo slots,definition,technical,convert,apply,nameGet,nameSet,descriptionGet,descriptionSet,moveGet,moveSet,family,common;
        private static FieldInfo filter,ids,focus;
        private static readonly Dictionary<Type,string[]> allowed=new Dictionary<Type,string[]>();
        public override void Load()
        {
            var installed=new List<MethodBase>();
            try
            {
                var path=Path.Combine(Paths.ConfigPath,FishingSettings.FileName);
                if(!File.Exists(path))return;
                Dictionary<string,int> config;
                using(var file=File.OpenRead(path))config=FishingSettings.ReadFor(file,"sightCompatibility");
                if(!config.TryGetValue("sightCompatibilityExpanded",out int enabled)||enabled==0)return;
                var module=SteamBuild.Resolve(Paths.ExecutablePath).GetDamage.Module;var a=module.Assembly;
                slots=(MethodInfo)SteamBuild.Verify(module,0x060097CD,"80cc699cbd95dc7eb167bb15668509a273427b339251207abef324e356f78c50");
                definition=a.GetType("fv",true).GetMethod("fu",Instance,null,Type.EmptyTypes,null);
                technical=(MethodInfo)SteamBuild.Verify(module,0x060089E2,"fd07f583ce562732939acc7ca4bf71fde94f54d60d69ef0d5fa732243df7c8be");
                convert=(MethodInfo)SteamBuild.Verify(module,0x0600979E,"f539de1ad4a5a0dde9a5d0d80f1ae4108e87f67150628a91c6e9e662ac135a9a");
                common=(MethodInfo)SteamBuild.Verify(module,0x0600981F,"d3c78c6384ed8b6de45ae4e8e9ea51707ab8d4af03782fa234d9530348aa6326");
                if(!common.IsStatic||common.ReturnType!=typeof(bool)||common.GetParameters().Length!=3||common.DeclaringType.FullName!="c4r")throw new InvalidDataException("Unexpected common attachment mapping.");
                var scope=a.GetType("e6l",true);var weapon=a.GetType("bke",true);var baseDef=a.GetType("bk3",true);
                apply=scope.GetMethod("a",Instance,null,new[]{weapon,typeof(double)},null);
                focus=scope.GetField("d",Instance);
                nameGet=baseDef.GetMethod("az",Instance,null,Type.EmptyTypes,null);nameSet=baseDef.GetMethod("g",Instance,null,new[]{typeof(string)},null);
                descriptionGet=baseDef.GetMethod("a0",Instance,null,Type.EmptyTypes,null);descriptionSet=baseDef.GetMethod("i",Instance,null,new[]{typeof(string)},null);
                moveGet=weapon.GetMethod("aj",Instance,null,Type.EmptyTypes,null);moveSet=weapon.GetMethod("b",Instance,null,new[]{typeof(double)},null);
                family=weapon.GetMethod("e",Instance,null,Type.EmptyTypes,null);
                filter=a.GetType("cgo",true).GetField("a",Instance);ids=a.GetType("eh0",true).GetField("b",Instance);
                if(ids.FieldType!=typeof(HashSet<string>)||focus.FieldType!=typeof(double))throw new InvalidDataException("Unexpected sight mapping.");
                void Register(string owner,int ctor,string ctorHash,int native,string nativeHash,string[] extra,string hook)
                {
                    var c=(ConstructorInfo)SteamBuild.Verify(module,ctor,ctorHash);
                    var m=(MethodInfo)SteamBuild.Verify(module,native,nativeHash);
                    if(c.DeclaringType.FullName!=owner||m.DeclaringType!=c.DeclaringType||m.ReturnType!=typeof(void))throw new InvalidDataException("Unexpected sight recipe mapping.");
                    allowed.Add(c.DeclaringType,extra);
                    installed.Add(c);HarmonyInstance.Patch(c,postfix:new HarmonyMethod(typeof(SightCompatibilityPlugin).GetMethod(nameof(Expand),BindingFlags.Static|BindingFlags.NonPublic)));
                    installed.Add(m);HarmonyInstance.Patch(m,postfix:new HarmonyMethod(typeof(SightCompatibilityPlugin).GetMethod(hook,BindingFlags.Static|BindingFlags.NonPublic)));
                }
                Register("ezh",0x06009B9B,"47dea1bc1152c1daec8e96a1433d010216884dc67fa8cc45e31c4786b80962c9",0x06009BA0,"f07bf9d4915b695ebe4e7361e87f67011e63764179da36c678aa79afcf29813f",new[]{"reflexSight"},nameof(ApplyPistolSmg));
                Register("d81",0x06009B6C,"54f5da456cd30805b09a732433047533e7836e9f28d9d67f3aa20bc5a763f6b5",0x06009B71,"6b64299b10615641d30f77eab3f3a2c1a0e174c6acbca242dbef7b0b98f1d028",new[]{"reflexSight"},nameof(ApplyPistolSmg));
                Register("dp",0x06009B0B,"6f34419eb67f5a2128ebcce2bccf6582d1bf0b38a713cd04d07053604c935bbe",0x06009B10,"c918fc7a6a827a5389ce0756548bade314d21faeb282283eb8a1c3d0bc9bb42a",new[]{"laserSight"},nameof(ApplyRifle));
                Register("dmq",0x06009980,"e2bfa0e0c2a75e86802dcfc8f13a7d21e1febf2a84dcfd3f7a40de261618b04d",0x06009983,"d4af06d7ec23cdbc82af4a65e63e7a5089b53c75c6dc5e3900649fce26e025d8",new[]{"reflexSight","laserSight","rapidReloader"},nameof(ApplyShotgun));
                Register("cfm",0x06009B54,"88a4c997ca8af71006b9e1b4d5196fec35e540727f396ecd5fdfbcfb546d8126",0x06009B58,"bf39f91aad3ef7191c8bba558edb6e12c2844196e2037e58049a8558ddc4e625",new[]{"reflexSight","laserSight","rapidReloader"},nameof(ApplyEnergy));
                Log.LogInfo("Expanded sight crafting compatibility installed.");
            }
            catch(Exception error)
            {
                foreach(var m in installed)HarmonyInstance.Unpatch(m,HarmonyPatchType.All,HarmonyInstance.Id);
                allowed.Clear();Log.LogError("Expanded sight compatibility not enabled: "+error);
            }
        }
        private static void Expand(object __instance)
        {
            if(!allowed.TryGetValue(__instance.GetType(),out var extra))return;
            var table=(IDictionary)slots.Invoke(__instance,null);
            foreach(string key in table.Keys)
            {
                if(!key.StartsWith("enhancement",StringComparison.Ordinal))continue;
                var f=filter.GetValue(table[key]);
                var set=(HashSet<string>)ids.GetValue(f);
                if(set==null){set=new HashSet<string>(StringComparer.Ordinal);ids.SetValue(f,set);}
                foreach(var id in extra)set.Add(id);
            }
        }
        private static void ApplyPistolSmg(object __0,object __1)=>ApplyExtra(__0,__1,"reflexSight");
        private static void ApplyRifle(object __0,object __1)=>ApplyExtra(__0,__1,"laserSight");
        private static void ApplyShotgun(object __0,object __2)
        {
            ApplyExtra(__0,__2,"reflexSight");ApplyExtra(__0,__2,"laserSight");
        }
        private static void ApplyEnergy(object __0,object __1)
        {
            ApplyExtra(__0,__1,"reflexSight");ApplyExtra(__0,__1,"laserSight");
            if(__1!=null&&Equals(technical.Invoke(definition.Invoke(__1,null),null),"rapidReloader"))
            {
                if(!(bool)common.Invoke(null,new object[]{__0,__1,new List<string>()}))
                    throw new InvalidDataException("Native rapid reloader application failed.");
            }
        }
        private static void ApplyExtra(object weapon,object part,string expected)
        {
            if(part==null)return;
            var def=definition.Invoke(part,null);
            if(def==null||!string.Equals((string)technical.Invoke(def,null),expected,StringComparison.Ordinal))return;
            var sight=convert.Invoke(null,new[]{part});
            if(sight==null)throw new InvalidDataException("Missing native sight parameters.");
            apply.Invoke(sight,new[]{weapon,(object)1.0});
            // Native scope application omits focus on certain weapon families.
            // Apply the reflex movement contribution once for the newly supported families.
            int kind=Convert.ToInt32(family.Invoke(weapon,null));
            if(expected=="reflexSight"&&kind!=2&&kind!=5)
                moveSet.Invoke(weapon,new object[]{(double)moveGet.Invoke(weapon,null)+(double)focus.GetValue(sight)});
            string suffix=expected=="laserSight"?" LS":" Reflex";
            nameSet.Invoke(weapon,new object[]{(string)nameGet.Invoke(weapon,null)+suffix});
            descriptionSet.Invoke(weapon,new object[]{(string)descriptionGet.Invoke(weapon,null)+(expected=="laserSight"?" It is equipped with a laser sight.":" It is equipped with a reflex sight.")});
            // Do not append a new visual suffix: the game does not supply sprites
            // for every newly legal family/attachment combination.
        }
    }
}
