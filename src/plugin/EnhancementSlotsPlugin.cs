using System;
using System.Collections;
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
    [BepInPlugin("underrailbalance.enhancements","Underrail Balance: Additional crafting enhancements","0.2.0")]
    public sealed class EnhancementSlotsPlugin:BasePlugin
    {
        private static readonly Dictionary<Type,int> limits=new Dictionary<Type,int>();
        private static MethodInfo slots,match,definition,kind,armorApply,crossbowApply,technical;
        private static FieldInfo optional,filter;
        private static Type component;
        internal static bool CrossbowExpanded {get;private set;}
        private static ConstructorInfo crossbowFilter;
        private static MethodInfo scopeConvert,scopeApply,commonApply,itemDef,descriptionGet,descriptionSet;
        internal static string CrossbowGroup(string tech)
        {
            if(tech=="scope"||tech=="anatomicallyAwareScope"||tech=="highResolutionDigitalScope")return "scope";
            if(tech=="crossbowReloader"||tech=="pneumaticReloader"||tech=="rapidReloader")return "crossbowReloader";
            return tech;
        }
        private static FieldInfo layoutOptional,layoutRecipe,pointX,pointY,sizeWidth,sizeHeight;
        private static MethodInfo placeSlot,slotPosition,slotSize;
        private static ConstructorInfo pointConstructor;
        private static readonly MethodInfo clone=typeof(object).GetMethod("MemberwiseClone",BindingFlags.Instance|BindingFlags.NonPublic);
        public override void Load()
        {
            var originals=new List<MethodBase>();
            try
            {
                var path=Path.Combine(Paths.ConfigPath,"underrailbalance.crafting.cfg");
                if(!File.Exists(path))return;
                CraftingSettings settings;
                using(var stream=File.OpenRead(path))settings=CraftingSettings.Read(stream);
                if(settings.PistolEnhancementSlots==2&&settings.RifleEnhancementSlots==2&&settings.MetalArmorEnhancementSlots==3&&settings.CrossbowEnhancementSlots==2&&settings.ShotgunEnhancementSlots==1&&settings.EnergyPistolEnhancementSlots==2)return;
                var m=SteamBuild.Resolve(Paths.ExecutablePath).GetDamage.Module;
                slots=(MethodInfo)SteamBuild.Verify(m,0x060097CD,"80cc699cbd95dc7eb167bb15668509a273427b339251207abef324e356f78c50");
                SteamBuild.Verify(m,0x060097DF,"d95562c17a24b91efc0a4c3e3491dbc375e08bbd97793fa1c8071631f97fbd93");
                SteamBuild.Verify(m,0x060097E0,"89a2db4183c189863c975248896cfe88044d81e9f1a1e30bcef8c01ed53a030d");
                var a=m.Assembly;component=a.GetType("fv",true);
                var slot=a.GetType("cgo",true);
                optional=slot.GetField("b");filter=slot.GetFields(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic).Single(f=>f.FieldType.FullName=="cb6");
                match=a.GetType("cb6",true).GetMethod("ahb",new[]{a.GetType("coh",true)});
                definition=component.GetMethods().Single(x=>x.Name=="fu"&&x.GetParameters().Length==0&&x.ReturnType.FullName=="a1k");
                kind=a.GetType("a1k",true).GetMethod("i",Type.EmptyTypes);
                technical=a.GetType("bk3",true).GetMethod("a5",Type.EmptyTypes);
                if(slots.DeclaringType.FullName!="cwp"||!typeof(IDictionary).IsAssignableFrom(slots.ReturnType)||optional.FieldType!=typeof(bool)||match==null||match.ReturnType!=typeof(bool)||kind.ReturnType.FullName!="ms")
                    throw new InvalidDataException("Unexpected enhancement slot mapping.");
                if(settings.PistolEnhancementSlots>2)
                    Install(m,"ezh",settings.PistolEnhancementSlots,0x06009B9B,"47dea1bc1152c1daec8e96a1433d010216884dc67fa8cc45e31c4786b80962c9",0x06009B9D,"a140c952e8da66d99d155238c1de9aa7085e4f63d0764009587f8f987a49d8ba",false,originals);
                if(settings.RifleEnhancementSlots>2)
                {
                    Install(m,"d81",settings.RifleEnhancementSlots,0x06009B6C,"54f5da456cd30805b09a732433047533e7836e9f28d9d67f3aa20bc5a763f6b5",0x06009B6E,"594ebd98c7ef5bd909233f18dc519c2e64f81f3669c3d879ca04e7f7f105bbdb",false,originals);
                    Install(m,"dp",settings.RifleEnhancementSlots,0x06009B0B,"6f34419eb67f5a2128ebcce2bccf6582d1bf0b38a713cd04d07053604c935bbe",0x06009B0D,"a9b3575d5c0b451c48f3f3fa2c76eac4692cfae9f2f0d97a07f34bf65d0493d0",false,originals);
                    Install(m,"coo",settings.RifleEnhancementSlots,0x06009B8C,"9854d6d25333f85b32dcbc48ffc2035dbbcc36802d1d6611ec982d5a9ac8598d",0x06009B8E,"d5ebc48d7706f6a1eae037cd96b290b1014f16504479d895a77658b27e66b608",false,originals);
                }
                if(settings.CrossbowEnhancementSlots>2)
                {
                    crossbowApply=(MethodInfo)SteamBuild.Verify(m,0x06009BAD,"513fad8e898710c85ab52a5537aefd97e297e8918e32de280b4ecbf70bdef85d");
                    var gameplay=Path.Combine(Paths.ConfigPath,FishingSettings.FileName);
                    if(File.Exists(gameplay))
                    {
                        using(var input=File.OpenRead(gameplay))
                            CrossbowExpanded=FishingSettings.ReadFor(input,"sightCompatibility").TryGetValue("sightCompatibilityExpanded",out int enabled)&&enabled==1;
                    }
                    if(CrossbowExpanded)
                    {
                        crossbowFilter=a.GetType("eh0",true).GetConstructor(new[]{typeof(string[]),typeof(int)});
                        scopeConvert=(MethodInfo)SteamBuild.Verify(m,0x0600979E,"f539de1ad4a5a0dde9a5d0d80f1ae4108e87f67150628a91c6e9e662ac135a9a");
                        scopeApply=a.GetType("e6l",true).GetMethod("a",new[]{a.GetType("bke",true),typeof(double)});
                        commonApply=(MethodInfo)SteamBuild.Verify(m,0x0600981F,"d3c78c6384ed8b6de45ae4e8e9ea51707ab8d4af03782fa234d9530348aa6326");
                        itemDef=a.GetType("coh",true).GetProperty("Definition").GetGetMethod();
                        descriptionGet=a.GetType("bk3",true).GetMethod("a0",Type.EmptyTypes);
                        descriptionSet=a.GetType("bk3",true).GetMethod("i",new[]{typeof(string)});
                        if(crossbowFilter==null||scopeApply==null||itemDef==null||descriptionGet==null||descriptionSet==null)throw new InvalidDataException("Expanded crossbow mapping missing.");
                        originals.Add(crossbowApply);
                        HarmonyInstance.Patch(crossbowApply,postfix:Hook(nameof(ApplyCrossbowExtra)));
                    }
                    Install(m,"bg",settings.CrossbowEnhancementSlots,0x06009BAA,"34a6f37700dac213e1b66b5588d3bf2c80eefa291daed26a2afa837afa9da0db",0x06009BAC,"088e0fc76581eefddb5628b7f46152d2459b488faf5a7a228ca4bafb85086e07",false,originals);
                }
                if(settings.ShotgunEnhancementSlots>1)
                    Install(m,"dmq",settings.ShotgunEnhancementSlots,0x06009980,"e2bfa0e0c2a75e86802dcfc8f13a7d21e1febf2a84dcfd3f7a40de261618b04d",0x06009982,"d584fa922bd30696b7543208429a99ada8ee093f07d6596060b566661528e631",false,originals);
                if(settings.EnergyPistolEnhancementSlots>2)
                    Install(m,"cfm",settings.EnergyPistolEnhancementSlots,0x06009B54,"88a4c997ca8af71006b9e1b4d5196fec35e540727f396ecd5fdfbcfb546d8126",0x06009B56,"1b1a8aedf07471470f9d8d68efcd72937968d1df21f2b90f1f898813c9946d17",false,originals);
                if(settings.MetalArmorEnhancementSlots>3)
                {
                    armorApply=(MethodInfo)SteamBuild.Verify(m,0x06009B7D,"c307f54e54e06f52baba68530e5f5a33a8bcd066b263df36779f1bd8fe7d1ae5");
                    Install(m,"bdd",settings.MetalArmorEnhancementSlots,0x06009B7B,"0cab805fa03682e62708f350145c25f885bcdc3fef51d10217da4c24522db164",0x06009B7C,"b2670d2b26ca909ab04c49aeab871affe8489d4450cbd959ecb7222b09a98624",true,originals);
                }
                var layout=(MethodInfo)SteamBuild.Verify(m,0x0600C466,"946c325436780ef297e5f3bca9c8b485a094b9318b9705e9cd1887f72e792a2c");
                placeSlot=(MethodInfo)SteamBuild.Verify(m,0x0600C467,"db0c4c66a0b89649fd1f21928ce8490109ca7516b6e6bfc86058d41f882f67a7");
                var panel=a.GetType("ahu",true);var emy=a.GetType("emy",true);
                const BindingFlags flags=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance;
                layoutOptional=panel.GetField("d",flags);layoutRecipe=panel.GetField("b",flags);
                var point=placeSlot.GetParameters()[0].ParameterType;
                pointX=point.GetField("X");pointY=point.GetField("Y");pointConstructor=point.GetConstructor(new[]{typeof(int),typeof(int)});
                slotPosition=a.GetType("euz",true).GetMethod("ah",Type.EmptyTypes);
                slotSize=emy.GetMethod("a",BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static,null,Type.EmptyTypes,null);
                sizeWidth=slotSize.ReturnType.GetField("c");sizeHeight=slotSize.ReturnType.GetField("d");
                if(layout.DeclaringType!=panel||layout.Name!="b"||layout.ReturnType!=typeof(void)||layout.GetParameters().Length!=0||
                    placeSlot.DeclaringType!=panel||placeSlot.ReturnType!=typeof(void)||placeSlot.GetParameters()[1].ParameterType!=emy||
                    slotPosition.ReturnType!=point||pointConstructor==null||sizeWidth.FieldType!=typeof(int)||sizeHeight.FieldType!=typeof(int)||
                    !typeof(IList).IsAssignableFrom(layoutOptional.FieldType)||layoutRecipe.FieldType!=a.GetType("cwp",true))
                    throw new InvalidDataException("Unexpected expanded crafting UI layout mapping.");
                originals.Add(layout);HarmonyInstance.Patch(layout,postfix:Hook(nameof(PositionExtraSlots)));
                Log.LogInfo("Additional enhancement slots installed.");
            }
            catch(Exception error)
            {
                foreach(var original in originals)HarmonyInstance.Unpatch(original,HarmonyPatchType.All,HarmonyInstance.Id);
                limits.Clear();CrossbowExpanded=false;
                Log.LogError("Additional enhancement slots not enabled: "+error);
            }
        }
        private void Install(Module m,string type,int maximum,int ctorToken,string ctorHash,int buildToken,string buildHash,bool armor,List<MethodBase> originals)
        {
            var ctor=(ConstructorInfo)SteamBuild.Verify(m,ctorToken,ctorHash);
            var build=(MethodInfo)SteamBuild.Verify(m,buildToken,buildHash);
            if(ctor.DeclaringType.FullName!=type||ctor.GetParameters().Length!=0||build.DeclaringType!=ctor.DeclaringType||build.Name!="by"||build.ReturnType.FullName!="coh"||
                !build.GetParameters().Select(p=>p.ParameterType.FullName).SequenceEqual(new[]{"efk",typeof(Dictionary<,>).MakeGenericType(typeof(string),m.Assembly.GetType("coh",true)).FullName,"System.String&"}))
                throw new InvalidDataException("Unexpected recipe mapping: "+type);
            limits.Add(ctor.DeclaringType,maximum);
            originals.Add(ctor);HarmonyInstance.Patch(ctor,postfix:Hook(nameof(AddSlots)));
            originals.Add(build);HarmonyInstance.Patch(build,prefix:new HarmonyMethod(typeof(EnhancementSlotsPlugin).GetMethod(nameof(Validate),BindingFlags.Static|BindingFlags.NonPublic).MakeGenericMethod(build.ReturnType)),transpiler:Hook(armor?nameof(ExpandArmor):type=="bg"?nameof(ExpandCrossbow):nameof(Expand)));
            if(type=="bg"&&CrossbowExpanded)HarmonyInstance.Patch(build,postfix:Hook(nameof(CrossbowDescription)));
        }
        private static void PositionExtraSlots(object __instance)
        {
            var recipe=layoutRecipe.GetValue(__instance);
            if(recipe==null||!limits.ContainsKey(recipe.GetType()))return;
            var list=(IList)layoutOptional.GetValue(__instance);
            if(list.Count<=3)return;
            // Vanilla registers only the first three optional controls. Reuse its
            // native slot-placement helper, centering the extra row beneath them.
            var middle=slotPosition.Invoke(list[1],null);
            var right=slotPosition.Invoke(list[2],null);
            var size=slotSize.Invoke(null,null);
            int w=(int)sizeWidth.GetValue(size),h=(int)sizeHeight.GetValue(size);
            int center=(int)pointX.GetValue(middle)+w/2;
            int step=(int)pointX.GetValue(right)-(int)pointX.GetValue(middle);
            int y=(int)pointY.GetValue(middle)+h/2+Math.Max(h+4,step);
            int count=list.Count-3;
            for(int i=0;i<count;i++)
                placeSlot.Invoke(__instance,new[]{pointConstructor.Invoke(new object[]{center+(2*i-count+1)*step/2,y}),list[i+3]});
        }
        private static HarmonyMethod Hook(string name)=>new HarmonyMethod(typeof(EnhancementSlotsPlugin).GetMethod(name,BindingFlags.Static|BindingFlags.NonPublic));
        private static void AddSlots(object __instance)
        {
            var type=__instance.GetType();
            if(!limits.TryGetValue(type,out var maximum))return;
            int original=type.FullName=="bdd"?3:type.FullName=="dmq"?1:2;
            var table=(IDictionary)slots.Invoke(__instance,null);
            if(!table.Contains("enhancement1")||!table.Contains("enhancement"+original)||!(bool)optional.GetValue(table["enhancement"+original]))
                throw new InvalidDataException("Unexpected native enhancement slots.");
            for(int i=original+1;i<=maximum;i++)table.Add("enhancement"+i,clone.Invoke(table["enhancement"+original],null));
            if(type.FullName=="bg"&&CrossbowExpanded)
            {
                var accepted=new[]{"crossbowSuperString","crossbowReloader","rapidReloader","scope","anatomicallyAwareScope","highResolutionDigitalScope","reflexSight","laserSight"};
                for(int i=1;i<=maximum;i++)filter.SetValue(table["enhancement"+i],crossbowFilter.Invoke(new object[]{accepted,15}));
            }
        }
        private static bool Validate<T>(object __instance,IDictionary __1,ref string __2,ref T __result) where T:class
        {
            if(__1==null||!limits.TryGetValue(__instance.GetType(),out var maximum))return true;
            bool armor=__instance.GetType().FullName=="bdd";
            var table=(IDictionary)slots.Invoke(__instance,null);
            var seen=new HashSet<object>();
            for(int i=1;i<=maximum;i++)
            {
                string key="enhancement"+i;
                var part=__1[key];if(part==null)continue;
                if(!component.IsInstanceOfType(part)||!(bool)match.Invoke(filter.GetValue(table[key]),new[]{part}))
                {__2="Incompatible enhancement.";__result=null;return false;}
                var def=definition.Invoke(part,null);
                string family=__instance.GetType().FullName;
                object group=family=="bg"&&CrossbowExpanded?CrossbowGroup((string)technical.Invoke(def,null)):
                    (family=="dmq"||family=="cfm")?technical.Invoke(def,null):kind.Invoke(def,null);
                if(!armor&&!seen.Add(group))
                {__2="Cannot use multiple enhancements of the same type.";__result=null;return false;}
            }
            return true;
        }
        private static T[] Parts<T>(object recipe,IDictionary items) where T:class
        {
            var result=new T[limits[recipe.GetType()]];
            for(int i=0;i<result.Length;i++)result[i]=items["enhancement"+(i+1)] as T;
            return result;
        }
        private static IEnumerable<CodeInstruction> Expand(IEnumerable<CodeInstruction> instructions)
        {
            var code=instructions.ToList();
            var matches=code.Select((ins,i)=>new{c=ins,i}).Where(x=>x.c.opcode==OpCodes.Newarr&&Equals(x.c.operand,component)).ToArray();
            if(matches.Length!=1)throw new InvalidDataException("Unexpected enhancement array count.");
            int start=matches[0].i-1;
            int original=code[start].opcode==OpCodes.Ldc_I4_1?1:2;
            int length=2+4*original;
            var c=code.Skip(start).Take(length).ToArray();
            if(c.Length!=length||c[0].opcode!=(original==1?OpCodes.Ldc_I4_1:OpCodes.Ldc_I4_2)||c[1].opcode!=OpCodes.Newarr||c[2].opcode!=OpCodes.Dup||c[3].opcode!=OpCodes.Ldc_I4_0||
                !IsLocal(c[4])||c[5].opcode!=OpCodes.Stelem_Ref||(original==2&&(c[6].opcode!=OpCodes.Dup||c[7].opcode!=OpCodes.Ldc_I4_1||!IsLocal(c[8])||c[9].opcode!=OpCodes.Stelem_Ref))||
                c.Skip(1).Any(x=>x.labels.Count!=0||x.blocks.Count!=0))
                throw new InvalidDataException("Unexpected native enhancement construction.");
            var first=new CodeInstruction(OpCodes.Ldarg_0);first.labels.AddRange(c[0].labels);first.blocks.AddRange(c[0].blocks);
            code.RemoveRange(start,length);
            code.InsertRange(start,new[]{first,new CodeInstruction(OpCodes.Ldarg_2),new CodeInstruction(OpCodes.Call,typeof(EnhancementSlotsPlugin).GetMethod(nameof(Parts),BindingFlags.Static|BindingFlags.NonPublic).MakeGenericMethod(component))});
            return code;
        }
        // The verified crossbow recipe uses two hard-coded locals for both
        // attachment application and its name/artwork flags. Read all slots
        // before calculating damage, and select its single native scope.
        private static IEnumerable<object> CrossbowParts(IDictionary items)
        {
            for(int i=1;i<=5;i++)
            {
                var part=items["enhancement"+i];
                if(part!=null)yield return part;
            }
        }
        private static string CrossbowTech(object part)=>(string)technical.Invoke(definition.Invoke(part,null),null);
        private static T CrossbowKind<T>(IDictionary items,int k) where T:class
        {
            var parts=CrossbowParts(items).Where(p=>Convert.ToInt32(kind.Invoke(definition.Invoke(p,null),null))==k);
            if(k==16&&CrossbowExpanded)
            {
                parts=parts.Where(p=>CrossbowTech(p)!="laserSight").OrderBy(p=>CrossbowTech(p)=="reflexSight"?1:0);
            }
            return parts.FirstOrDefault() as T;
        }
        private static void ApplyCrossbowExtra(object __0,object __1)
        {
            if(__1==null)return;
            string tech=CrossbowTech(__1);
            if(tech=="laserSight"&&Convert.ToInt32(kind.Invoke(definition.Invoke(__1,null),null))!=16)
                scopeApply.Invoke(scopeConvert.Invoke(null,new[]{__1}),new[]{__0,(object)1.0});
            else if(tech=="rapidReloader"&&!(bool)commonApply.Invoke(null,new object[]{__0,__1,new List<string>()}))
                throw new InvalidDataException("Native rapid reloader application failed.");
        }
        private static void CrossbowDescription(object __result,IDictionary __1)=>DescribeCrossbowExtras(__result,__1);
        private static void DescribeCrossbowExtras(object weapon,IDictionary items)
        {
            if(!CrossbowExpanded||weapon==null)return;
            var def=itemDef.Invoke(weapon,null);
            string description=(string)descriptionGet.Invoke(def,null);
            foreach(var part in CrossbowParts(items))
            {
                string tech=CrossbowTech(part);
                if(tech=="laserSight")description+=" It is equipped with a laser sight.";
                else if(tech=="rapidReloader")description+=" It has a rapid reloader.";
                else if(tech=="reflexSight"&&CrossbowParts(items).Any(p=>CrossbowGroup(CrossbowTech(p))=="scope"))
                    description+=" It is equipped with a reflex sight.";
            }
            descriptionSet.Invoke(def,new object[]{description});
        }
        private static bool CrossbowHasKind(IDictionary items,int k)=>CrossbowKind<object>(items,k)!=null;
        private static bool CrossbowHasReflex(IDictionary items)=>CrossbowParts(items).Any(p=>CrossbowTech(p)=="reflexSight")&&(!CrossbowExpanded||!CrossbowParts(items).Any(p=>CrossbowGroup(CrossbowTech(p))=="scope"));
        private static int CrossbowCount(IDictionary items)=>CrossbowParts(items).Count();
        private static void ApplyCrossbowAll(object recipe,object weapon,IDictionary items,ref float multiplier,ref string error)
        {
            foreach(var part in CrossbowParts(items))
            {
                var args=new object[]{weapon,part,multiplier,error};
                crossbowApply.Invoke(recipe,args);
                multiplier=(float)args[2];error=(string)args[3];if(error!=null)break;
            }
        }
        private static IEnumerable<CodeInstruction> ExpandCrossbow(IEnumerable<CodeInstruction> instructions)
        {
            var c=instructions.ToList();
            // Instruction positions are pinned by the exact verified IL hash.
            if(c.Count!=461||c[121].opcode!=OpCodes.Ldloc_1||c[215].opcode!=OpCodes.Ldarg_1||
                c[330].opcode!=OpCodes.Ldloc_1||c[341].opcode!=OpCodes.Ldloc_S||
                c[432].opcode!=OpCodes.Ldloc_1||c[436].opcode!=OpCodes.Ldloc_S)
                throw new InvalidDataException("Unexpected crossbow enhancement instructions: "+c.Count);
            MethodInfo H(string n)=>typeof(EnhancementSlotsPlugin).GetMethod(n,BindingFlags.Static|BindingFlags.NonPublic);
            void Replace(int start,int end,params CodeInstruction[] replacement)
            {
                var removed=c.Skip(start).Take(end-start).ToArray();
                if(removed.Any(i=>i.blocks.Count!=0))throw new InvalidDataException("Unexpected crossbow exception block.");
                replacement[0].labels.AddRange(removed[0].labels);
                c.RemoveRange(start,end-start);c.InsertRange(start,replacement);
            }
            // Apply replacements back-to-front so original indices stay valid.
            var done=c[433].operand;
            Replace(432,436,new CodeInstruction(OpCodes.Ldarg_2),new CodeInstruction(OpCodes.Call,H(nameof(CrossbowCount))),new CodeInstruction(OpCodes.Ldc_I4_2),new CodeInstruction(OpCodes.Blt,done));
            var storeScope=new CodeInstruction(c[340].opcode,c[340].operand);
            Replace(330,341,new CodeInstruction(OpCodes.Ldarg_2),new CodeInstruction(OpCodes.Ldc_I4_S,(sbyte)16),new CodeInstruction(OpCodes.Call,H(nameof(CrossbowKind)).MakeGenericMethod(component)),storeScope);
            CodeInstruction Copy(int index)=>new CodeInstruction(c[index].opcode,c[index].operand);
            Replace(121,215,
                new CodeInstruction(OpCodes.Ldarg_2),new CodeInstruction(OpCodes.Ldc_I4_S,(sbyte)16),new CodeInstruction(OpCodes.Call,H(nameof(CrossbowHasKind))),Copy(139),
                new CodeInstruction(OpCodes.Ldarg_2),new CodeInstruction(OpCodes.Call,H(nameof(CrossbowHasReflex))),Copy(159),
                new CodeInstruction(OpCodes.Ldarg_2),new CodeInstruction(OpCodes.Ldc_I4_S,(sbyte)15),new CodeInstruction(OpCodes.Call,H(nameof(CrossbowHasKind))),
                new CodeInstruction(OpCodes.Ldarg_2),new CodeInstruction(OpCodes.Ldc_I4_S,(sbyte)14),new CodeInstruction(OpCodes.Call,H(nameof(CrossbowHasKind))),Copy(196),
                Copy(197),Copy(198),new CodeInstruction(OpCodes.Ldarg_0),Copy(202),new CodeInstruction(OpCodes.Ldarg_2),Copy(204),new CodeInstruction(OpCodes.Ldarg_3),new CodeInstruction(OpCodes.Call,H(nameof(ApplyCrossbowAll))));
            // The native two-slot duplicate-kind gate is redundant: the prefix
            // validates every slot and enforces the selected compatibility groups.
            if(CrossbowExpanded)
            {
                if(c[20].opcode!=OpCodes.Ldloc_1||c[21].opcode!=OpCodes.Brfalse||c[30].opcode!=OpCodes.Bne_Un)
                    throw new InvalidDataException("Unexpected native crossbow duplicate gate.");
                var branch=new CodeInstruction(OpCodes.Br,c[21].operand);
                Replace(20,35,branch);
            }
            return c;
        }
        private static bool IsLocal(CodeInstruction c)=>c.opcode==OpCodes.Ldloc||c.opcode==OpCodes.Ldloc_S||c.opcode==OpCodes.Ldloc_0||c.opcode==OpCodes.Ldloc_1||c.opcode==OpCodes.Ldloc_2||c.opcode==OpCodes.Ldloc_3;
        private static IEnumerable<CodeInstruction> ExpandArmor(IEnumerable<CodeInstruction> instructions)
        {
            var c=instructions.ToList();
            var hits=c.Where(x=>x.opcode==OpCodes.Call&&Equals(x.operand,armorApply)).ToArray();
            if(hits.Length!=3)throw new InvalidDataException("Unexpected armor enhancement application.");
            int end=c.IndexOf(hits[2]);
            var block=c.Skip(end-11).Take(12).ToArray();
            var key=block[3];
            if(block.Length!=12||block[0].opcode!=OpCodes.Ldarg_0||block[1].opcode!=OpCodes.Ldarg_1||block[2].opcode!=OpCodes.Ldarg_2||
                key.opcode!=OpCodes.Ldsfld||!(key.operand is FieldInfo f)||f.DeclaringType.FullName!="bdd"||f.Name!="e"||
                block.Any(x=>x.labels.Count!=0||x.blocks.Count!=0))
                throw new InvalidDataException("Unexpected armor enhancement block.");
            int maximum=limits[armorApply.DeclaringType];
            for(int i=4;i<=maximum;i++)
            {
                var more=block.Select(x=>new CodeInstruction(x.opcode,x.operand)).ToArray();
                more[3].opcode=OpCodes.Ldstr;more[3].operand="enhancement"+i;
                c.InsertRange(end+1,more);end+=more.Length;
            }
            return c;
        }
    }
}
