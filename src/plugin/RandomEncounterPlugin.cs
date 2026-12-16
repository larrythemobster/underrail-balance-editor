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
    [BepInPlugin("underrailbalance.encounters","Underrail Balance: Random encounter minimum chance","0.1.0")]
    public sealed class RandomEncounterPlugin:BasePlugin
    {
        internal const string Key="randomEncounterMinimumChancePercent";
        private static MethodInfo chance;
        private static double minimum;
        public override void Load()
        {
            MethodInfo original=null;
            try
            {
                var path=Path.Combine(Paths.ConfigPath,FishingSettings.FileName);
                if(!File.Exists(path))return;
                Dictionary<string,int> rules;
                using(var stream=File.OpenRead(path))rules=FishingSettings.ReadFor(stream,Key);
                if(!rules.TryGetValue(Key,out var value)||value==0)return;
                Install(HarmonyInstance,SteamBuild.Resolve(Paths.ExecutablePath).GetDamage.Module,value,out original);
                Log.LogInfo("Random encounters roll at least "+value+"%. Higher native chances, encounters switched off at 0%, eligibility, cooldowns and per-area limits are unchanged.");
            }
            catch(Exception e)
            {
                minimum=0;
                if(original!=null)HarmonyInstance.Unpatch(original,HarmonyPatchType.All,HarmonyInstance.Id);
                Log.LogError("Random encounter chance not applied: "+e);
            }
        }
        internal static void Install(Harmony harmony,Module module,int value,out MethodInfo original)
        {
            original=null;
            // d6f.a(cyt,c1a,bfc) runs the native per-zone event roll; ccn.ke is the TriggeringChance getter.
            var roll=SteamBuild.Verify(module,0x06002384,"3080bc1330ed0c8427c9da72dbc772e186282131db3547e80623344b58d5d025") as MethodInfo;
            chance=SteamBuild.Verify(module,0x060061A6,"4f7ef87a3dd3ee52c8b3814746b6c4889b822ec16aee39f17554a42577dcff21") as MethodInfo;
            if(roll==null||roll.IsStatic||roll.DeclaringType.FullName!="d6f"||roll.Name!="a"||roll.ReturnType!=typeof(void)||
                !roll.GetParameters().Select(p=>p.ParameterType.FullName).SequenceEqual(new[]{"cyt","c1a","bfc"})||
                chance==null||chance.IsStatic||chance.DeclaringType.FullName!="ccn"||chance.ReturnType!=typeof(double)||chance.GetParameters().Length!=0||
                chance.DeclaringType.GetProperty("TriggeringChance")?.GetGetMethod()!=chance)
                throw new InvalidDataException("Unexpected random encounter roll mapping.");
            minimum=value/100d;
            original=roll;
            harmony.Patch(roll,transpiler:new HarmonyMethod(typeof(RandomEncounterPlugin).GetMethod(nameof(Rewrite),BindingFlags.Static|BindingFlags.NonPublic)));
        }
        // A native 0 is a quest or state gate (for example Hunter Wolo before the
        // Hopper round-up quest), so it stays off.
        internal static double Effective(double native)=>native<=0?native:Math.Max(native,minimum);
        private static IEnumerable<CodeInstruction> Rewrite(IEnumerable<CodeInstruction> instructions)
        {
            var code=instructions.ToList();
            var hits=code.Where(x=>x.opcode==OpCodes.Callvirt&&Equals(x.operand,chance)).ToArray();
            if(hits.Length!=1)throw new InvalidDataException("Unexpected random encounter chance read count.");
            var i=code.IndexOf(hits[0]);
            if(i+1>=code.Count||code[i+1].labels.Count!=0||code[i+1].blocks.Count!=0)throw new InvalidDataException("Unexpected random encounter comparison.");
            // Only the value compared with Random.NextDouble changes. Event selection,
            // eligibility, Singular/Unique tracking and the zone cooldown stay native.
            code.Insert(i+1,new CodeInstruction(OpCodes.Call,typeof(RandomEncounterPlugin).GetMethod(nameof(Effective),BindingFlags.Static|BindingFlags.NonPublic)));
            return code;
        }
    }
}
