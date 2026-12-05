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
    [BepInPlugin("underrailbalance.attachments","Underrail Balance: Attachment Tuning","0.1.0")]
    public sealed class AttachmentTuningPlugin:BasePlugin
    {
        private static Dictionary<string,int> rules;
        private static MethodInfo definition,technical;
        private static FieldInfo[] scopeFields;
        private static readonly Dictionary<int,string> MagazineKeys=new Dictionary<int,string>
        {
            {0x06009BA0,"attachmentPistolMagazinePercent"},{0x06009B71,"attachmentSmgMagazinePercent"},
            {0x06009B10,"attachmentRifleMagazinePercent"},{0x06009B91,"attachmentSniperMagazinePercent"}
        };
        public override void Load()
        {
            var installed=new List<MethodBase>();
            try
            {
                var path=Path.Combine(Paths.ConfigPath,FishingSettings.FileName);
                if(!File.Exists(path))return;
                using(var input=File.OpenRead(path))rules=FishingSettings.ReadFor(input,"attachment");
                if(!rules.Keys.Any(k=>k.StartsWith("attachment",StringComparison.Ordinal)))return;
                var module=SteamBuild.Resolve(Paths.ExecutablePath).GetDamage.Module;
                var common=Map(module,0x0600981F,"d3c78c6384ed8b6de45ae4e8e9ea51707ab8d4af03782fa234d9530348aa6326","c4r",3,true,typeof(bool));
                var pistol=Map(module,0x06009BA0,"f07bf9d4915b695ebe4e7361e87f67011e63764179da36c678aa79afcf29813f","ezh",3,false,typeof(void));
                var smg=Map(module,0x06009B71,"6b64299b10615641d30f77eab3f3a2c1a0e174c6acbca242dbef7b0b98f1d028","d81",3,false,typeof(void));
                var rifle=Map(module,0x06009B10,"c918fc7a6a827a5389ce0756548bade314d21faeb282283eb8a1c3d0bc9bb42a","dp",4,false,typeof(void));
                var sniper=Map(module,0x06009B91,"44ac6be12b5fca0d8de2b27bd8ef95756c509bd8b6d8612ec9572391a25af78b","coo",5,false,typeof(void));
                var scopeType=module.Assembly.GetType("e6l",true);
                var scope=Map(module,0x0600979E,"f539de1ad4a5a0dde9a5d0d80f1ae4108e87f67150628a91c6e9e662ac135a9a","e6l",1,true,scopeType);
                var component=module.Assembly.GetType("fv",true);
                definition=component.GetMethod("fu",BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,null,Type.EmptyTypes,null);
                technical=SteamBuild.Verify(module,0x060089E2,"fd07f583ce562732939acc7ca4bf71fde94f54d60d69ef0d5fa732243df7c8be") as MethodInfo;
                scopeFields=new[]{"a","b","c","d"}.Select(n=>scopeType.GetField(n,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic)).ToArray();
                if(definition==null||definition.ReturnType.FullName!="a1k"||technical==null||technical.ReturnType!=typeof(string)||!technical.DeclaringType.IsAssignableFrom(definition.ReturnType)||scope.GetParameters()[0].ParameterType!=component||scopeFields.Any(f=>f==null||f.FieldType!=typeof(double)))
                    throw new InvalidDataException("Unexpected scope mapping.");
                var flags=BindingFlags.Static|BindingFlags.NonPublic;
                foreach(var method in new[]{common,pistol,smg,rifle,sniper})
                {
                    installed.Add(method);
                    HarmonyInstance.Patch(method,transpiler:new HarmonyMethod(typeof(AttachmentTuningPlugin).GetMethod(nameof(Rewrite),flags)));
                }
                installed.Add(scope);
                HarmonyInstance.Patch(scope,postfix:new HarmonyMethod(typeof(AttachmentTuningPlugin).GetMethod(nameof(Scope),flags)));
                Log.LogInfo("Native attachment tuning installed.");
            }
            catch(Exception e)
            {
                foreach(var method in installed)HarmonyInstance.Unpatch(method,HarmonyPatchType.All,HarmonyInstance.Id);
                Log.LogError("Attachment tuning not enabled: "+e);
            }
        }
        private static MethodInfo Map(Module module,int token,string hash,string owner,int count,bool isStatic,Type result)
        {
            var m=SteamBuild.Verify(module,token,hash) as MethodInfo;
            if(m==null||m.DeclaringType.FullName!=owner||m.Name!="a"||m.IsStatic!=isStatic||m.ReturnType!=result||m.GetParameters().Length!=count)
                throw new InvalidDataException("Unexpected attachment mapping.");
            return m;
        }
        private static int Get(string key,int fallback)=>rules.TryGetValue(key,out int v)?v:fallback;
        private static double Scale(double value,string key)=>value*Get(key,100)/100.0;
        private static void Scope(object __0,object __result)
        {
            if(__0==null||__result==null)return;
            var def=definition.Invoke(__0,null);
            if(def==null)return;
            string id=(string)technical.Invoke(def,null);
            string[] keys;
            switch(id)
            {
                case "laserSight":keys=new[]{"attachmentLaserPrecisionPercent",null,null,null};break;
                case "scope":keys=new[]{"attachmentScopePrecisionPercent","attachmentScopeCritPercent",null,null};break;
                case "anatomicallyAwareScope":keys=new[]{null,null,"attachmentAnatomicalCritDamagePercent",null};break;
                case "highResolutionDigitalScope":keys=new[]{null,"attachmentDigitalCritPercent",null,null};break;
                case "reflexSight":keys=new[]{"attachmentReflexPrecisionPercent","attachmentReflexCritPercent",null,"attachmentReflexFocusPercent"};break;
                default:return;
            }
            for(int i=0;i<keys.Length;i++)if(keys[i]!=null&&rules.ContainsKey(keys[i]))scopeFields[i].SetValue(__result,Scale((double)scopeFields[i].GetValue(__result),keys[i]));
            // These scope types have no native precision bonus to multiply.
            string added=id=="anatomicallyAwareScope"?"attachmentAnatomicalPrecisionBonus":id=="highResolutionDigitalScope"?"attachmentDigitalPrecisionBonus":null;
            if(added!=null&&rules.TryGetValue(added,out int points))
                scopeFields[0].SetValue(__result,(double)scopeFields[0].GetValue(__result)+points/100.0);
        }
        private static float? Magazine(float? value,int percent)=>value.HasValue?(float?)(percent/100f):value;
        private static float? BipodPrecision(float? value,int percent)=>value.HasValue?(float?)(value.Value*percent/100f):value;
        private static int? BipodAp(int? value,int percent)=>value.HasValue?(int?)Math.Round(value.Value*percent/100.0,MidpointRounding.AwayFromZero):value;
        private static double? Compensator(double? value,int percent)=>value.HasValue?(double?)(value.Value*percent/100.0):value;
        private static IEnumerable<CodeInstruction> Rewrite(IEnumerable<CodeInstruction> input,MethodBase original)
        {
            int token=original.MetadataToken;
            var result=new List<CodeInstruction>();
            string property=null;
            int magazine=0,bipodAp=0,bipodPrecision=0,compensator=0,smart=0,rapid=0,chance=0,muzzle=0;
            foreach(var i in input)
            {
                if(i.opcode==OpCodes.Ldstr)property=i.operand as string;
                if(token==0x0600981F)
                {
                    if(i.opcode==OpCodes.Ldc_R8)
                    {
                        double native=(double)i.operand;
                        if(native==0.15||native==0.003){smart++;i.operand=Scale(native,"attachmentSmartPercent");}
                        else if(native==0.2){rapid++;i.operand=Get("attachmentRapidApPercent",20)/100.0;}
                        else if(native==0.25){chance++;i.operand=Get("attachmentRapidChancePercent",25)/100.0;}
                    }
                    if(i.opcode==OpCodes.Ldc_I4_2){muzzle++;i.opcode=OpCodes.Ldc_I4;i.operand=Get("attachmentMuzzleRounds",2);}
                }
                result.Add(i);
                var called=i.operand as MethodInfo;
                if((i.opcode!=OpCodes.Callvirt&&i.opcode!=OpCodes.Call)||called==null||called.Name!="GetPrimitivePropertyValue")continue;
                string key=null,helper=null;
                if(property=="MagazineCapacityModifier"&&MagazineKeys.TryGetValue(token,out key)){magazine++;helper=nameof(Magazine);}
                else if(property=="PrecisionBonus"&&(token==0x06009B10||token==0x06009B91)){bipodPrecision++;key="attachmentBipodPrecisionPercent";helper=nameof(BipodPrecision);}
                else if(property=="ApModifier"&&(token==0x06009B10||token==0x06009B91)){bipodAp++;key="attachmentBipodApPercent";helper=nameof(BipodAp);}
                else if(property=="BurstPrecisionBonus"&&token==0x0600981F){compensator++;key="attachmentCompensatorPercent";helper=nameof(Compensator);}
                if(helper!=null&&rules.TryGetValue(key,out int value))
                {
                    var method=typeof(AttachmentTuningPlugin).GetMethod(helper,BindingFlags.Static|BindingFlags.NonPublic);
                    if(called.ReturnType!=method.ReturnType)throw new InvalidDataException("Attachment property return type changed.");
                    result.Add(new CodeInstruction(OpCodes.Ldc_I4,value));
                    result.Add(new CodeInstruction(OpCodes.Call,method));
                }
                property=null;
            }
            if(token==0x0600981F&&(smart!=2||rapid!=1||chance!=1||muzzle!=1||compensator!=1))throw new InvalidDataException("Unexpected common attachment instruction counts.");
            if(MagazineKeys.ContainsKey(token)&&magazine!=1)throw new InvalidDataException("Unexpected magazine instruction count.");
            if((token==0x06009B10||token==0x06009B91)&&(bipodAp!=1||bipodPrecision!=1))throw new InvalidDataException("Unexpected bipod instruction count.");
            return result;
        }
    }
}