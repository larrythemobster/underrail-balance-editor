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
    [BepInPlugin("underrailbalance.respawn","Underrail Balance: Timed creature respawn","0.1.0")]
    public sealed class RespawnPlugin:BasePlugin
    {
        private static FieldInfo template;
        private static MethodInfo character,identity,persistent,getActor;
        public override void Load()
        {
            MethodInfo original=null;
            try
            {
                var path=Path.Combine(Paths.ConfigPath,FishingSettings.FileName);
                if(!File.Exists(path))return;
                Dictionary<string,int> rules;
                using(var stream=File.OpenRead(path))rules=FishingSettings.ReadFor(stream,"disableTimedRespawns");
                if(!rules.TryGetValue("disableTimedRespawns",out var enabled)||enabled!=1)return;
                Install(HarmonyInstance,SteamBuild.Resolve(Paths.ExecutablePath).GetDamage.Module,out original);
                Log.LogInfo("Ordinary timed character respawns disabled. Scripted spawns and globally tracked characters are unchanged.");
            }
            catch(Exception e)
            {
                if(original!=null)HarmonyInstance.Unpatch(original,HarmonyPatchType.All,HarmonyInstance.Id);
                Log.LogError("Timed respawn patch not enabled: "+e);
            }
        }
        internal static void Install(Harmony harmony,Module module,out MethodInfo original)
        {
            original=null;
            var a=module.Assembly;
            var target=SteamBuild.Verify(module,0x060054B6,"5a586c2af2e16ed6ac8243bc44e2e873bd62e02df6acae60a12721fce4d19e40") as MethodInfo;
            template=a.GetType("c4k",true).GetField("a");
            character=template.FieldType.GetMethods().Single(m=>m.Name=="GetAspect"&&m.IsGenericMethodDefinition&&m.GetGenericArguments().Length==1&&m.GetParameters().Length==0).MakeGenericMethod(a.GetType("amc",true));
            getActor=a.GetType("amc",true).GetMethod("aa",Type.EmptyTypes);
            identity=a.GetType("efk",true).GetMethod("ab",Type.EmptyTypes);
            persistent=a.GetType("bp5",true).GetMethod("a",new[]{typeof(string)});
            if(target==null||target.IsStatic||target.DeclaringType.FullName!="bl1"||target.Name!="a"||target.ReturnType!=typeof(void)||
                !target.GetParameters().Select(p=>p.ParameterType.FullName).SequenceEqual(new[]{"c1a","doq"})||
                template.FieldType.FullName!="b0b"||getActor==null||getActor.ReturnType.FullName!="efk"||identity==null||identity.ReturnType!=typeof(string)||persistent==null||persistent.ReturnType!=typeof(bool))
                throw new InvalidDataException("Unexpected timed respawn mapping.");
            var local=target.GetMethodBody().LocalVariables.Single(v=>v.LocalIndex==5);
            if(local.LocalType!=template.DeclaringType)throw new InvalidDataException("Unexpected respawn local.");
            original=target;
            harmony.Patch(target,transpiler:new HarmonyMethod(typeof(RespawnPlugin).GetMethod(nameof(Rewrite),BindingFlags.Static|BindingFlags.NonPublic)));
        }
        internal static bool Due(bool due,object respawner)
        {
            if(!due||respawner==null)return due;
            try
            {
                var source=template.GetValue(respawner);
                if(source==null)return due;
                var aspect=character.Invoke(source,null);
                if(aspect==null)return due;
                var actor=getActor.Invoke(aspect,null);
                if(actor==null)return due;
                var id=(string)identity.Invoke(actor,null);
                return (bool)persistent.Invoke(null,new object[]{id});
            }
            catch{return due;}
        }
        private static IEnumerable<CodeInstruction> Rewrite(IEnumerable<CodeInstruction> instructions)
        {
            var code=instructions.ToList();
            var compare=typeof(TimeSpan).GetMethod("op_GreaterThanOrEqual",new[]{typeof(TimeSpan),typeof(TimeSpan)});
            var hits=code.Where(x=>x.opcode==OpCodes.Call&&Equals(x.operand,compare)).ToArray();
            if(hits.Length!=1)throw new InvalidDataException("Unexpected timed respawn comparison.");
            var i=code.IndexOf(hits[0]);
            if(i+1>=code.Count||code[i+1].opcode!=OpCodes.Brfalse||code[i+1].labels.Count!=0||code[i+1].blocks.Count!=0)
                throw new InvalidDataException("Unexpected timed respawn gate.");
            // Only suppress the expiry test for ordinary character templates. Do not
            // delete timers or alter the later script/global-death handling.
            code.Insert(i+1,new CodeInstruction(OpCodes.Ldloc_S,(byte)5));
            code.Insert(i+2,new CodeInstruction(OpCodes.Call,typeof(RespawnPlugin).GetMethod(nameof(Due),BindingFlags.Static|BindingFlags.NonPublic)));
            return code;
        }
    }
}
