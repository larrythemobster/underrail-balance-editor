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
    [BepInPlugin("underrailbalance.world","Underrail Balance: Optional world content","0.1.0")]
    public sealed class WorldContentPlugin:BasePlugin
    {
        private static MethodInfo category,id;
        // Preserve alternate entrance selection, unique dungeon assignment,
        // difficulty, DLC, prerequisites, visited zones and explicit conflicts.
        // Only the probability category read in the native selector changes.
        private static readonly Dictionary<string,HashSet<string>> Expanded=new Dictionary<string,HashSet<string>>(StringComparer.Ordinal)
        {
            {"startds",Ids("dun_lowLevelCave2dun","frlstat","frlstat3","jyt2d","jyt4d","mushcb1","mushcb2","xcaves3d","xcaves5d")},
            {"startqf",Ids("dun_lup-a","dun_wasteWater")},
            {"coreCity_sewers",Ids("ccs1_1","ccs4_1","ccs5_1","ccs5_2","ccs5_3","ccs5_4","ccs5_5","ccs6_1")},
            {"dominating_frags",Ids("dun_up_utilityTowerDom")},
            {"playerBuff_frags",Ids("gc_gypsy","dun_lup_boostLab_a7","dun_lup_boostLab_b1")},
            {"waterWays_frags",Ids("xpbl_dun_cvw_hr","xpbl_ww_jetEater","xpbl_ww_pretRat")}
        };
        private static HashSet<string> Ids(params string[] values)=>new HashSet<string>(values,StringComparer.Ordinal);
        internal static string SelectCategory(string fragment,string original)
        {
            return original!=null&&fragment!=null&&Expanded.TryGetValue(original,out var choices)&&choices.Contains(fragment)?"testing":original;
        }
        public override void Load()
        {
            MethodInfo original=null;
            try
            {
                var path=Path.Combine(Paths.ConfigPath,FishingSettings.FileName);
                if(!File.Exists(path))return;
                Dictionary<string,int> rules;
                using(var stream=File.OpenRead(path))rules=FishingSettings.ReadFor(stream,"expandedWorldContent");
                if(!rules.TryGetValue("expandedWorldContent",out var enabled)||enabled!=1)return;
                var module=SteamBuild.Resolve(Paths.ExecutablePath).GetDamage.Module;
                Install(HarmonyInstance,module,out original);
                Log.LogInfo("Expanded optional world content enabled; use a new campaign.");
            }
            catch(Exception e)
            {
                if(original!=null)HarmonyInstance.Unpatch(original,HarmonyPatchType.All,HarmonyInstance.Id);
                Log.LogError("Expanded optional world content not applied: "+e);
            }
        }
        internal static void Install(Harmony harmony,Module module,out MethodInfo original)
        {
            original=null;
            var method=SteamBuild.Verify(module,0x06002C64,"95fe4a3d92ba70c83fb783d3efd35a691a0230d429dfe66fd763fcb7f5c8c071") as MethodInfo;
            category=SteamBuild.Verify(module,0x06002C86,"6e8ea7b32309eb0ce75272315565d2ed399f2e9d0ed2ceaa9680691bf24bd84c") as MethodInfo;
            id=SteamBuild.Verify(module,0x06002C84,"8548fa12d35fd82c219f1de4d73acdf5da99afac8c5f1c1bc2d4be4654f2e0bf") as MethodInfo;
            if(method==null||!method.IsStatic||method.DeclaringType.FullName!="a4i"||method.Name!="a"||method.ReturnType!=typeof(void)||
                !method.GetParameters().Select(p=>p.ParameterType.FullName).SequenceEqual(new[]{"cyt","System.Boolean"})||
                category==null||id==null||category.DeclaringType.FullName!="b58"||id.DeclaringType!=category.DeclaringType||
                category.IsStatic||id.IsStatic||category.ReturnType!=typeof(string)||id.ReturnType!=typeof(string)||
                category.GetParameters().Length!=0||id.GetParameters().Length!=0)
                throw new InvalidDataException("Unexpected world fragment selector mapping.");
            original=method;
            harmony.Patch(method,transpiler:new HarmonyMethod(typeof(WorldContentPlugin).GetMethod(nameof(Rewrite),BindingFlags.Static|BindingFlags.NonPublic)));
        }
        internal static string Category(object fragment,bool newCampaign)
        {
            if(fragment==null)throw new ArgumentNullException(nameof(fragment));
            var original=(string)category.Invoke(fragment,null);
            return newCampaign?SelectCategory((string)id.Invoke(fragment,null),original):original;
        }
        private static IEnumerable<CodeInstruction> Rewrite(IEnumerable<CodeInstruction> instructions)
        {
            var code=instructions.ToList();
            var hits=code.Where(x=>x.opcode==OpCodes.Callvirt&&Equals(x.operand,category)).ToArray();
            if(hits.Length!=1||hits[0].labels.Count!=0||hits[0].blocks.Count!=0)throw new InvalidDataException("Unexpected fragment category read count.");
            code.Insert(code.IndexOf(hits[0]),new CodeInstruction(OpCodes.Ldarg_1));
            hits[0].opcode=OpCodes.Call;
            hits[0].operand=typeof(WorldContentPlugin).GetMethod(nameof(Category),BindingFlags.NonPublic|BindingFlags.Static);
            return code;
        }
    }
}
