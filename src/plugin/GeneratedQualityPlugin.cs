using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BepInEx;
using BepInEx.NET.Common;
using HarmonyLib;

namespace UnderrailBalance.Plugin
{
    [BepInPlugin("underrailbalance.generatedquality","Underrail Balance: Random Item Quality","0.1.0")]
    public sealed class GeneratedQualityPlugin:BasePlugin
    {
        private static int percent,min,max;
        public override void Load()
        {
            MethodInfo primary=null,secondary=null,direct=null;
            try
            {
                var path=Path.Combine(Paths.ConfigPath,FishingSettings.FileName);
                if(!File.Exists(path))return;
                Dictionary<string,int> profile;
                using(var stream=File.OpenRead(path))profile=FishingSettings.ReadFor(stream,"generatedQuality");
                if(!profile.ContainsKey("generatedQualityPercent")&&!profile.ContainsKey("generatedQualityMin")&&!profile.ContainsKey("generatedQualityMax"))return;
                percent=profile.TryGetValue("generatedQualityPercent",out var p)?p:100;
                min=profile.TryGetValue("generatedQualityMin",out var l)?l:1;
                max=profile.TryGetValue("generatedQualityMax",out var h)?h:300;
                if(percent==100&&!profile.ContainsKey("generatedQualityMin")&&!profile.ContainsKey("generatedQualityMax"))return;
                var module=SteamBuild.Resolve(Paths.ExecutablePath).GetDamage.Module;
                primary=Map(module,0x06002D36,"dbf42040d3aa847dcf25e97197ff73185b4667136d7d70c69ff1f4dca4d01452",1);
                secondary=Map(module,0x06002D37,"3e413e0ed179ab697b12be102bb613df90800bb1d52442a885b722b13f9199f7",2);
                direct=Map(module,0x06002EF3,"4b493af08b815938712ddc5335a40a049a26d601f8831663a5888e6b4db8d577",1,"a64");
                HarmonyInstance.Patch(direct,postfix:new HarmonyMethod(typeof(GeneratedQualityPlugin).GetMethod(nameof(Primary),BindingFlags.Static|BindingFlags.NonPublic)));
                HarmonyInstance.Patch(primary,postfix:new HarmonyMethod(typeof(GeneratedQualityPlugin).GetMethod(nameof(Primary),BindingFlags.Static|BindingFlags.NonPublic)));
                HarmonyInstance.Patch(secondary,postfix:new HarmonyMethod(typeof(GeneratedQualityPlugin).GetMethod(nameof(Secondary),BindingFlags.Static|BindingFlags.NonPublic)));
                Log.LogInfo("Random quality generation overrides installed.");
            }
            catch(Exception e)
            {
                if(direct!=null)HarmonyInstance.Unpatch(direct,HarmonyPatchType.All,HarmonyInstance.Id);
                if(primary!=null)HarmonyInstance.Unpatch(primary,HarmonyPatchType.All,HarmonyInstance.Id);
                if(secondary!=null)HarmonyInstance.Unpatch(secondary,HarmonyPatchType.All,HarmonyInstance.Id);
                Log.LogError("Random quality generation overrides not enabled: "+e);
            }
        }
        private static MethodInfo Map(Module module,int token,string hash,int count,string owner="y8")
        {
            var method=SteamBuild.Verify(module,token,hash) as MethodInfo;
            if(method==null||method.DeclaringType.FullName!=owner||method.Name!="a"||!method.IsStatic||method.ReturnType!=typeof(int)||method.GetParameters().Length!=count)
                throw new InvalidDataException("Unexpected quality generator mapping.");
            foreach(var parameter in method.GetParameters())if(parameter.ParameterType!=typeof(int))throw new InvalidDataException("Unexpected quality generator parameter.");
            return method;
        }
        internal static int Adjust(int value,int multiplier,int lower,int upper)
            =>(int)Math.Min(upper,Math.Max(lower,Math.Round(value*(double)multiplier/100,MidpointRounding.AwayFromZero)));
        private static void Primary(ref int __result){__result=Adjust(__result,percent,min,max);}
        // The secondary variation already takes the scaled primary quality as its input.
        // Bound the result without multiplying again.
        private static void Secondary(ref int __result){__result=Adjust(__result,100,min,max);}
    }
}