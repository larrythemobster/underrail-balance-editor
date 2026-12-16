using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using BepInEx;
using BepInEx.NET.Common;
using HarmonyLib;

namespace UnderrailBalance.Plugin
{
    [BepInPlugin("underrailbalance.zones","Underrail Balance: Zone Management","0.1.0")]
    public sealed class ZonePlugin : BasePlugin
    {
        private sealed class Choice { internal int Level; }
        private static readonly ConditionalWeakTable<object,Choice> Selected=new ConditionalWeakTable<object,Choice>();
        private static Dictionary<string,int> rules;
        private static MethodInfo factions;
        private static string localeRoot;

        public override void Load()
        {
            string path=Path.Combine(Paths.ConfigPath,ZoneSettings.FileName);
            if(!File.Exists(path))return;
            var targets=new List<MethodInfo>();
            try
            {
                using(var stream=File.OpenRead(path))rules=ZoneSettings.Read(stream);
                if(rules.Count==0)return;
                var module=SteamBuild.Resolve(Paths.ExecutablePath).GetDamage.Module;
                var zone=module.Assembly.GetType("c1a",true);
                localeRoot=Path.GetFullPath(Path.Combine(Path.GetDirectoryName(Paths.ExecutablePath),@"data\maps\locale\static"));
                var level=module.Assembly.GetType("TimelapseVertigo.Rules.Locale.ZoneControlLevel",true);
                if(Enum.GetUnderlyingType(level)!=typeof(int)||!Enum.GetNames(level).SequenceEqual(ZoneSettings.Levels)||
                    !Enum.GetValues(level).Cast<object>().Select(Convert.ToInt32).SequenceEqual(Enumerable.Range(0,ZoneSettings.Levels.Length)))
                    throw new InvalidDataException("Unexpected native zone levels.");
                MethodInfo Verify(int token,string hash,string type,string name,bool isStatic,Type result,params Type[] args)
                {
                    var method=SteamBuild.Verify(module,token,hash) as MethodInfo;
                    if(method==null||method.DeclaringType.FullName!=type||method.Name!=name||method.IsStatic!=isStatic||
                        method.ReturnType!=result||!method.GetParameters().Select(p=>p.ParameterType).SequenceEqual(args))
                        throw new InvalidDataException("Unexpected zone mapping: "+name);
                    return method;
                }
                var load=Verify(0x06001153,"6add8b230e3b72f90a1e26a51cb832b9ce261025c95e3f3b281705d4af49e52b","c1a","a",true,zone,typeof(string));
                var display=Verify(0x06005F3A,"235ec9eefd6e9e4e98f8787f4b8a2949e6feca2e4a2c165013a8ce8a7e41bcd0","eir","d",true,level,zone);
                var faction=Verify(0x06005F3D,"144c6f96d91c8a2496ac8d7622384ca64d310f7ef182328131d6b1c02c44fd0c","eir","a",true,level,zone,typeof(string));
                var locals=faction.GetMethodBody().LocalVariables;
                if(locals[1].LocalType.FullName!="ck1"||locals[2].LocalType.FullName!="esz")
                    throw new InvalidDataException("Unexpected zone security records.");
                factions=locals[1].LocalType.GetMethod("a",Type.EmptyTypes);
                if(factions==null||factions.ReturnType!=typeof(List<>).MakeGenericType(locals[2].LocalType))
                    throw new InvalidDataException("Unexpected zone faction list.");
                targets.AddRange(new[]{load,display,faction});
                HarmonyInstance.Patch(load,postfix:new HarmonyMethod(Hook(nameof(Loaded))));
                foreach(var method in new[]{display,faction})HarmonyInstance.Patch(method,transpiler:new HarmonyMethod(Hook(nameof(Rewrite))));
                Log.LogInfo("Zone overrides loaded: "+rules.Count);
            }
            catch(Exception error)
            {
                foreach(var method in targets)HarmonyInstance.Unpatch(method,HarmonyPatchType.All,HarmonyInstance.Id);
                Log.LogError("Zone overrides not applied: "+error);
            }
        }

        private static MethodInfo Hook(string name)=>typeof(ZonePlugin).GetMethod(name,BindingFlags.NonPublic|BindingFlags.Static);

        // bl1 loads the base file by locale ID before applying saved layers.
        // Embedded names and GUIDs repeat, even across unrelated locales.
        private static void Loaded(string __0,object __result)
        {
            if(__result!=null&&rules.TryGetValue(Path.GetFileNameWithoutExtension(__0),out int level)&&
                string.Equals(Path.GetDirectoryName(Path.GetFullPath(__0)),localeRoot,StringComparison.OrdinalIgnoreCase))
                Selected.Add(__result,new Choice{Level=level});
        }

        // Keep the native queries and serialized properties intact. The enum is an Int32 on the IL stack.
        private static IEnumerable<CodeInstruction> Rewrite(IEnumerable<CodeInstruction> instructions,MethodBase original)
        {
            foreach(var op in instructions)
            {
                if(op.opcode==OpCodes.Ret)
                {
                    yield return new CodeInstruction(OpCodes.Ldarg_0).MoveLabelsFrom(op);
                    if(original.GetParameters().Length==2)
                    {
                        yield return new CodeInstruction(OpCodes.Ldloc_1);
                        yield return new CodeInstruction(OpCodes.Ldloc_2);
                        yield return new CodeInstruction(OpCodes.Call,Hook(nameof(ForFaction)));
                    }
                    else yield return new CodeInstruction(OpCodes.Call,Hook(nameof(Effective)));
                }
                yield return op;
            }
        }
        private static int ForFaction(int native,object zone,object settings,object match)
        {
            if(zone==null||!Selected.TryGetValue(zone,out var choice))return native;
            // Respect native faction membership, including changes made after entry.
            if(match==null&&settings!=null&&((System.Collections.IList)factions.Invoke(settings,null)).Count!=0)return native;
            return choice.Level;
        }
        private static int Effective(int native,object zone)=>zone!=null&&Selected.TryGetValue(zone,out var choice)?choice.Level:native;
    }
}
