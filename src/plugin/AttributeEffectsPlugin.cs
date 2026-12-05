using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx;
using BepInEx.NET.Common;
using HarmonyLib;

namespace UnderrailBalance.Plugin
{
    [BepInPlugin("underrailbalance.attributes","Underrail Balance: Attribute effects","0.1.0")]
    public sealed class AttributeEffectsPlugin:BasePlugin
    {
        private static Dictionary<string,int> values;
        private static MethodInfo nativeDex, nativeLightDex, actorOf, selected, eligible, nativeSkill, abilityName, weaponDefinition, weaponSubtype;
        private static PropertyInfo abilities, dex;
        public override void Load()
        {
            var originals=new List<MethodInfo>();
            try
            {
                var path=Path.Combine(Paths.ConfigPath,"underrailbalance.progression.cfg");
                if(!File.Exists(path))return;
                using(var stream=File.OpenRead(path))values=ProgressionSettings.Read(stream);
                if(!ProgressionSettings.Effects.Concat(ProgressionSettings.SkillEffects).Any(r=>values.ContainsKey(r.Key)))return;
                var m=SteamBuild.Resolve(Paths.ExecutablePath).GetDamage.Module;
                if(Has("healthBase")||Has("healthPerConstitution")||Has("healthPerLevel")||Has("healthPerConstitutionLevel"))
                    Patch(m,0x06009C64,"3cd24c6ba9dfc37a209ff02e56e90517232d2af6a58402f82790070fe512ad60","nw","h",false,typeof(void),0,nameof(Health),originals);
                if(Has("psiSlotsBase")||Has("psiSlotsAttributeDivisor"))
                {
                    var method=(MethodInfo)SteamBuild.Verify(m,0x0600AABE,"32d02885f64b4ed14a950fc168afdbe5e4dfa05aeb568d13810ff44ae5c4f3ef");
                    if(method.DeclaringType.FullName!="c2h"||method.Name!="b"||!method.IsStatic||method.ReturnType!=typeof(int)||!method.GetParameters().Select(p=>p.ParameterType).SequenceEqual(new[]{typeof(int)}))
                        throw new InvalidDataException("Unexpected psi slot mapping.");
                    originals.Add(method);
                    HarmonyInstance.Patch(method,transpiler:new HarmonyMethod(typeof(AttributeEffectsPlugin).GetMethod(nameof(PsiSlots),BindingFlags.Static|BindingFlags.NonPublic)));
                }
                if(Has("constitutionFortitudeWeight")||Has("willFortitudeWeight")||Has("strengthFortitudeWeight"))
                {
                    var method=(MethodInfo)SteamBuild.Verify(m,0x0600AAC0,"fcc6c69ec00c70357f6174064c2615c0ca2f556ba5a21b715b05f2ca3ff281b0");
                    if(method.DeclaringType.FullName!="c2h"||method.Name!="a"||!method.IsStatic||method.ReturnType!=typeof(int)||!method.GetParameters().Select(p=>p.ParameterType.FullName).SequenceEqual(new[]{"efk"}))
                        throw new InvalidDataException("Unexpected fortitude mapping.");
                    originals.Add(method);
                    HarmonyInstance.Patch(method,transpiler:new HarmonyMethod(typeof(AttributeEffectsPlugin).GetMethod(nameof(Fortitude),BindingFlags.Static|BindingFlags.NonPublic)));
                }
                if(Has("strengthCarryBase")||Has("strengthCarryPerPoint"))
                    Patch(m,0x06002B71,"2692b53ab29702e3a3278ce24c770e71788d88418b91689e9df75689c0da5dca","efk","k",false,typeof(void),0,nameof(Carry),originals);
                if(Has("agilityMovementThreshold")||Has("agilityMovementPerPoint"))
                    Patch(m,0x06009CE3,"894bbf9fb1c8d702c6fb456cc1afa6c2df292112face0b0f34be8f9581663dd6","dcu","d",false,typeof(void),0,nameof(Movement),originals);
                if(Has("dexterityApThreshold")||Has("dexterityApReduction")||Value("dexterityExtendedWeapons",0)==1)
                {
                    nativeDex=(MethodInfo)SteamBuild.Verify(m,0x06009CB0,"adde42741ef856cf873bd932aae84bc41c1d1c69b6192d15421091b398f81c0c");
                    nativeLightDex=(MethodInfo)SteamBuild.Verify(m,0x06009D71,"bab8ed43a71b5a14cf84bec7e22b1d6ff571237a6177db592feeccbd64973c28");
                    var a=m.Assembly;
                    actorOf=a.GetType("dzz",true).GetMethod("a1",Type.EmptyTypes);
                    selected=a.GetType("dcu",true).GetMethod("u",Type.EmptyTypes);
                    eligible=a.GetType("euf",true).GetMethod("a",new[]{a.GetType("cd1",true)});
                    weaponDefinition=a.GetType("cd1",true).GetMethods().Single(x=>x.Name=="fu"&&x.GetParameters().Length==0&&x.ReturnType.FullName=="bke");
                    weaponSubtype=a.GetType("euf",true).GetMethod("d",new[]{weaponDefinition.ReturnType});
                    if(weaponSubtype==null||!weaponSubtype.IsStatic||Nullable.GetUnderlyingType(weaponSubtype.ReturnType)?.FullName!="TimelapseVertigo.Rules.Combat.WeaponSubtype")
                        throw new InvalidDataException("Unexpected Dexterity weapon subtype mapping.");
                    abilities=a.GetType("efk",true).GetProperty("BaseAbilities");
                    dex=abilities.PropertyType.GetProperty("Dexterity");
                    if(nativeDex.DeclaringType.FullName!="dcu"||nativeLightDex.DeclaringType.FullName!="euf"||actorOf.ReturnType.FullName!="efk"||selected.ReturnType.FullName!="cd1"||eligible.ReturnType!=typeof(bool)||!eligible.IsStatic||dex.PropertyType!=typeof(int))
                        throw new InvalidDataException("Unexpected Dexterity mapping.");
                    // Do not detour double-return methods on the x86 CLR. Rewrite
                    // their integer-return callers instead (avoids native return-buffer glue).
                    Patch(m,0x06009CB1,"eba0a4450e4fc07dd013c97560170509b89da1bde7ff52674f3045577686149d","dcu","av",false,typeof(int),0,nameof(WeaponDexterity),originals);
                    if(Has("dexterityApThreshold")||Has("dexterityApReduction"))
                    {
                    Patch(m,0x0600AED7,"bca7368e110f4e60b903a5bbb3d9aa67f276cfd4c6220c4e20b8162cc85f8beb","brm","hi",false,typeof(int),1,nameof(ThrowingDexterity),originals);
                    Patch(m,0x0600AEF6,"d5d34b66380b6c46d5f4396fd33eeda4c378e836b1b695f74000ebc6f7e1ceb6","ew2","hi",false,typeof(int),1,nameof(ThrowingDexterity),originals);
                    Patch(m,0x0600AF0C,"d5d34b66380b6c46d5f4396fd33eeda4c378e836b1b695f74000ebc6f7e1ceb6","a0y","hi",false,typeof(int),1,nameof(ThrowingDexterity),originals);
                    }
                }
                if(ProgressionSettings.SkillAttributeNames.Any(name=>Has("skill"+name+"EffectPercent")))
                {
                    nativeSkill=(MethodInfo)SteamBuild.Verify(m,0x0600AA7F,"b380950e63f7b10e17b920ca103a6bdf3602baa8e91abec4634b7916773bcca8");
                    abilityName=(MethodInfo)SteamBuild.Verify(m,0x0600AA76,"cae64ab658f8d8d1a4a403cb0d2a5dbc4d941575b6aba4d85909e69a63261079");
                    var skill=(MethodInfo)SteamBuild.Verify(m,0x0600AB54,"dd25a576738010e3f244f8593a3293a9b502fa8838669ec7f40e30ea62ad4a92");
                    if(nativeSkill.DeclaringType.FullName!="to"||nativeSkill.ReturnType!=typeof(float)||abilityName.ReturnType!=typeof(string)||skill.DeclaringType.FullName!="csn"||skill.Name!="a"||skill.IsStatic||skill.ReturnType!=typeof(void)||!skill.GetParameters().Select(p=>p.ParameterType).SequenceEqual(new[]{m.Assembly.GetType("efk",true),typeof(int?)}))
                        throw new InvalidDataException("Unexpected skill attribute mapping.");
                    originals.Add(skill);
                    HarmonyInstance.Patch(skill,transpiler:new HarmonyMethod(typeof(AttributeEffectsPlugin).GetMethod(nameof(SkillAttributes),BindingFlags.Static|BindingFlags.NonPublic)));
                }
                Log.LogInfo("Attribute effect rules installed.");
            }
            catch(Exception error)
            {
                foreach(var original in originals)HarmonyInstance.Unpatch(original,HarmonyPatchType.All,HarmonyInstance.Id);
                Log.LogError("Attribute effects not enabled: "+error);
            }
        }
        private bool Has(string key)=>values.ContainsKey(key);
        private void Patch(Module m,int token,string hash,string type,string name,bool isStatic,Type result,int args,string hook,List<MethodInfo> originals)
        {
            var method=SteamBuild.Verify(m,token,hash) as MethodInfo;
            if(method==null||method.DeclaringType.FullName!=type||method.Name!=name||method.IsStatic!=isStatic||method.ReturnType!=result||method.GetParameters().Length!=args||(args==1&&method.GetParameters()[0].ParameterType.FullName!="cnm"))
                throw new InvalidDataException("Unexpected attribute effect mapping.");
            originals.Add(method);
            HarmonyInstance.Patch(method,transpiler:new HarmonyMethod(typeof(AttributeEffectsPlugin).GetMethod(hook,BindingFlags.Static|BindingFlags.NonPublic)));
        }
        private static void Replace(List<CodeInstruction> code,string field,string key,int count,bool fractional=false)
        {
            if(!values.TryGetValue(key,out var n))return;
            var hits=code.Where(x=>x.opcode==OpCodes.Ldsfld&&x.operand is FieldInfo f&&f.DeclaringType.FullName=="aiy"&&f.Name==field&&f.FieldType==(fractional?typeof(double):typeof(int))).ToArray();
            if(hits.Length!=count)throw new InvalidDataException("Unexpected attribute coefficient reads: "+key);
            foreach(var hit in hits){hit.opcode=fractional?OpCodes.Ldc_R8:OpCodes.Ldc_I4;hit.operand=fractional?(object)(n/100.0):n;}
        }
        private static IEnumerable<CodeInstruction> Carry(IEnumerable<CodeInstruction> instructions)
        {
            var c=instructions.ToList();Replace(c,"ck","strengthCarryBase",1);Replace(c,"cl","strengthCarryPerPoint",1);return c;
        }
        private static IEnumerable<CodeInstruction> Movement(IEnumerable<CodeInstruction> instructions)
        {
            var c=instructions.ToList();Replace(c,"i","agilityMovementThreshold",2);Replace(c,"j","agilityMovementPerPoint",1);return c;
        }
        private static IEnumerable<CodeInstruction> Health(IEnumerable<CodeInstruction> instructions)
        {
            var c=instructions.ToList();Replace(c,"a0","healthBase",1);
            foreach(var pair in new[]{new[]{"a1","healthPerLevel"},new[]{"a2","healthPerConstitution"},new[]{"a3","healthPerConstitutionLevel"}})
            {
                if(!values.TryGetValue(pair[1],out var n))continue;
                var hits=c.Where(x=>x.opcode==OpCodes.Ldsfld&&x.operand is FieldInfo f&&f.DeclaringType.FullName=="aiy"&&f.Name==pair[0]&&f.FieldType==typeof(float)).ToArray();
                if(hits.Length!=1)throw new InvalidDataException("Unexpected HP coefficient: "+pair[1]);
                hits[0].opcode=OpCodes.Ldc_R4;hits[0].operand=n/10f;
            }
            return c;
        }
        private static IEnumerable<CodeInstruction> PsiSlots(IEnumerable<CodeInstruction> instructions)
        {
            var c=instructions.ToList();
            var hits=c.Where(x=>x.opcode==OpCodes.Ldc_I4_2).ToArray();
            if(hits.Length!=2)throw new InvalidDataException("Unexpected psi slot formula.");
            if(values.TryGetValue("psiSlotsBase",out var n)){hits[0].opcode=OpCodes.Ldc_I4;hits[0].operand=n;}
            if(values.TryGetValue("psiSlotsAttributeDivisor",out n)){hits[1].opcode=OpCodes.Ldc_I4;hits[1].operand=n;}
            return c;
        }
        private static IEnumerable<CodeInstruction> Fortitude(IEnumerable<CodeInstruction> instructions)
        {
            var c=instructions.ToList();
            var keys=new[]{"constitutionFortitudeWeight","willFortitudeWeight","strengthFortitudeWeight"};
            var expected=new[]{0.6f,0.2f,0.2f};
            var hits=c.Where(x=>x.opcode==OpCodes.Ldc_R4).ToArray();
            if(hits.Length!=3||!hits.Select(x=>(float)x.operand).SequenceEqual(expected))
                throw new InvalidDataException("Unexpected fortitude coefficients.");
            for(int i=0;i<3;i++)if(values.TryGetValue(keys[i],out var n))hits[i].operand=n/100f;
            return c;
        }
        private static int Value(string key,int original)=>values.TryGetValue(key,out var n)?n:original;
        private static double DexterityFactor(object actor)
        {
            if(actor==null)return 1;
            var value=(int)dex.GetValue(abilities.GetValue(actor,null),null);
            return Math.Max(0.1,1-Math.Max(0d,(double)value-Value("dexterityApThreshold",5))*Value("dexterityApReduction",3)/100.0);
        }
        private static double WeaponFactor(object offense)
        {
            var weapon=selected.Invoke(offense,null);
            if(!(bool)eligible.Invoke(null,new[]{weapon}))
            {
                if(weapon==null||Value("dexterityExtendedWeapons",0)!=1)return 1;
                var def=weaponDefinition.Invoke(weapon,null);
                var subtype=def==null?null:weaponSubtype.Invoke(null,new[]{def})?.ToString();
                if(!new[]{"assaultRifle","crossbow","sniper","shotgun","energy"}.Any(f=>Array.IndexOf(FirearmRules.Families[f],subtype)>=0))return 1;
            }
            return DexterityFactor(actorOf.Invoke(offense,null));
        }
        private static float SkillFactor(object attribute,int bonus)
        {
            float original=(float)nativeSkill.Invoke(attribute,new object[]{bonus});
            string name=(string)abilityName.Invoke(attribute,null);
            if(!values.TryGetValue("skill"+name+"EffectPercent",out var scale)||scale==100)return original;
            return Math.Max(-1f,original*(scale/100f));
        }
        private static IEnumerable<CodeInstruction> ReplaceCall(IEnumerable<CodeInstruction> instructions,MethodInfo old,string hook)
        {
            var c=instructions.ToList();
            var hits=c.Where(x=>(x.opcode==OpCodes.Call||x.opcode==OpCodes.Callvirt)&&Equals(x.operand,old)).ToArray();
            if(hits.Length!=1)throw new InvalidDataException("Unexpected attribute formula call: "+hook);
            hits[0].opcode=OpCodes.Call;
            hits[0].operand=typeof(AttributeEffectsPlugin).GetMethod(hook,BindingFlags.Static|BindingFlags.NonPublic);
            return c;
        }
        private static IEnumerable<CodeInstruction> WeaponDexterity(IEnumerable<CodeInstruction> instructions)=>ReplaceCall(instructions,nativeDex,nameof(WeaponFactor));
        private static IEnumerable<CodeInstruction> ThrowingDexterity(IEnumerable<CodeInstruction> instructions)=>ReplaceCall(instructions,nativeLightDex,nameof(DexterityFactor));
        private static IEnumerable<CodeInstruction> SkillAttributes(IEnumerable<CodeInstruction> instructions)=>ReplaceCall(instructions,nativeSkill,nameof(SkillFactor));
    }
}
