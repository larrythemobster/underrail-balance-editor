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
        private static int lantern=100,nightVision=100;
        private static FieldInfo drainItem,drainCost,lanternStart,lanternTick;
        private static MethodInfo definition,technical,abilities,abilityId,nativeNightVisionTick;
        private static readonly Dictionary<MethodBase,int> sites=new Dictionary<MethodBase,int>();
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
                if(lantern==100&&nightVision==100)return;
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
                void Patch(int token,string hash,string owner,int site,string hook,bool postfix=false)
                {
                    var m=(MethodInfo)SteamBuild.Verify(module,token,hash);
                    if(m.DeclaringType.FullName!=owner)throw new InvalidDataException("Unexpected device power owner.");
                    sites.Add(m,site);installed.Add(m);
                    var h=new HarmonyMethod(typeof(DevicePowerPlugin).GetMethod(hook,BindingFlags.NonPublic|BindingFlags.Static));
                    if(postfix)HarmonyInstance.Patch(m,postfix:h);else HarmonyInstance.Patch(m,transpiler:h);
                }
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
                Log.LogInfo("Device power consumption overrides installed.");
            }
            catch(Exception e)
            {
                foreach(var m in installed)HarmonyInstance.Unpatch(m,HarmonyPatchType.All,HarmonyInstance.Id);
                sites.Clear();Log.LogError("Device power consumption not enabled: "+e);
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
                output.Add(i);
                if((site==1||site==2)&&i.opcode==OpCodes.Ldsfld&&(Equals(i.operand,lanternStart)||Equals(i.operand,lanternTick)))
                {
                    output.Add(new CodeInstruction(OpCodes.Call,typeof(DevicePowerPlugin).GetMethod(nameof(LanternPower),flags)));count++;
                }
            }
            if(count!=(site==0||site==1?2:1))throw new InvalidDataException("Unexpected device power reads.");
            return output;
        }
    }
}
