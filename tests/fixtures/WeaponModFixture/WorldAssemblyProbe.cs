using System;
using System.IO;
using System.Collections.Generic;
using System.Reflection.Emit;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using System.Text;
using HarmonyLib;
using BepInEx;
using UnderrailBalance.Plugin;

namespace WeaponModFixture
{
    internal static class WorldAssemblyProbe
    {
        private static void Check(bool ok,string message){if(!ok)throw new InvalidOperationException(message);}
        internal static void Run()
        {
            var path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"underrail.exe");
            Assembly.LoadFrom(path);
            var module=SteamBuild.Resolve(path).GetDamage.Module;
            var harmony=new Harmony("underrailbalance.fixture.world");
            MethodInfo original=null;
            try
            {
                WorldContentPlugin.Install(harmony,module,out original);
                Check(Harmony.GetPatchInfo(original).Owners.Contains(harmony.Id),"Native selector hook missing");
                var type=module.Assembly.GetType("b58",true);
                var def=FormatterServices.GetUninitializedObject(type);
                var flags=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
                var id=type.GetField("a",flags);
                var category=type.GetField("b",flags);
                foreach(var row in new[]{
                    new[]{"frlstat","startds","testing"},
                    new[]{"dun_lup-a","startqf","testing"},
                    new[]{"ccs5_1","coreCity_sewers","testing"},
                    new[]{"dun_up_utilityTowerDom","dominating_frags","testing"},
                    new[]{"gc_gypsy","playerBuff_frags","testing"},
                    new[]{"xpbl_ww_jetEater","waterWays_frags","testing"},
                    new[]{"ccs4_dom","dominating_frags","dominating_frags"},
                    new[]{"frlstat","startqf","startqf"},
                    new[]{"unknown","startds","startds"}})
                {
                    id.SetValue(def,row[0]);category.SetValue(def,row[1]);
                    Check(WorldContentPlugin.Category(def,true)==row[2],"Wrong campaign category "+row[0]);
                    Check(WorldContentPlugin.Category(def,false)==row[1],"Save load category changed "+row[0]);
                    Check((string)category.GetValue(def)==row[1],"Native fragment category mutated");
                }
                foreach(int v in new[]{0,1})
                    Check(FishingSettings.Read(new MemoryStream(Encoding.UTF8.GetBytes("schemaVersion=1\nexpandedWorldContent="+v+"\n")))["expandedWorldContent"]==v,"World config invalid");
                bool rejected=false;
                try{FishingSettings.Read(new MemoryStream(Encoding.UTF8.GetBytes("schemaVersion=1\nexpandedWorldContent=2\n")));}catch(InvalidDataException){rejected=true;}
                Check(rejected,"Out of range world setting accepted");
                var difficulty=FishingSettings.Read(new MemoryStream(Encoding.UTF8.GetBytes("schemaVersion=1\ndifficultyNpcHealthPercent=125\ndifficultyBossHealthPercent=175\ndifficultyDegradationPercent=25\n")));
                var expected=new[]{new{Token=0x06009C64,Hash="3cd24c6ba9dfc37a209ff02e56e90517232d2af6a58402f82790070fe512ad60",Fields=new[]{"NpcHealthModifier","NpcBossHealthModifier"},Values=new[]{1.75f,1.25f}},
                    new{Token=0x060070D5,Hash="50f0c83a94876a28eb0313cfbff68284e7eb9ce4e08204395ec6fb9f4f97ce3e",Fields=new[]{"ItemDegradationRate"},Values=new[]{0.25f}},
                    new{Token=0x0600736E,Hash="489be5326076f07beb8bc18a0f2504615d48ea107664319f722f38383dc9ac50",Fields=new[]{"ItemDegradationRate"},Values=new[]{0.25f}},
                    new{Token=0x06009C5B,Hash="45da9966e964654d14742297fa711c030694a2735924ba94a71800b7703fbdcf",Fields=new[]{"ItemDegradationRate"},Values=new[]{0.25f}}};
                foreach(var site in expected)
                {
                    var mapped=SteamBuild.Verify(module,site.Token,site.Hash);
                    var code=PatchProcessor.GetOriginalInstructions(mapped).ToList();
                    var changed=DifficultyPlugin.RewriteReads(code,site.Fields,difficulty).ToList();
                    Check(changed.Count==code.Count+site.Values.Length*2,"Difficulty rewrite length");
                    var added=changed.Where((ins,i)=>ins.opcode==OpCodes.Ldc_R4&&i>=2&&changed[i-1].opcode==OpCodes.Pop&&changed[i-2].operand is FieldInfo&&site.Fields.Contains(((FieldInfo)changed[i-2].operand).Name)).Select(ins=>(float)ins.operand);
                    Check(added.SequenceEqual(site.Values),"Difficulty field values "+mapped);
                    Check(DifficultyPlugin.RewriteReads(code,site.Fields,new Dictionary<string,int>()).SequenceEqual(code),"Unset difficulty must preserve native code");
                }
                Paths.SetExecutablePath(path);
                var profilePath=Path.Combine(Paths.ConfigPath,FishingSettings.FileName);
                var backup=File.Exists(profilePath)?File.ReadAllBytes(profilePath):null;
                var plugin=new DifficultyPlugin();
                try
                {
                    File.WriteAllText(profilePath,"schemaVersion=1\ndifficultyNpcHealthPercent=125\ndifficultyBossHealthPercent=175\ndifficultyDegradationPercent=25\n");
                    plugin.Load();
                    foreach(var site in expected)
                        Check(Harmony.GetPatchInfo(module.ResolveMethod(site.Token))?.Owners.Contains(plugin.HarmonyInstance.Id)==true,"Difficulty patch not installed: "+site.Token);
                }
                finally
                {
                    foreach(var site in expected)plugin.HarmonyInstance.Unpatch(module.ResolveMethod(site.Token),HarmonyPatchType.All,plugin.HarmonyInstance.Id);
                    if(backup==null)File.Delete(profilePath);else File.WriteAllBytes(profilePath,backup);
                }
                Check(DifficultyPlugin.Percent(0)==0f,"Zero degradation");
                var qualityPlugin=new GeneratedQualityPlugin();
                var qualityTokens=new[]{0x06002D36,0x06002D37,0x06002EF3};
                var randomField=module.Assembly.GetType("zp",true).GetFields(BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic).Single(f=>f.FieldType==typeof(Random)&&f.Name=="a");
                var originalRandom=randomField.GetValue(null);
                try
                {
                    File.WriteAllText(profilePath,"schemaVersion=1\ngeneratedQualityPercent=150\ngeneratedQualityMin=20\ngeneratedQualityMax=250\n");
                    randomField.SetValue(null,new Random(123));
                    qualityPlugin.Load();
                    foreach(int token in qualityTokens)Check(Harmony.GetPatchInfo(module.ResolveMethod(token))?.Owners.Contains(qualityPlugin.HarmonyInstance.Id)==true,"Quality patch not installed: "+token);
                    foreach(int token in new[]{qualityTokens[0],qualityTokens[2]})
                    {
                        var method=module.ResolveMethod(token);
                        for(int i=0;i<20;i++)
                        {
                            int high=(int)method.Invoke(null,new object[]{30});
                            Check(high>=234&&high<=246,"Quality 160 must scale above 160: "+high);
                            Check((int)method.Invoke(null,new object[]{100})==250,"Quality ceiling");
                            Check((int)method.Invoke(null,new object[]{0})>=20,"Quality floor");
                        }
                    }
                    for(int i=0;i<20;i++)Check((int)module.ResolveMethod(qualityTokens[1]).Invoke(null,new object[]{240,15})<=250,"Secondary quality ceiling");
                    Check(GeneratedQualityPlugin.Adjust(120,150,1,300)==180,"Quality multiplier math");
                    foreach(int token in qualityTokens)qualityPlugin.HarmonyInstance.Unpatch(module.ResolveMethod(token),HarmonyPatchType.All,qualityPlugin.HarmonyInstance.Id);
                    File.WriteAllText(profilePath,"schemaVersion=1\ngeneratedQualityPercent=300\n");
                    qualityPlugin.Load();
                    foreach(int token in new[]{qualityTokens[0],qualityTokens[2]})
                        for(int i=0;i<20;i++)Check((int)module.ResolveMethod(token).Invoke(null,new object[]{30})==300,"Implicit Q300 ceiling");
                }
                finally
                {
                    foreach(int token in qualityTokens)qualityPlugin.HarmonyInstance.Unpatch(module.ResolveMethod(token),HarmonyPatchType.All,qualityPlugin.HarmonyInstance.Id);
                    randomField.SetValue(null,originalRandom);
                    if(backup==null)File.Delete(profilePath);else File.WriteAllBytes(profilePath,backup);
                }
                bool invalidQuality=false;try{FishingSettings.Read(new MemoryStream(Encoding.UTF8.GetBytes("schemaVersion=1\ngeneratedQualityMin=250\ngeneratedQualityMax=100\n")));}catch(InvalidDataException){invalidQuality=true;}
                Check(invalidQuality,"Inverted quality range accepted");
                const string mixed="schemaVersion=1\nfishingWaitSeconds=12\ngeneratedQualityMin=250\ngeneratedQualityMax=100\nattachmentRapidApPercent=bad\ndifficultyNpcHealthPercent=100\n";
                Func<string,Dictionary<string,int>> isolated=prefix=>FishingSettings.ReadFor(new MemoryStream(Encoding.UTF8.GetBytes(mixed)),prefix);
                Check(isolated("fishing")["fishingWaitSeconds"]==12&&isolated("difficulty")["difficultyNpcHealthPercent"]==100,"Unrelated invalid settings disabled valid feature");
                foreach(string prefix in new[]{"generatedQuality","attachment"})
                {
                    bool scopeRejected=false;try{isolated(prefix);}catch(InvalidDataException){scopeRejected=true;}
                    Check(scopeRejected,"Invalid scoped setting accepted: "+prefix);
                }
                bool strictRejected=false;try{FishingSettings.Read(new MemoryStream(Encoding.UTF8.GetBytes(mixed)));}catch(InvalidDataException){strictRejected=true;}
                Check(strictRejected,"Editor accepted invalid mixed profile");
                var attachmentPlugin=new AttachmentTuningPlugin();
                var attachmentTokens=new[]{0x0600981F,0x06009BA0,0x06009B71,0x06009B10,0x06009B91,0x0600979E};
                try
                {
                    File.WriteAllText(profilePath,"schemaVersion=1\nattachmentRifleMagazinePercent=200\nattachmentBipodPrecisionPercent=200\nattachmentBipodApPercent=0\nattachmentCompensatorPercent=200\nattachmentRapidApPercent=40\nattachmentRapidChancePercent=50\nattachmentMuzzleRounds=4\nattachmentScopePrecisionPercent=200\n");
                    attachmentPlugin.Load();
                    foreach(int token in attachmentTokens)Check(Harmony.GetPatchInfo(module.ResolveMethod(token))?.Owners.Contains(attachmentPlugin.HarmonyInstance.Id)==true,"Attachment patch not installed: "+token);
                }
                finally
                {
                    foreach(var token in attachmentTokens)attachmentPlugin.HarmonyInstance.Unpatch(module.ResolveMethod(token),HarmonyPatchType.All,attachmentPlugin.HarmonyInstance.Id);
                    if(backup==null)File.Delete(profilePath);else File.WriteAllBytes(profilePath,backup);
                }
                foreach(var invalid in new[]{"difficultyNpcHealthPercent=0","difficultyBossHealthPercent=1001","difficultyDegradationPercent=-1","difficultyDegradationPercent=1001"})
                {
                    bool bad=false;try{FishingSettings.Read(new MemoryStream(Encoding.UTF8.GetBytes("schemaVersion=1\n"+invalid+"\n")));}catch(InvalidDataException){bad=true;}
                    Check(bad,"Invalid difficulty accepted: "+invalid);
                }
            }
            finally{if(original!=null)harmony.Unpatch(original,HarmonyPatchType.All,harmony.Id);}
            Console.WriteLine("WorldAssemblyProbe passed");
        }
    }
}
