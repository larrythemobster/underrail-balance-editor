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
    [BepInPlugin("underrailbalance.devicepower","Underrail Balance: Device power consumption","0.1.0")]
    public sealed class DevicePowerPlugin : BasePlugin
    {
        private static int lantern=100,nightVision=100,energyWeapon=100,coreCapacity=100;
        private static FieldInfo drainItem,drainCost,lanternStart,lanternTick;
        private static MethodInfo definition,technical,abilities,abilityId,nativeNightVisionTick,energyPerShot;
        private static readonly Dictionary<MethodBase,int> sites=new Dictionary<MethodBase,int>();
        private static readonly Dictionary<MethodBase,int> energyReads=new Dictionary<MethodBase,int>();
        private const BindingFlags Instance=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
        public override void Load()
        {
            var installed=new List<MethodBase>();
            try
            {
                var path=Path.Combine(Paths.ConfigPath,FishingSettings.FileName);
                if(!File.Exists(path))return;
                Dictionary<string,int> config;
                using(var stream=File.OpenRead(path))config=FishingSettings.ReadFor(stream,"device");
                lantern=config.TryGetValue("deviceLanternEnergyPercent",out int l)?l:100;
                nightVision=config.TryGetValue("deviceNightVisionEnergyPercent",out int n)?n:100;
                energyWeapon=config.TryGetValue("deviceEnergyWeaponPercent",out int w)?w:100;
                coreCapacity=config.TryGetValue("deviceEnergyCoreCapacityPercent",out int c)?c:100;
                try
                {
                    Dictionary<string,int> costs;
                    using(var stream=File.OpenRead(path))costs=FishingSettings.ReadFor(stream,"attachmentEnergy");
                    EnergyWeaponPower.SmartPercent=costs.TryGetValue("attachmentEnergySmartPercent",out int s)?s:100;
                    EnergyWeaponPower.AmplifierPercent=costs.TryGetValue("attachmentEnergyAmplifierPercent",out int amp)?amp:100;
                    EnergyWeaponPower.PolarizerPercent=costs.TryGetValue("attachmentEnergyPolarizerPercent",out int pol)?pol:100;
                    EnergyWeaponPower.ConverterPercent=costs.TryGetValue("attachmentEnergyConverterPercent",out int conv)?conv:100;
                }
                catch(Exception e){Log.LogWarning("Energy attachment costs unavailable; using native costs: "+e.Message);}
                bool shots=energyWeapon!=100||EnergyWeaponPower.AttachmentsCustomized;
                if(lantern==100&&nightVision==100&&!shots&&coreCapacity==100)return;
                var module=SteamBuild.Resolve(Paths.ExecutablePath).GetDamage.Module;var a=module.Assembly;
                var drain=a.GetType("ead",true);
                drainItem=drain.GetField("a",Instance);drainCost=drain.GetField("b",Instance);
                definition=a.GetType("coh",true).GetMethod("agj",Instance,null,Type.EmptyTypes,null);
                technical=(MethodInfo)SteamBuild.Verify(module,0x060089E2,"fd07f583ce562732939acc7ca4bf71fde94f54d60d69ef0d5fa732243df7c8be");
                abilities=a.GetType("bk3",true).GetMethod("a2",Instance,null,Type.EmptyTypes,null);
                abilityId=a.GetType("aia",true).GetMethod("c",Instance,null,Type.EmptyTypes,null);
                var torch=a.GetType("c5c",true);
                lanternStart=torch.GetField("c",BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static);
                lanternTick=torch.GetField("d",BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static);
                var goggles=a.GetType("sk",true);
                nativeNightVisionTick=goggles.GetMethod("b",BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static,null,new[]{drainItem.FieldType},null);
                if(drainCost.FieldType!=typeof(double)||lanternStart.FieldType!=typeof(double)||lanternTick.FieldType!=typeof(double)||nativeNightVisionTick.ReturnType!=typeof(double))throw new InvalidDataException("Unexpected device power mapping.");
                void Patch(int token,string hash,string owner,int site,string hook,bool postfix=false,int reads=0)
                {
                    var m=(MethodInfo)SteamBuild.Verify(module,token,hash);
                    if(m.DeclaringType.FullName!=owner)throw new InvalidDataException("Unexpected device power owner.");
                    sites.Add(m,site);installed.Add(m);
                    if(site==5)energyReads.Add(m,reads);
                    var h=new HarmonyMethod(typeof(DevicePowerPlugin).GetMethod(hook,BindingFlags.NonPublic|BindingFlags.Static));
                    if(postfix)HarmonyInstance.Patch(m,postfix:h);else HarmonyInstance.Patch(m,transpiler:h);
                }
                if(lantern!=100||nightVision!=100)
                    Patch(0x0600911C,"43dd77b78edb802206a08e0e00777131d95f12dcde60516c25139db50b9a327f","ead",0,nameof(Rewrite));
                if(lantern!=100)
                {
                    Patch(0x0600B318,"e293ac2b1488e8677306fd643ce1013c642327eee2151acf924c2beb73cfefec","c5c",1,nameof(Rewrite));
                    Patch(0x0600B31C,"f2a205b1de1d32cccd01631439d6bf1751754b147f3239f8093ad294d87172d3","c5c",2,nameof(Rewrite));
                }
                if(nightVision!=100)
                {
                    Patch(0x0600B66E,"20200259a6eb79aa5e680355e817532c577f2230561d8fd3d7a484d3a6ccb78c","sk",3,nameof(NightVisionActivation),true);
                    Patch(0x0600B669,"e99e5569a5ef5800cf4492a37efe221a9d79f61785896931bd24439a30f5845d","sk",4,nameof(Rewrite));
                    Patch(0x0600B670,"e249faba5ffc4b4ff1e02dbde46eb5dbd160761bf24cb00c53abbf9244189d3a","sk",4,nameof(Rewrite));
                }
                if(shots||coreCapacity!=100)
                {
                    var maxBattery=EnergyWeaponPower.Bind(module);
                    if(coreCapacity!=100)
                    {
                        installed.Add(maxBattery);
                        HarmonyInstance.Patch(maxBattery,postfix:new HarmonyMethod(typeof(DevicePowerPlugin).GetMethod(nameof(CoreCapacity),BindingFlags.NonPublic|BindingFlags.Static)));
                    }
                }
                if(shots)
                {
                    // Reviewed readers of the stored per-shot energy: fire check, battery
                    // deduction, reload decisions, Stunning Pulse, tooltip and hotbar colour.
                    // Crafting and effect writers still read the native value, so stored stats never compound.
                    energyPerShot=(MethodInfo)SteamBuild.Verify(module,0x0600898D,"4182ce8095586bcd10565a7bb9bbb8787d8ae8018c0061e6bcae468b8ffe9ab3");
                    if(energyPerShot.DeclaringType.FullName!="bke"||energyPerShot.ReturnType!=typeof(double)||energyPerShot.GetParameters().Length!=0)throw new InvalidDataException("Unexpected energy weapon mapping.");
                    Patch(0x06008859,"cfc4f5d689c8c4abb54231550210f751040de7a78ecd2888d0ba92e556eb28b8","eub",5,nameof(Rewrite),reads:1);
                    Patch(0x0600885C,"1fe9d181579a978322373429774115af1eae9d09c07764d3ab1a21c0f0291d5e","eub",5,nameof(Rewrite),reads:2);
                    Patch(0x060018AB,"7256ff889b86f992760b3c6e9ba8834ed381f9bf15fd69ca7958b18cd00cd308","d3k",5,nameof(Rewrite),reads:2);
                    Patch(0x060018AC,"33d17542d948dd21b6ce9b8b71824ca1bb4c78f82a41e9fb452a708ed169459e","d3k",5,nameof(Rewrite),reads:1);
                    Patch(0x060018AF,"d3a6f758d901d061fd2b8ef97667eed1bdc8f5a2fe1189ab31cba74efa735e57","d3k",5,nameof(Rewrite),reads:2);
                    Patch(0x06008363,"80cdb1b5f4c965829d4de0bd1dd5b81b93481805f792d6967fde9515dba1186d","any",5,nameof(Rewrite),reads:1);
                    Patch(0x0600BEF2,"be029b6012a5dd66323e7d15c8a04001554976be4cbf4089e09c6890138abc01","cq4",5,nameof(Rewrite),reads:2);
                    Patch(0x0600C10A,"52b067ae85078f43ab9275d62eb7218cc6b4c968d985304fb1d00c7484fc8d81","b6u",5,nameof(Rewrite),reads:2);
                }
                Log.LogInfo("Device power consumption overrides installed.");
            }
            catch(Exception e)
            {
                foreach(var m in installed)HarmonyInstance.Unpatch(m,HarmonyPatchType.All,HarmonyInstance.Id);
                sites.Clear();energyReads.Clear();Log.LogError("Device power consumption not enabled: "+e);
            }
        }
        private static double Scale(double value,int percent)=>value*percent/100.0;
        private static string ItemId(object item)
        {
            var def=item==null?null:definition.Invoke(item,null);
            return def==null?null:(string)technical.Invoke(def,null);
        }
        private static double EffectiveDrain(object effect)
        {
            double value=(double)drainCost.GetValue(effect);
            var id=ItemId(drainItem.GetValue(effect));
            if(id=="electricTorch")return Scale(value,lantern);
            if(id=="nightvisionGoggles")return Scale(value,nightVision);
            var item=drainItem.GetValue(effect);
            var def=item==null?null:definition.Invoke(item,null);
            if(def!=null&&((IEnumerable)abilities.Invoke(def,null)).Cast<object>().Any(x=>string.Equals((string)abilityId.Invoke(x,null),"nightvision",StringComparison.OrdinalIgnoreCase)))return Scale(value,nightVision);
            return value;
        }
        private static void NightVisionActivation(ref double __result)=>__result=Scale(__result,nightVision);
        private static double NightVisionTick(object item)=>Scale((double)nativeNightVisionTick.Invoke(null,new[]{item}),nightVision);
        private static double LanternPower(double original)=>Scale(original,lantern);
        private static double EnergyPerShot(object weapon)=>Scale(EnergyWeaponPower.AttachmentCost(weapon,(double)energyPerShot.Invoke(weapon,null)),energyWeapon);
        private static void CoreCapacity(object __instance,ref int __result)
        {
            if(__result<=0)return;
            var weapon=EnergyWeaponPower.EnergyDefinition(__instance);
            if(weapon!=null&&EnergyWeaponPower.HasCore(weapon))__result=PistolReadPatch.Scale(__result,coreCapacity);
        }
        private static IEnumerable<CodeInstruction> Rewrite(IEnumerable<CodeInstruction> instructions,MethodBase __originalMethod)
        {
            int site=sites[__originalMethod],count=0;
            var output=new List<CodeInstruction>();
            var flags=BindingFlags.Static|BindingFlags.NonPublic;
            foreach(var i in instructions)
            {
                if(site==0&&i.opcode==OpCodes.Ldfld&&Equals(i.operand,drainCost))
                {
                    i.opcode=OpCodes.Call;i.operand=typeof(DevicePowerPlugin).GetMethod(nameof(EffectiveDrain),flags);count++;
                }
                else if(site==4&&i.opcode==OpCodes.Call&&Equals(i.operand,nativeNightVisionTick))
                {
                    i.operand=typeof(DevicePowerPlugin).GetMethod(nameof(NightVisionTick),flags);count++;
                }
                else if(site==5&&i.opcode==OpCodes.Callvirt&&Equals(i.operand,energyPerShot))
                {
                    i.opcode=OpCodes.Call;i.operand=typeof(DevicePowerPlugin).GetMethod(nameof(EnergyPerShot),flags);count++;
                }
                output.Add(i);
                if((site==1||site==2)&&i.opcode==OpCodes.Ldsfld&&(Equals(i.operand,lanternStart)||Equals(i.operand,lanternTick)))
                {
                    output.Add(new CodeInstruction(OpCodes.Call,typeof(DevicePowerPlugin).GetMethod(nameof(LanternPower),flags)));count++;
                }
            }
            if(count!=(site==5?energyReads[__originalMethod]:site==0||site==1?2:1))throw new InvalidDataException("Unexpected device power reads.");
            return output;
        }
    }
}
