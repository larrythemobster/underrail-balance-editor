using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using BepInEx;
using BepInEx.NET.Common;

namespace UnderrailBalance.Plugin
{
    [BepInPlugin("underrailbalance.feats","Underrail Balance: Feats","0.4.0")]
    public sealed class FeatPlugin : BasePlugin
    {
        private static FeatSettings settings;
        private static ConstructorInfo ability,skill;
        private static Type dexterity,will,strength,melee,throwing;
        private static FieldInfo expertise;
        public override void Load()
        {
            var patched=new List<MethodInfo>();
            try
            {
                var path=Path.Combine(Paths.ConfigPath,"underrailbalance.feats.cfg");
                if(!File.Exists(path))return;
                using(var stream=File.OpenRead(path))settings=FeatSettings.Read(stream);
                if(settings.Values.Count==0)return;
                var module=SteamBuild.Resolve(Paths.ExecutablePath).GetDamage.Module;
                var a=module.Assembly;
                SteamBuild.Verify(module,0x06009de6,"706f9a4a16dd3cb315d327518b074b6a536ba6723b1c80f38ad08690e7d325b3");
                SteamBuild.Verify(module,0x06009def,"f9181dd73b5be2eb22b6e3e70e1f5b4e760ccd928b3d9e14bc0ad7f850cabdd7");
                SteamBuild.Verify(module,0x0600ab32,"39c8c7a16daf41b3a310659a0df929edc76d9a4f99a12f9265044f655c199273");
                SteamBuild.Verify(module,0x0600ab42,"fbffcfccad2fc717f824d0ccb10ee7dbfdebec47988b01640df9d06c255dab81");
                var list=typeof(List<>).MakeGenericType(a.GetType("brl",true));
                var abilityType=a.GetType("awr",true);var skillType=a.GetType("bap",true);
                ability=abilityType.GetConstructor(new[]{typeof(Type),typeof(int)});
                skill=skillType.GetConstructor(new[]{typeof(int),typeof(Type[])});
                dexterity=a.GetType("cwu",true);will=a.GetType("axr",true);strength=a.GetType("d3m",true);
                melee=a.GetType("jk",true);throwing=a.GetType("dei",true);
                if(ability==null || skill==null)throw new InvalidDataException("Unexpected feat requirement constructors.");
                if(settings.Has("ripperDexterity") || settings.Has("ripperWill") || settings.Has("ripperSkill"))
                {
                    var target=Map(module,0x0600a049,"1a91f8885d2043e348aa8aa3f11609b72e7f01c6bea92833d6b33fe01476f280","cln","j0");
                    if(target.ReturnType!=list || target.IsStatic || target.GetParameters().Length!=0)throw new InvalidDataException("Unexpected Ripper mapping.");
                    patched.Add(target);HarmonyInstance.Patch(target,postfix:Hook("Ripper"));
                }
                if(settings.Has("shieldArmStrength"))
                {
                    var target=Map(module,0x0600a20f,"c25a3cddec323c3ec93df79895c25bb55c0eb5faa62bdd50696775b3172bfeac","e2c","j0");
                    if(target.ReturnType!=list || target.IsStatic || target.GetParameters().Length!=0)throw new InvalidDataException("Unexpected Shield Arm mapping.");
                    patched.Add(target);HarmonyInstance.Patch(target,postfix:Hook("ShieldArm"));
                }
                if(settings.Has("expertiseDamageCap"))
                {
                    expertise=a.GetType("b6t",true).GetField("a",BindingFlags.Static|BindingFlags.Public|BindingFlags.DeclaredOnly);
                    if(expertise==null || expertise.FieldType!=typeof(int) || (int)expertise.GetValue(null)!=20)throw new InvalidDataException("Unexpected Expertise cap.");
                    foreach(var target in new[]{
                        Map(module,0x0600a039,"55e04e5267fa7cbeaab4971c72302350ca21ac877ded4214e36ea958edc34568","b6t","at"),
                        Map(module,0x06009d27,"512e991ba69c5480b4db40da4df4c250de58abb740730e9bea782c271fd19f68","euf","a"),
                        Map(module,0x06009d2b,"443c6e14d06abc683f8ea39fd508fc34133acb8704963688d482685c5f834029","euf","a")})
                    {
                        patched.Add(target);HarmonyInstance.Patch(target,transpiler:Hook("Rewrite"));
                    }
                }
                FeatRequirements.Install(HarmonyInstance,module,settings,patched);
                FeatEffects.Install(HarmonyInstance,module,settings,patched);
                Log.LogInfo("Feat rules installed: "+settings.Values.Count+" settings.");
            }
            catch(Exception error)
            {
                foreach(var target in patched)HarmonyInstance.Unpatch(target,HarmonyPatchType.All,HarmonyInstance.Id);
                Log.LogError("Feat rules not enabled: "+error);
            }
        }
        private static HarmonyMethod Hook(string name)=>new HarmonyMethod(typeof(FeatPlugin).GetMethod(name,BindingFlags.Static|BindingFlags.NonPublic));
        private static MethodInfo Map(Module module,int token,string hash,string type,string name)
        {
            var m=SteamBuild.Verify(module,token,hash) as MethodInfo;
            if(m==null || m.DeclaringType.FullName!=type || m.Name!=name)throw new InvalidDataException("Unexpected feat mapping.");
            return m;
        }
        private static void Ripper(object __result)
        {
            var list=(IList)__result;
            if(list==null || list.Count!=3 || list[0].GetType()!=ability.DeclaringType ||
                list[1].GetType()!=ability.DeclaringType || list[2].GetType()!=skill.DeclaringType)
                throw new InvalidDataException("Unexpected Ripper requirement list.");
            if(settings.Has("ripperDexterity"))list[0]=ability.Invoke(new object[]{dexterity,settings.Get("ripperDexterity",10)});
            if(settings.Has("ripperWill"))list[1]=ability.Invoke(new object[]{will,settings.Get("ripperWill",5)});
            if(settings.Has("ripperSkill"))list[2]=skill.Invoke(new object[]{settings.Get("ripperSkill",50),new[]{melee,throwing}});
        }
        private static void ShieldArm(object __result)
        {
            var list=(IList)__result;
            if(list==null || list.Count!=1 || list[0].GetType()!=ability.DeclaringType)
                throw new InvalidDataException("Unexpected Shield Arm requirement list.");
            list[0]=ability.Invoke(new object[]{strength,settings.Get("shieldArmStrength",8)});
        }
        private static IEnumerable<CodeInstruction> Rewrite(IEnumerable<CodeInstruction> instructions)
        {
            int count=0;
            var result=new List<CodeInstruction>();
            foreach(var instruction in instructions)
            {
                if(instruction.opcode==OpCodes.Ldsfld && Equals(instruction.operand,expertise))
                {
                    count++;instruction.opcode=OpCodes.Ldc_I4;instruction.operand=settings.Get("expertiseDamageCap",20);
                }
                result.Add(instruction);
            }
            if(count!=1)throw new InvalidDataException("Unexpected Expertise read count: "+count);
            return result;
        }
    }
}
