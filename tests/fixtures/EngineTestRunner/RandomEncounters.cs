using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace UnderrailBalance.Testing
{
    public sealed partial class Runner
    {
        private const BindingFlags EncounterFlags=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static|BindingFlags.Instance;
        private static MethodInfo EncounterRoll()=>Map(0x06002384,"3080bc1330ed0c8427c9da72dbc772e186282131db3547e80623344b58d5d025","d6f","a");
        private static MethodInfo EncounterChance()=>Map(0x060061A6,"4f7ef87a3dd3ee52c8b3814746b6c4889b822ec16aee39f17554a42577dcff21","ccn","ke");
        private static MethodInfo EncounterEffective()=>AppDomain.CurrentDomain.GetAssemblies().Single(a=>a.GetName().Name=="UnderrailBalance.Plugin")
            .GetType("UnderrailBalance.Plugin.RandomEncounterPlugin",true).GetMethod("Effective",EncounterFlags);

        // Native library chances and the installed roll IL; no campaign required.
        private static string RandomEncounters()
        {
            var roll=EncounterRoll();
            var chance=EncounterChance();
            var scale=EncounterEffective();
            if(!roll.GetParameters().Select(p=>p.ParameterType.FullName).SequenceEqual(new[]{"cyt","c1a","bfc"}))throw new InvalidOperationException("Unexpected roll signature.");
            var info=Harmony.GetPatchInfo(roll);
            bool patched=info!=null&&info.Transpilers.Any(p=>p.owner.EndsWith("underrailbalance.encounters",StringComparison.Ordinal));
            var il=PatchProcessor.GetCurrentInstructions(roll);
            var reads=Enumerable.Range(0,il.Count).Where(i=>il[i].opcode==OpCodes.Callvirt&&Equals(il[i].operand,chance)).ToArray();
            int scaled=il.Count(x=>x.opcode==OpCodes.Call&&Equals(x.operand,scale));
            bool adjacent=reads.Length==1&&reads[0]+1<il.Count&&il[reads[0]+1].opcode==OpCodes.Call&&Equals(il[reads[0]+1].operand,scale);
            var library=(IDictionary)T("c1h").GetField("b",EncounterFlags).GetValue(null);
            var events=new List<object>();
            foreach(DictionaryEntry entry in library)
            {
                double native=(double)chance.Invoke(entry.Value,null);
                events.Add(new{id=(string)entry.Key,type=entry.Value.GetType().FullName,native,effective=(double)scale.Invoke(null,new object[]{native})});
            }
            return Json(new{ok=true,suite="random-encounters",patched,owners=info==null?new string[0]:info.Owners.ToArray(),reads=reads.Length,scaled,adjacent,events});
        }

        private static object LoadZoneFile(string id)
        {
            var load=Map(0x06001153,"6add8b230e3b72f90a1e26a51cb832b9ce261025c95e3f3b281705d4af49e52b","c1a","a");
            return load.Invoke(null,new object[]{System.IO.Path.Combine((string)M(T("d5x"),"q").Invoke(null,null),id+".uz")});
        }
        private static int EncounterTriggers(object zone)
        {
            int count=0;
            foreach(var area in (IEnumerable)T("c1a").GetProperty("Areas").GetValue(zone,null))
            foreach(var trigger in (IEnumerable)area.GetType().GetProperty("Triggers").GetValue(area,null))
                if(T("bop").IsInstanceOfType(trigger)&&((List<string>)M(T("bop"),"g").Invoke(trigger,null))?.Count>0)count++;
            return count;
        }
        // Loads zone files from an offset for up to eight seconds and lists those with encounter spots.
        private static string RandomEncounterScan(string command)
        {
            int offset=int.Parse(command.Substring("random-encounter-scan-".Length),System.Globalization.CultureInfo.InvariantCulture);
            var root=(string)M(T("d5x"),"q").Invoke(null,null);
            var ids=System.IO.Directory.GetFiles(root,"*.uz").Select(System.IO.Path.GetFileNameWithoutExtension).OrderBy(x=>x,StringComparer.Ordinal).ToArray();
            var clock=System.Diagnostics.Stopwatch.StartNew();
            var found=new List<object>();
            int i=offset;
            for(;i<ids.Length&&clock.ElapsedMilliseconds<8000;i++)
            {
                object zone;
                try{zone=LoadZoneFile(ids[i]);}catch{continue;}
                int triggers=zone==null?0:EncounterTriggers(zone);
                if(triggers>0)found.Add(new{id=ids[i],triggers});
            }
            return Json(new{ok=true,suite="random-encounter-scan",total=ids.Length,next=i,found});
        }

        // Clears only the current zone's random-event record in a disposable campaign,
        // then runs the native roll once against the current zone, or a freshly loaded
        // copy of another zone. Candidates mirror the native filters.
        private static string RandomEncounterRoll(string command)
        {
            if(testGameData==null)throw new InvalidOperationException("Disposable session required.");
            var roll=EncounterRoll();
            var service=SuperService("cnk");
            var campaign=M(T("cnk"),"aqu").Invoke(service,null);
            var zone=M(T("cnk"),"aqw").Invoke(service,null);
            if(campaign==null||zone==null)throw new InvalidOperationException("No live campaign zone.");
            var zoneId=(string)M(T("c2w"),"b").Invoke(M(T("cyt"),"c").Invoke(campaign,null),null);
            var target=command.Length>"random-encounter-roll-".Length?command.Substring("random-encounter-roll-".Length):zoneId;
            if(target!=zoneId)zone=LoadZoneFile(target);
            var zoneInfo=M(T("cnk"),"ar0",typeof(string),T("cyt")).Invoke(service,new[]{target,campaign});
            if(zoneInfo==null)throw new InvalidOperationException("No zone info.");
            bool staticOnly=(bool)T("bfc").GetProperty("StaticRandomEvents").GetValue(zoneInfo,null);
            // Same call and default as the native roll; creates the locale record for an unvisited zone.
            var locale=M(T("cyt"),"a",typeof(string),typeof(bool)).Invoke(campaign,new object[]{(string)T("bfc").GetProperty("Id").GetValue(zoneInfo,null),true});
            bool firstVisit=locale!=null&&!(bool)T("alg").GetField("a").GetValue(locale);
            var records=(IDictionary)M(T("cyt"),"ab").Invoke(campaign,null);
            var singular=(HashSet<string>)M(T("cyt"),"d").Invoke(campaign,null);
            var unique=(HashSet<string>)M(T("cyt"),"k").Invoke(campaign,null);
            var difficulty=Convert.ToInt32(M(T("cyt"),"ae").Invoke(campaign,null));
            var dlc=M(T("dk2"),"b",typeof(string));
            var select=M(T("c1h"),"a",typeof(IEnumerable<string>));
            var ccn=T("ccn");
            var candidates=new HashSet<string>(StringComparer.Ordinal);
            int triggers=0;
            foreach(var area in (IEnumerable)T("c1a").GetProperty("Areas").GetValue(zone,null))
            foreach(var trigger in ((IEnumerable)area.GetType().GetProperty("Triggers").GetValue(area,null)).Cast<object>().ToList())
            {
                if(!T("bop").IsInstanceOfType(trigger))continue;
                var categories=(List<string>)M(T("bop"),"g").Invoke(trigger,null);
                if(categories==null||categories.Count==0)continue;
                triggers++;
                var forced=(bool?)M(T("bop"),"b").Invoke(trigger,null);
                foreach(var ev in (IEnumerable)select.Invoke(null,new object[]{categories}))
                {
                    var id=(string)ccn.GetProperty("Id").GetValue(ev,null);
                    bool isStatic=forced??(bool)ccn.GetProperty("IsStatic").GetValue(ev,null);
                    var dlcId=(string)ccn.GetProperty("Dlc").GetValue(ev,null);
                    if(isStatic&&!firstVisit||(bool)ccn.GetProperty("Singular").GetValue(ev,null)&&singular.Contains(id)||(bool)ccn.GetProperty("Unique").GetValue(ev,null)&&unique.Contains(id)||
                        dlcId!=null&&!(bool)dlc.Invoke(null,new object[]{dlcId})||difficulty<Convert.ToInt32(ccn.GetProperty("MinimalGameDifficulty").GetValue(ev,null)))continue;
                    if((bool)M(ccn,"e2",T("cyt"),T("c1a"),T("bop")).Invoke(ev,new[]{campaign,zone,trigger}))candidates.Add(id);
                }
            }
            bool hadRecord=records.Contains(zoneId);
            records.Remove(zoneId);
            roll.Invoke(service,new[]{campaign,zone,zoneInfo});
            var record=records[zoneId];
            var triggered=record==null?new string[0]:((HashSet<string>)T("a0a").GetField("a").GetValue(record)).ToArray();
            var next=record==null?null:T("a0a").GetField("b").GetValue(record);
            if(staticOnly&&!firstVisit)candidates.Clear();
            return Json(new{ok=true,suite="random-encounter-roll",zone=target,current=zoneId,staticOnly,firstVisit,hadRecord,triggers,candidates=candidates.OrderBy(x=>x,StringComparer.Ordinal).ToArray(),triggered,cooldownSet=next!=null});
        }
    }
}
