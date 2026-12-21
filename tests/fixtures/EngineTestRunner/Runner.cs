using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Reflection;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using BepInEx;
using UnderrailBalance.Plugin;
using BepInEx.NET.Common;
using HarmonyLib;

namespace UnderrailBalance.Testing
{
    [BepInPlugin("underrailbalance.testing.engine", "Underrail Engine Test Runner (TEST ONLY)", "0.2.0")]
    public sealed partial class Runner : BasePlugin
    {
        private static Module game;
        private static BepInEx.Logging.ManualLogSource logger;
        private static string marker;
        private static readonly object Gate = new object();
        private static Job pending;
        private static int ticks;
        private static string pipeName;
        private sealed class Job
        {
            internal string Command, Result;
            internal bool Done, Running, Cancelled;
        }

        public override void Load()
        {
            logger = Log;
            marker = Path.Combine(Paths.ConfigPath, "underrailbalance.testing.engine.enable");
            var disposableSession = Environment.GetEnvironmentVariable(DisposableSession);
            if (!File.Exists(marker) && disposableSession == null) return;
            try
            {
                if (!File.Exists(marker)) throw new InvalidOperationException("Missing engine test marker.");
                var root = Path.GetFullPath(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "UnderrailBalanceEditor")) + Path.DirectorySeparatorChar;
                var executable = Path.GetFullPath(Paths.ExecutablePath);
                if (!executable.StartsWith(root, StringComparison.OrdinalIgnoreCase) ||
                    !Path.GetFileName(Path.GetDirectoryName(executable)).StartsWith("gameplay-test-", StringComparison.Ordinal))
                    throw new InvalidOperationException("Runner requires an isolated gameplay-test copy.");
                using (var stream = File.OpenRead(executable))
                using (var sha = SHA256.Create())
                    if (Hex(sha.ComputeHash(stream)) != "c76248ff1082ce852fbcec25349cd2e15a80696bcee3f1b7e1d74bb19daa8a7c")
                        throw new InvalidOperationException("Unsupported executable hash.");
                game = AppDomain.CurrentDomain.GetAssemblies().Single(a => !a.IsDynamic &&
                    string.Equals(a.Location, executable, StringComparison.OrdinalIgnoreCase)).ManifestModule;
                if (game.ModuleVersionId != new Guid("36eb253f-6e79-4887-af36-33cd9f957ba4") || IntPtr.Size != 4)
                    throw new InvalidOperationException("Unsupported game module or host.");
                if (disposableSession != null) IsolateGameData(executable, disposableSession);
                var update = Map(0x060001b2, "6b0c360374598ac7e90fcc43850e7b763348943b3f12ca7179e08efbcbd47044", "tb", "Update");
                if (update.GetParameters().Length != 1 || update.GetParameters()[0].ParameterType.FullName != "Microsoft.Xna.Framework.GameTime")
                    throw new InvalidOperationException("Unexpected update signature.");
                HarmonyInstance.Patch(update, postfix: new HarmonyMethod(typeof(Runner).GetMethod("Tick", BindingFlags.Static | BindingFlags.NonPublic)));
                pipeName = "UnderrailBalanceTest-" + Process.GetCurrentProcess().Id;
                var thread = new Thread(Serve) { IsBackground = true, Name = "Underrail test pipe" };
                thread.Start();
                Log.LogInfo("TEST runner ready: " + pipeName);
            }
            catch (Exception e)
            {
                Log.LogError(e);
                if (disposableSession != null) Environment.Exit(2);
            }
        }

        private static string Hex(byte[] data) { return BitConverter.ToString(data).Replace("-", "").ToLowerInvariant(); }
        private static MethodInfo Map(int token, string hash, string type, string name)
        {
            var m = (MethodInfo)game.ResolveMethod(token);
            using (var sha = SHA256.Create())
                if (m.DeclaringType.FullName != type || m.Name != name ||
                    Hex(sha.ComputeHash(m.GetMethodBody().GetILAsByteArray())) != hash)
                    throw new InvalidOperationException("Mapping mismatch " + token.ToString("x8"));
            return m;
        }
        private static Type T(string name) { return game.Assembly.GetType(name, true); }
        private static MethodInfo M(Type t, string name, params Type[] args)
        {
            var m = t.GetMethod(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance, null, args, null);
            if (m == null) throw new MissingMethodException(t.FullName, name);
            return m;
        }
        private static string Json(object result) { return new JavaScriptSerializer().Serialize(result); }
        private static string Error(string error) { return Json(new { ok = false, error = error }); }

        private static void Serve()
        {
            var security = new PipeSecurity();
            security.SetAccessRuleProtection(true, false);
            security.AddAccessRule(new PipeAccessRule(WindowsIdentity.GetCurrent().User, PipeAccessRights.FullControl, AccessControlType.Allow));
            while (File.Exists(marker))
            {
                try
                {
                    using (var pipe = new NamedPipeServerStream(pipeName, PipeDirection.InOut, 1,
                        PipeTransmissionMode.Byte, PipeOptions.Asynchronous, 4096, 4096, security))
                    {
                        pipe.WaitForConnection();
                        var bytes = new List<byte>();
                        for (int i = 0; i < 256; i++)
                        {
                            var b = new byte[1];
                            var read = pipe.BeginRead(b, 0, 1, null, null);
                            if (!read.AsyncWaitHandle.WaitOne(3000)) throw new IOException("Request read timed out.");
                            if (pipe.EndRead(read) == 0 || b[0] == 10) break;
                            bytes.Add(b[0]);
                        }
                        string response = bytes.Count >= 256 ? Error("Request too long.") : Submit(Encoding.UTF8.GetString(bytes.ToArray()).Trim());
                        var output = Encoding.UTF8.GetBytes(response + "\n");
                        var write = pipe.BeginWrite(output, 0, output.Length, null, null);
                        if (!write.AsyncWaitHandle.WaitOne(5000)) throw new IOException("Response write timed out.");
                        pipe.EndWrite(write);
                    }
                }
                catch (Exception e) { logger.LogWarning("TEST pipe: " + e); Thread.Sleep(100); }
            }
        }

        private static string Submit(string command)
        {
            if (!File.Exists(marker)) return Error("Runner disabled.");
            var job = new Job { Command = command };
            lock (Gate)
            {
                if (pending != null) return Error("Runner busy.");
                pending = job;
                var clock = Stopwatch.StartNew();
                while (!job.Done && clock.ElapsedMilliseconds < 15000) Monitor.Wait(Gate, 100);
                if (job.Done) return job.Result;
                if (!job.Running) { job.Cancelled = true; pending = null; }
                return Error("Game thread timed out; a running test may still finish.");
            }
        }

        private static void Tick()
        {
            ticks++;
            Job job;
            lock (Gate)
            {
                job = pending;
                if (job == null || job.Running || job.Cancelled) return;
                job.Running = true;
            }
            string response;
            try { response = File.Exists(marker) ? Execute(job.Command) : Error("Runner disabled."); }
            catch (Exception e) { response = Error(e.GetBaseException().ToString()); }
            lock (Gate)
            {
                job.Result = response; job.Done = true; pending = null; Monitor.PulseAll(Gate);
            }
        }

        private static string Execute(string command)
        {
            if (!command.StartsWith("dominating-", StringComparison.Ordinal)) return ExecuteSuite(command);
            if (testGameData == null) return Error("DOMINATING checks require a disposable session.");
            var getter = Map(0x06009D04, "bcf39f876ed06084029f4a0f6124800fe145a194ba4228d236fbc3dab2ec1913", "euf", "b");
            var presets = (Array)T("aiy").GetField("cp", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic).GetValue(null);
            if (presets == null || presets.Length != 4 || getter.ReturnType.FullName != "TimelapseVertigo.Rules.GameDifficultySettings")
                throw new InvalidOperationException("Unexpected difficulty map.");
            object normal = presets.GetValue(1), dominating = presets.GetValue(3);
            var field = getter.ReturnType.GetField("EncounterDifficulty");
            if (field.GetValue(dominating).ToString() != "Dominating" || !ReferenceEquals(getter.Invoke(null, null), normal))
                throw new InvalidOperationException("Expected native DOMINATING preset and main-menu Normal fallback.");
            // Test-only substitution of the native preset. No saved campaign is changed.
            presets.SetValue(dominating, 1);
            try
            {
                if (!ReferenceEquals(getter.Invoke(null, null), dominating))
                    throw new InvalidOperationException("Native difficulty getter did not return DOMINATING.");
                string suite = command.Substring("dominating-".Length);
                var report = new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(ExecuteSuite(suite));
                report["difficulty"] = "Dominating";
                return Json(report);
            }
            finally { presets.SetValue(normal, 1); }
        }

        private static string ExecuteSuite(string command)
        {
            if (command == "ping") return Json(new { ok = true, suite = "ping", ticks = ticks, thread = Thread.CurrentThread.ManagedThreadId });
            if (command == "save-root") return SaveRoot();
            if (command == "zone-check") return ZoneCheck();
            if (command.StartsWith("zone-",StringComparison.Ordinal)) return ZoneTransition(command);
            if (command == "matrix") return Matrix();
            if (command == "economy") return Economy();
            if (command == "restock") return Restock();
            if (command == "stock") return Stock();
            if (command == "loot") return Loot();
            if (command == "crafting") return Crafting();
            if (command == "materials") return Materials();
            if (command == "equipment-costs") return EquipmentCosts();
            if (command == "progression") return Progression();
            if (command == "melee") return Melee();
            if (command == "item-catalog") return NativeItemCatalog.Generate(game, Paths.ExecutablePath, out _);
            if (command == "item-weight") return ItemWeight();
            if (command == "item-value") return ItemValue();
            if (command == "fishing") return Fishing();
            if (command == "feats") return Feats();
            if (command == "feat-effects") return FeatEffectsCheck();
            if (command == "psi-catalog") return PsiCatalog();
            if (command == "psi-damage") return PsiDamage();
            if (command == "armor") return Armor();
            if (command == "armor-scaling") return Armor(true);
            if (command == "armor-scaling-core") return Armor(true,false);
            if (command == "armor-interactions") return ArmorInteractions();
            if (command == "merchant-direct") return MerchantDirect();
            if (command == "catalog") return WeaponCatalog();
            if (command == "named") return NamedWeapons();
            if (command == "expanded") return ExpandedWeapons();
            if (command == "crafted-check") return CraftedCheck();
            if (command == "weapon-attributes") return WeaponAttributes();
            if (command == "knife-energy-attributes") return KnifeAndEnergyAttributes();
            if (command == "energy-power") return EnergyPower();
            if (command == "combat-attributes") return CombatAttributes();
            if (command == "combined-feats") return CombinedFeats();
            if (command == "bullet-time") return BulletTimeCheck();
            if (command == "world-fragments") return WorldFragments();
            if (command == "random-encounters") return RandomEncounters();
            if (command.StartsWith("random-encounter-roll", StringComparison.Ordinal)) return RandomEncounterRoll(command);
            if (command.StartsWith("random-encounter-scan-", StringComparison.Ordinal)) return RandomEncounterScan(command);
            if (command == "client-feedback") return ClientFeedback();
            if (command == "attribute-enhancements") return AttributeEnhancements();
            if (command == "attachment-regression") return AttachmentRegression();
            if (command == "super-string") return SuperStringRegression();
            if (command == "sight-power") return SightPowerRegression();
            if (command == "enemy-defense") return EnemyDefenseRegression();
            if (command == "enemy-defense-attack") return EnemyDefenseAttack();
            if (command == "retrofit-transaction") return RetrofitTransaction();
            if (command == "existing-weapon-survey") return ExistingWeaponSurvey();
            if (command == "named-matrix") return NamedMatrix();
            if (command == "existing-weapon-retrofit") return ExistingWeaponRetrofit();
            if (command == "existing-weapon-inventory") return ExistingWeaponInventory();
            if (command == "snipe-delay") return SnipeDelayRegression();
            if (command.StartsWith("live-stealth-",StringComparison.Ordinal)||command.StartsWith("rapid-",StringComparison.Ordinal)) return LiveStealth(command);
            if (command.StartsWith("live-knife-energy-",StringComparison.Ordinal)) return LiveKnifeEnergy(command);
            if (command == "retrofit-ui") return RetrofitUi();
            if (command.StartsWith("retrofit-visual-",StringComparison.Ordinal)) return RetrofitVisual(command);
            if (command == "retrofit-inventory") return RetrofitInventory();
            if (command == "super-campaign-load-seed" || command == "super-campaign-load-result" || command == "super-campaign-save") return SuperCampaignWorkflow(command);
            if (command == "super-campaign-seed" || command == "super-campaign-inventory") return SuperCampaignInventory(command == "super-campaign-seed");
            if (command == "combined-attachment-ap") return CombinedAttachmentAp();
            if (command == "quality-regression") return QualityRegression();
            if (command == "final-regression") return FinalRegression();
            if (command == "live-craft-seed") return LiveCraft(true);
            if (command == "live-craft-inventory") return LiveCraft(false);
            if (command == "balance-catalog") return BalanceCatalog();
            if (command == "recipe-actor-catalog") return BalanceCatalog(true);
            if (command != "weapons" && command != "combat" && command != "stats" && command != "range" && command != "actions") return Error("Allowed commands: ping, weapons, combat, matrix, stats, range, actions, economy, restock, stock, loot, crafting, materials, melee, feats.");
            var results = new List<object>();
            foreach (var spec in new[] {
                new { Model = "Hawker", Recipe = "ezh", Frame = "PistolFrame1", Caliber = "5", Scope = false },
                new { Model = "Jaguar", Recipe = "d81", Frame = "SmgFrame1", Caliber = "5", Scope = false },
                new { Model = "Marauder", Recipe = "dp", Frame = "AssaultRifleFrame1", Caliber = "762", Scope = false },
                new { Model = "Reaper", Recipe = "coo", Frame = "SniperFrame3", Caliber = "762", Scope = true } })
            {
                var weapon = MakeWeapon(spec.Recipe, spec.Frame, spec.Caliber, spec.Scope);
                var def = T("coh").GetProperty("Definition").GetValue(weapon, null);
                var raw = (IList)game.ResolveMethod(0x06008973).Invoke(def, null);
                int ap = (int)game.ResolveMethod(0x0600898f).Invoke(def, null);
                var stored = raw[0].ToString();
                var text = Activator.CreateInstance(T("ecs"));
                Map(0x0600bef2, "be029b6012a5dd66323e7d15c8a04001554976be4cbf4089e09c6890138abc01", "cq4", "g")
                    .Invoke(null, new[] { text, weapon, null });
                var tooltip = (string)M(T("ecs"), "a").Invoke(text, null);
                object combat = command == "combat" ? Combat(weapon, spec.Caliber) : command == "stats" ? Stats(weapon, spec.Caliber) : command == "range" ? RangeStats(weapon,spec.Caliber) : command == "actions" ? ActionStats(weapon,spec.Model) : null;
                if (raw[0].ToString() != stored || (int)game.ResolveMethod(0x0600898f).Invoke(def, null) != ap)
                    throw new InvalidOperationException("Stored definition changed: " + spec.Model);
                results.Add(new { model = spec.Model, storedDamage = stored, storedAp = ap,
                    tooltip = string.Join(" | ", tooltip.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                        .Where(line => line.Contains("Damage:") || line.Contains("Base action points:") || line.Contains("Critical") || line.Contains("Precision"))), combat = combat });
            }
            return Json(new { ok = true, suite = command, results = results });
        }

        private static string Matrix()
        {
            var results = new List<object>();
            foreach (var family in new[] {
                new { Recipe = "ezh", Frame = "PistolFrame", Scope = false, Calibers = new[] { "5 762", "762 9 44", "5 9", "762 9" } },
                new { Recipe = "d81", Frame = "SmgFrame", Scope = false, Calibers = new[] { "5 762", "762 86", "5", "5 762" } },
                new { Recipe = "dp", Frame = "AssaultRifleFrame", Scope = false, Calibers = new[] { "762 86", "86 9", "762 86 9", "86 9" } },
                new { Recipe = "coo", Frame = "SniperFrame", Scope = true, Calibers = new[] { "762 86 127", "86 127", "762 86", "762" } } })
            for (int i = 0; i < family.Calibers.Length; i++)
            foreach (var caliber in family.Calibers[i].Split(' '))
            foreach (int quality in new[] { 20, 40, 60 })
            {
                var frame = family.Frame + (i + 1);
                var weapon = MakeWeapon(family.Recipe, frame, caliber, family.Scope, quality);
                var def = T("coh").GetProperty("Definition").GetValue(weapon, null);
                var ranges = (IList)game.ResolveMethod(0x06008973).Invoke(def, null);
                var stored = ranges[0].ToString();
                int ap = (int)game.ResolveMethod(0x0600898f).Invoke(def, null);
                var key = (string)M(T("bk3"), "a3").Invoke(def, null);
                var subtype = game.ResolveMethod(0x06008963).Invoke(def, null).ToString();
                var text = Activator.CreateInstance(T("ecs"));
                Map(0x0600bef2, "be029b6012a5dd66323e7d15c8a04001554976be4cbf4089e09c6890138abc01", "cq4", "g")
                    .Invoke(null, new[] { text, weapon, null });
                var tooltip = (string)M(T("ecs"), "a").Invoke(text, null);
                var samples = new[] { 0.0, 0.5, 1.0 }.Select(roll => Combat(weapon, caliber, roll)).ToArray();
                if (ranges.Count != 1 || ranges[0].ToString() != stored ||
                    (int)game.ResolveMethod(0x0600898f).Invoke(def, null) != ap)
                    throw new InvalidOperationException("Stored definition changed: " + key);
                results.Add(new { key = key, subtype = subtype, quality = quality, storedDamage = stored,
                    storedAp = ap, tooltip = tooltip, samples = samples });
            }
            if (results.Count != 99) throw new InvalidOperationException("Unexpected matrix size.");
            return Json(new { ok = true, suite = "matrix", results = results });
        }
        private static object MakeWeapon(string recipe, string frameName, string caliber, bool scope, int quality = 40)
        {
            var load = Map(0x06002f06, "f52076103604d3449ee9a0063df407c930b7d00594ebd01c32ed349ebeb593b4", "zp", "a");
            var frame = load.Invoke(null, new object[] { "Weapons\\" + frameName });
            var barrel = load.Invoke(null, new object[] { "Weapons\\Barrel" + caliber });
            if (frame == null || barrel == null) throw new InvalidOperationException("Assets not ready or missing.");
            T("fv").GetProperty("QualityLevel").SetValue(frame, quality, null);
            var components = (IDictionary)Activator.CreateInstance(typeof(Dictionary<,>).MakeGenericType(typeof(string), T("coh")));
            components.Add("frame", frame); components.Add("barrel", barrel);
            components.Add("enhancement1", null); components.Add("enhancement2", null);
            if (scope) components.Add("scope", load.Invoke(null, new object[] { "Weapons\\Scope" }));
            var output = Map(0x060097d2, "0232b5bdb256d2366484995aa3803ceb4452f85a26c0813065a98b2e588d6164", "cwp", "a")
                .Invoke(Activator.CreateInstance(T(recipe)), new object[] { null, components });
            var weapon = Map(0x060097b1, "16704c78fb7936cc54949e05af1117efd9abd8f3ac69b1cae646186478f197da", "cfe", "a").Invoke(output, null);
            if (weapon == null) throw new InvalidOperationException("Recipe did not create weapon.");
            return weapon;
        }

        private static string Feats()
        {
            var ripper=Activator.CreateInstance(T("cln"));
            var shield=Activator.CreateInstance(T("e2c"));
            var expertise=Activator.CreateInstance(T("b6t"));
            var check=Map(0x06009de7,"6e9af32cdd29203509535f415e3823c1d8c90bd0eb78442e04e13737638ffe06","ai8","d");
            var cases=new List<object>();
            foreach(var spec in new[]{
                new {Name="vanilla",Dex=10,Will=5,Str=8,Melee=50,Throwing=0},
                new {Name="reduced",Dex=7,Will=4,Str=6,Melee=30,Throwing=0},
                new {Name="throwingAlternative",Dex=7,Will=4,Str=6,Melee=0,Throwing=30},
                new {Name="dexBelow",Dex=6,Will=4,Str=6,Melee=30,Throwing=0},
                new {Name="willBelow",Dex=7,Will=3,Str=6,Melee=30,Throwing=0},
                new {Name="skillBelow",Dex=7,Will=4,Str=6,Melee=29,Throwing=29},
                new {Name="strengthBelow",Dex=7,Will=4,Str=5,Melee=30,Throwing=0}})
            {
                var actor=Activator.CreateInstance(T("efk"));
                var abilities=T("efk").GetProperty("BaseAbilities").GetValue(actor,null);
                foreach(var v in new[]{new {Type="cwu",Value=spec.Dex},new {Type="axr",Value=spec.Will},new {Type="d3m",Value=spec.Str}})
                {
                    var stat=M(T("bn2"),"a",typeof(Type)).Invoke(abilities,new object[]{T(v.Type)});
                    M(T("TimelapseVertigo.Rules.Characters.Stat`1").MakeGenericType(typeof(int)),"a",typeof(int)).Invoke(stat,new object[]{v.Value});
                    if((int)M(stat.GetType(),"f").Invoke(stat,null)!=v.Value)throw new InvalidOperationException("Ability setup failed.");
                }
                var skills=T("efk").GetProperty("Skills").GetValue(actor,null);
                foreach(var v in new[]{new {Type="jk",Value=spec.Melee},new {Type="dei",Value=spec.Throwing}})
                {
                    var stat=M(T("ech"),"b",typeof(Type)).Invoke(skills,new object[]{T(v.Type)});
                    M(T("TimelapseVertigo.Rules.Characters.Stat`1").MakeGenericType(typeof(int)),"a",typeof(int)).Invoke(stat,new object[]{v.Value});
                    if((int)M(stat.GetType(),"f").Invoke(stat,null)!=v.Value)throw new InvalidOperationException("Skill setup failed.");
                }
                cases.Add(new {name=spec.Name,ripper=check.Invoke(ripper,new[]{actor}),shieldArm=check.Invoke(shield,new[]{actor})});
            }
            var melee=Map(0x06008903,"2230a9bcf0a95e8c3a1240312e5e019e83a57463edc021f1adc7995493823f6b","ez2","a").Invoke(null,new object[]{"Weapons\\Jackknife"});
            var ranged=MakeWeapon("ezh","PistolFrame1","5",false);
            var meleeCalc=Map(0x06009d27,"512e991ba69c5480b4db40da4df4c250de58abb740730e9bea782c271fd19f68","euf","a");
            var rangedCalc=Map(0x06009d2b,"443c6e14d06abc683f8ea39fd508fc34133acb8704963688d482685c5f834029","euf","a");
            var rng=T("euf").GetFields(BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.DeclaredOnly).Single(f=>f.FieldType==typeof(Random));
            var previous=rng.GetValue(null);
            var bonuses=new List<object>();
            try
            {
                foreach(int level in new[]{1,5,15,30})
                foreach(bool isRanged in new[]{false,true})
                {
                    var samples=new List<int>();
                    foreach(bool hasFeat in new[]{false,true})
                    {
                        var actor=Activator.CreateInstance(T("efk"));var target=Activator.CreateInstance(T("efk"));
                        T("efk").GetProperty("Level").SetValue(actor,level,null);
                        var feats=T("efk").GetProperty("Feats").GetValue(actor,null);
                        if(hasFeat && !(bool)M(T("an2"),"d",typeof(Type)).Invoke(feats,new object[]{T("b6t")}))
                            throw new InvalidOperationException("Detached Expertise grant failed.");
                        if((bool)M(T("an2"),"c",typeof(Type)).Invoke(feats,new object[]{T("b6t")})!=hasFeat)throw new InvalidOperationException("Feat ownership mismatch.");
                        var weapon=isRanged?ranged:melee;
                        var defaults=(IDictionary)T("efk").GetProperty("DefaultWeapons").GetValue(actor,null);
                        foreach(var key in Enum.GetValues(defaults.GetType().GetGenericArguments()[0]))defaults[key]=weapon;
                        M(T("dcu"),"o").Invoke(T("efk").GetProperty("Offense").GetValue(actor,null),null);
                        rng.SetValue(null,new Random(333));
                        var mods=Activator.CreateInstance(T("cmn"));
                        object attack=isRanged?rangedCalc.Invoke(null,new object[]{actor,target,3.0,mods,-10.0,1.0,false,
                            Enum.Parse(T("TimelapseVertigo.Rules.Items.AmmoType"),"Caliber_5_Std"),false,1.0,true,weapon,null,false,0.5}):
                            meleeCalc.Invoke(null,new object[]{actor,target,mods,-10.0,true,1.0,weapon,false});
                        if(!(bool)T("cwt").GetField("b").GetValue(attack) || (bool)T("cwt").GetField("e").GetValue(attack))
                            throw new InvalidOperationException("Expected normal hit.");
                        var damage=((IEnumerable)T("cwt").GetField("f").GetValue(attack)).Cast<object>();
                        samples.Add(damage.Where(x=>x.GetType().GetProperty("DamageType").GetValue(x,null).ToString()=="Mechanical").Sum(x=>(int)x.GetType().GetProperty("Amount").GetValue(x,null)));
                    }
                    bonuses.Add(new {level=level,ranged=isRanged,withoutFeat=samples[0],withFeat=samples[1],bonus=samples[1]-samples[0]});
                }
            }
            finally {rng.SetValue(null,previous);}
            return Json(new {ok=true,suite="feats",ripperRequirements=((IEnumerable)M(T("cln"),"j0").Invoke(ripper,null)).Cast<object>().Select(x=>x.ToString()).ToArray(),
                shieldRequirements=((IEnumerable)M(T("e2c"),"j0").Invoke(shield,null)).Cast<object>().Select(x=>x.ToString()).ToArray(),
                ripperMinLevel=T("ai8").GetProperty("MinimalLevel").GetValue(ripper,null),
                shieldMinLevel=T("ai8").GetProperty("MinimalLevel").GetValue(shield,null),
                expertiseDescription=M(T("b6t"),"at").Invoke(expertise,null),storedCap=T("b6t").GetField("a",BindingFlags.Static|BindingFlags.Public|BindingFlags.DeclaredOnly).GetValue(null),cases=cases,bonuses=bonuses});
        }
        private static string NamedWeapons()
        {
            var create=Map(0x06008903,"2230a9bcf0a95e8c3a1240312e5e019e83a57463edc021f1adc7995493823f6b","ez2","a");
            var tip=Map(0x0600bef2,"be029b6012a5dd66323e7d15c8a04001554976be4cbf4089e09c6890138abc01","cq4","g");
            var ap=Map(0x06009cb1,"eba0a4450e4fc07dd013c97560170509b89da1bde7ff52674f3045577686149d","dcu","av");
            var weapons=new Dictionary<string,object>();
            foreach(var path in new[]{"beretta99","beretta99_rf","balorshammer","supersteelcrowbar","tichromecrowbar","tungstencrowbar"})
                weapons.Add(path,create.Invoke(null,new object[]{"Weapons\\"+path}));
            weapons.Add("hawker5",MakeWeapon("ezh","PistolFrame1","5",false));
            weapons.Add("hawker762",MakeWeapon("ezh","PistolFrame1","762",false));
            weapons.Add("neoluger5",MakeWeapon("ezh","PistolFrame3","5",false));
            var rows=new List<object>();
            foreach(var pair in weapons)
            {
                var weapon=pair.Value;
                var def=T("coh").GetProperty("Definition").GetValue(weapon,null);
                Func<string> stored=()=>string.Join(" | ",((IList)game.ResolveMethod(0x06008973).Invoke(def,null)).Cast<object>().Select(x=>x.ToString()));
                string raw=stored();
                int rawAp=(int)game.ResolveMethod(0x0600898f).Invoke(def,null);
                var actor=Activator.CreateInstance(T("efk"));
                var defaults=(IDictionary)T("efk").GetProperty("DefaultWeapons").GetValue(actor,null);
                foreach(var key in Enum.GetValues(defaults.GetType().GetGenericArguments()[0]))defaults[key]=weapon;
                var offense=T("efk").GetProperty("Offense").GetValue(actor,null);
                M(T("dcu"),"o").Invoke(offense,null);
                int cost=(int)ap.Invoke(offense,null);
                var body=Activator.CreateInstance(T("ecs"));
                tip.Invoke(null,new[]{body,weapon,null});
                if(stored()!=raw || (int)game.ResolveMethod(0x0600898f).Invoke(def,null)!=rawAp)
                    throw new InvalidOperationException("Stored definition changed.");
                rows.Add(new {name=pair.Key,storedDamage=raw,storedAp=rawAp,calculatedAp=cost,tooltip=M(T("ecs"),"a").Invoke(body,null)});
            }
            return Json(new {ok=true,suite="named",results=rows});
        }
        private static string ExpandedWeapons()
        {
            var create=Map(0x06008903,"2230a9bcf0a95e8c3a1240312e5e019e83a57463edc021f1adc7995493823f6b","ez2","a");
            var tip=Map(0x0600bef2,"be029b6012a5dd66323e7d15c8a04001554976be4cbf4089e09c6890138abc01","cq4","g");
            var ap=Map(0x06009cb1,"eba0a4450e4fc07dd013c97560170509b89da1bde7ff52674f3045577686149d","dcu","av");
            var calc=Map(0x06009d2b,"443c6e14d06abc683f8ea39fd508fc34133acb8704963688d482685c5f834029","euf","a");
            var subtypes=new HashSet<string>{"Crossbow","Shotgun_Regular","Shotgun_Combat","Pistol_Laser","Pistol_Plasma","Pistol_Electro","Pistol_Sonic","Pistol_Acid_Blob","Pistol_Cryo_Blob","Pistol_Indendiary_Blob","LMG_9","LMG_44","Minigun_44","Minigun_127","GrenadeLauncher_25","GrenadeLauncher_40","RocketLauncher_84","RocketLauncher_40","RocketLauncher_66","FusionCannon"};
            var rows=new List<object>();
            var root=Path.Combine(Path.GetDirectoryName(Paths.ExecutablePath),"data","rules","items");
            foreach(var file in Directory.GetFiles(Path.Combine(root,"weapons"),"*.item",SearchOption.AllDirectories).OrderBy(x=>x))
            {
                var path=file.Substring(root.Length+1);path=path.Substring(0,path.Length-5);
                var weapon=create.Invoke(null,new object[]{path});
                if(weapon==null)continue;
                var def=T("coh").GetProperty("Definition").GetValue(weapon,null);
                if(!T("bke").IsInstanceOfType(def))continue;
                var subtype=game.ResolveMethod(0x06008963).Invoke(def,null);
                if(subtype==null || !subtypes.Contains(subtype.ToString()))continue;
                Func<string> stored=()=>string.Join(" | ",((IList)game.ResolveMethod(0x06008973).Invoke(def,null)).Cast<object>().Select(x=>x.ToString()));
                string raw=stored();int rawAp=(int)game.ResolveMethod(0x0600898f).Invoke(def,null);
                var actor=Activator.CreateInstance(T("efk"));var target=Activator.CreateInstance(T("efk"));
                var defaults=(IDictionary)T("efk").GetProperty("DefaultWeapons").GetValue(actor,null);
                foreach(var key in Enum.GetValues(defaults.GetType().GetGenericArguments()[0]))defaults[key]=weapon;
                var offense=T("efk").GetProperty("Offense").GetValue(actor,null);M(T("dcu"),"o").Invoke(offense,null);
                int cost=(int)ap.Invoke(offense,null);
                var body=Activator.CreateInstance(T("ecs"));tip.Invoke(null,new[]{body,weapon,null});
                string tooltip=(string)M(T("ecs"),"a").Invoke(body,null);
                object hits=null;string calculationError=null;
                try
                {
                    var ammo=Enum.Parse(T("TimelapseVertigo.Rules.Items.AmmoType"),"Caliber_5_Std");
                    var result=calc.Invoke(null,new object[]{actor,target,3.0,Activator.CreateInstance(T("cmn")),-10.0,1.0,false,ammo,false,1.0,true,weapon,null,false,0.5});
                    if(!(bool)T("cwt").GetField("b").GetValue(result) || (bool)T("cwt").GetField("e").GetValue(result))throw new InvalidOperationException("Expected normal hit");
                    hits=((IEnumerable)T("cwt").GetField("f").GetValue(result)).Cast<object>().Select(x=>new {type=x.GetType().GetProperty("DamageType").GetValue(x,null).ToString(),amount=x.GetType().GetProperty("Amount").GetValue(x,null)}).ToArray();
                }
                catch(Exception ex){calculationError=ex.GetBaseException().Message;}
                if(raw!=stored() || rawAp!=(int)game.ResolveMethod(0x0600898f).Invoke(def,null))throw new InvalidOperationException("Raw changed "+path);
                rows.Add(new {path=path,subtype=subtype.ToString(),storedDamage=raw,storedAp=rawAp,calculatedAp=cost,tooltip=tooltip,hits=hits,calculationError=calculationError});
            }
            return Json(new {ok=true,suite="expanded",results=rows});
        }
        private static IEnumerable<Tuple<string,string[],string[],int>> AdditionalRecipes()
        {
            for(int i=1;i<=5;i++)yield return Tuple.Create("bg",new[]{"basicParts"},new[]{"Weapons\\CrossbowParts"+i},1);
            foreach(string frame in new[]{"ShotgunFrame","CombatShotgunFrame"})
                for(int i=1;i<=3;i++)foreach(string barrel in new[]{"ShortShotgunBarrel","LongShotgunBarrel"})
                    yield return Tuple.Create("dmq",new[]{"frame","barrel"},new[]{"Weapons\\xpbl\\"+frame+i,"Weapons\\xpbl\\"+barrel},1);
            foreach(string emitter in new[]{"LaserEmitter","PlasmaDischarger","ElectroshockGenerator"})
                yield return Tuple.Create("cfm",new[]{"frame","projector","energyCore"},new[]{"Weapons\\EnergyPistolFrame","Weapons\\"+emitter,"EnergyCores\\PlasmaCore"},1);
            foreach(string collector in new[]{"AcidCollector","CryogenicCollector","IncendiaryCollector"})
                yield return Tuple.Create("dgl",new[]{"frame","dispenser","collector"},new[]{"Weapons\\ChemicalPistolFrame","Weapons\\BlobDispenser","Weapons\\"+collector},1);
            for(int i=1;i<=4;i++)foreach(string caliber in new[]{"9","44"})foreach(string mag in new[]{"LMGBeltMagazine50","LMGBoxMagazine45"})
                yield return Tuple.Create("y",new[]{"frame","barrel","magazine"},new[]{"Weapons\\xphw\\LMGFrame"+i,"Weapons\\Barrel"+caliber,"Weapons\\xphw\\"+mag},1);
            for(int i=1;i<=4;i++)foreach(string caliber in new[]{"44","127"})
                yield return Tuple.Create("bew",new[]{"frame","motor","barrel","magazine"},new[]{"Weapons\\xphw\\MinigunFrame"+i,"Weapons\\xphw\\MinigunMotorJumpstarter1","Weapons\\Barrel"+caliber,"Weapons\\xphw\\LMGBeltMagazine50"},6);
            for(int i=1;i<=4;i++)foreach(string barrel in new[]{"GrenadeLauncherBarrel25","GrenadeLauncherBarrel40","GrenadeLauncherBarrel25L","GrenadeLauncherBarrel40L"})
                foreach(string mag in new[]{"GrenadeLauncherBoxMagazine6","GrenadeLauncherRevolverCylinder4"})
                    yield return Tuple.Create("eg3",new[]{"frame","barrel","magazine"},new[]{"Weapons\\xphw\\GrenadeLauncherFrame"+i,"Weapons\\xphw\\"+barrel,"Weapons\\xphw\\"+mag},1);
            for(int i=1;i<=5;i++)for(int mechanism=1;mechanism<=3;mechanism++)
                yield return Tuple.Create("a6q",new[]{"launchTubeAssembly","firingMechanism"},new[]{"Weapons\\xphw\\RocketLauncherFrame"+i,"Weapons\\xphw\\RocketLauncherFiringMechanism"+mechanism},1);
            foreach(string metal in new[]{"Steel","TungstenSteel","SuperSteel","Tichrome"})
                foreach(string mold in new[]{"KnifeMold","DaggerMold","SerratedKnifeMold"})
                {
                    var parts=new[]{"MetalPlates\\"+metal,"Weapons\\"+mold,"Weapons\\KnifeHandle"};
                    yield return Tuple.Create("dqx",new[]{"metal","mold","handle"},parts,1);
                    foreach(string module in new[]{"Weapons\\ElectroshockGenerator","Weapons\\xpbl\\EnergyEdgeEmitter"})
                        yield return Tuple.Create("dqx",new[]{"metal","mold","handle","module","core"},parts.Concat(new[]{module,"EnergyCores\\PlasmaCore"}).ToArray(),1);
                }
            yield return Tuple.Create("bib",new[]{"metal","handle"},new[]{"MetalPlates\\Steel","Weapons\\SledgehammerHandle"},1);
        }
        private static object MakeAdditional(Tuple<string,string[],string[],int> spec,int quality)
        {
            var load=Map(0x06002f06,"f52076103604d3449ee9a0063df407c930b7d00594ebd01c32ed349ebeb593b4","zp","a");
            var recipe=Activator.CreateInstance(T(spec.Item1));
            var slots=(IDictionary)T("cwp").GetProperty("Slots").GetValue(recipe,null);
            var components=(IDictionary)Activator.CreateInstance(typeof(Dictionary<,>).MakeGenericType(typeof(string),T("coh")));
            foreach(string key in slots.Keys)components.Add(key,null);
            for(int i=0;i<spec.Item2.Length;i++)
            {
                var part=load.Invoke(null,new object[]{spec.Item3[i]});
                if(part==null)throw new InvalidOperationException("Missing component "+spec.Item3[i]);
                T("fv").GetProperty("QualityLevel").SetValue(part,quality,null);
                if(spec.Item4==6 && spec.Item2[i]=="barrel")T("coh").GetProperty("Stacks").SetValue(part,6,null);
                if(spec.Item2[i]=="soles")T("coh").GetProperty("Stacks").SetValue(part,2,null);
                components[spec.Item2[i]]=part;
            }
            var output=Map(0x060097d2,"0232b5bdb256d2366484995aa3803ceb4452f85a26c0813065a98b2e588d6164","cwp","a").Invoke(recipe,new object[]{null,components});
            return M(T("cfe"),"a").Invoke(output,null);
        }

        private static string BalanceCatalog(bool actorMode=false)
        {
            var feats=new List<object>();var recipes=new List<object>();var errors=new List<string>();
            var featType=T("ai8");var blueprint=T("cwp");var actor=actorMode?Activator.CreateInstance(T("efk")):null;
            foreach(var feat in ((IEnumerable)M(T("ck"),"b").Invoke(null,null)).Cast<object>())
            {
                try
                {
                    var t=feat.GetType();
                    if(!(bool)featType.GetProperty("Visible").GetValue(feat,null))continue;
                    var list=(IList)M(featType,"j0").Invoke(feat,null);
                    var requirements=new List<object>();
                    if(list!=null)for(int j=0;j<list.Count;j++)
                    {
                        var r=list[j];var rt=r.GetType();string kind=rt.FullName=="awr"?"ability":rt.FullName=="bap"?"skill":null;
                        int? value=kind==null?(int?)null:(int)M(rt.BaseType,"c").Invoke(r,null);
                        requirements.Add(new {index=j,text=r.ToString(),kind=kind,value=value});
                    }
                    feats.Add(new {id=t.Name,name=featType.GetProperty("LocalizedName").GetValue(feat,null),
                        editable=t.GetMethod("j0",BindingFlags.Instance|BindingFlags.Public|BindingFlags.DeclaredOnly,null,Type.EmptyTypes,null)!=null,purchasable=featType.GetProperty("Purchasable").GetValue(feat,null),enabled=featType.GetProperty("Enabled").GetValue(feat,null),
                        veteran=featType.GetProperty("Veteran").GetValue(feat,null),dlc=featType.GetProperty("DLC").GetValue(feat,null),
                        level=featType.GetProperty("MinimalLevel").GetValue(feat,null),requirements=requirements,description=M(T("qv"),"a",typeof(string),typeof(object[])).Invoke(null,new object[]{"Feats/"+M(featType,"wn").Invoke(feat,null),M(featType,"at").Invoke(feat,null)}),
                        parameters=((object[])M(featType,"at").Invoke(feat,null)).Select(v=>v==null?"":Convert.ToString(v,CultureInfo.InvariantCulture)).ToArray()});
                }
                catch(Exception e){errors.Add("feat "+feat.GetType().Name+": "+e.GetBaseException().Message);}
            }
            var slot=T("cgo");
            var pool=new List<Tuple<string,object>>();
            var itemRoot=Path.Combine(Path.GetDirectoryName(Paths.ExecutablePath),"data","rules","items");
            var loadComponent=Map(0x06002f06,"f52076103604d3449ee9a0063df407c930b7d00594ebd01c32ed349ebeb593b4","zp","a");
            var loadItem=Map(0x06008903,"2230a9bcf0a95e8c3a1240312e5e019e83a57463edc021f1adc7995493823f6b","ez2","a");
            foreach(var category in new[]{"components","ammo","expendables","consumables","weapons","armor","devices","grenades","traps"})
            {
                var root=Path.Combine(itemRoot,category);
                foreach(var file in Directory.GetFiles(root,"*.item",SearchOption.AllDirectories).OrderBy(x=>x))
                {
                    string path=file.Substring(root.Length+1);path=path.Substring(0,path.Length-5);
                    try
                    {
                        var item=category=="components"?loadComponent.Invoke(null,new object[]{path}):loadItem.Invoke(null,new object[]{category+"\\"+path});
                        if(item!=null)pool.Add(Tuple.Create(category+"\\"+path,item));
                    }catch{}
                }
            }
            try
            {
                var weapon=MakeWeapon("ezh","PistolFrame1","5",false,40);
                if(weapon!=null)pool.Add(Tuple.Create("Crafted Q40 Hawker",weapon));
            }catch{}
            foreach(var t in game.Assembly.GetTypes().Where(t=>blueprint.IsAssignableFrom(t)&&!t.IsAbstract&&t.GetConstructor(Type.EmptyTypes)!=null))
            {
                try
                {
                    var recipe=Activator.CreateInstance(t);
                    var ingredients=new List<object>();var skillSamples=new List<object>();
                    foreach(DictionaryEntry entry in (IDictionary)blueprint.GetProperty("Slots").GetValue(recipe,null))
                        ingredients.Add(new {key=entry.Key,label=slot.GetField("c").GetValue(entry.Value),count=slot.GetField("d").GetValue(entry.Value),optional=slot.GetField("b").GetValue(entry.Value)});
                    // Verified representative component sets, sampled at three qualities.
                    string[] keys=null,paths=null;
                    if(t.Name=="drk"){keys=new[]{"blood","electrolyte","taurine","syringe"};paths=new[]{"Chemicals\\Blood","Chemicals\\OrganicGelElectrolyte","Chemicals\\Taurine","Medical\\Syringe"};}
                    if(t.Name=="c8n"){keys=new[]{"chem","bondingAgent","vial"};paths=new[]{"Chemicals\\Acid","Chemicals\\BondingAgent","Medical\\Vial"};}
                    if(new[]{"ezh","d81","dp","coo"}.Contains(t.Name))
                    {
                        var frame=t.Name=="ezh"?"PistolFrame1":t.Name=="d81"?"SmgFrame1":t.Name=="dp"?"AssaultRifleFrame1":"SniperFrame3";
                        keys=t.Name=="coo"?new[]{"frame","barrel","scope"}:new[]{"frame","barrel"};
                        paths=t.Name=="coo"?new[]{"Weapons\\"+frame,"Weapons\\Barrel762","Weapons\\Scope"}:new[]{"Weapons\\"+frame,t.Name=="dp"?"Weapons\\Barrel762":"Weapons\\Barrel5"};
                    }
                    if(keys!=null)
                    {
                        var load=Map(0x06002f06,"f52076103604d3449ee9a0063df407c930b7d00594ebd01c32ed349ebeb593b4","zp","a");
                        var craft=Map(0x060097d2,"0232b5bdb256d2366484995aa3803ceb4452f85a26c0813065a98b2e588d6164","cwp","a");
                        foreach(int q in keys[0]=="frame"?new[]{20,40,60}:new[]{0})
                        {
                            var parts=(IDictionary)Activator.CreateInstance(typeof(Dictionary<,>).MakeGenericType(typeof(string),T("coh")));
                            foreach(DictionaryEntry slotEntry in (IDictionary)blueprint.GetProperty("Slots").GetValue(recipe,null))parts.Add(slotEntry.Key,null);
                            for(int n=0;n<keys.Length;n++)
                            {
                                var part=load.Invoke(null,new object[]{paths[n]});
                                if(keys[n]=="frame")T("fv").GetProperty("QualityLevel").SetValue(part,q,null);
                                T("coh").GetProperty("Stacks").SetValue(part,keys[n]=="vial"?10:keys[n]=="blood"?3:1,null);
                                parts[keys[n]]=part;
                            }
                            var result=craft.Invoke(recipe,new object[]{actor,parts});
                            var output=M(T("cfe"),"a").Invoke(result,null);
                            if(output!=null && (bool)T("cfe").GetField("d").GetValue(result))
                                skillSamples.Add(new {quality=q,requirements=T("cfe").GetField("b").GetValue(result),output=T("coh").GetProperty("Stacks").GetValue(output,null),outputs=((IList)T("cfe").GetField("a").GetValue(result)).Cast<object>().Select(o=>new {name=M(T("bk3"),"az").Invoke(T("coh").GetProperty("Definition").GetValue(o,null),null),count=T("coh").GetProperty("Stacks").GetValue(o,null)}).ToArray(),components=keys.Select(k=>(string)M(T("bk3"),"az").Invoke(T("coh").GetProperty("Definition").GetValue(parts[k],null),null)).ToArray()});
                        }
                    }
                    if(skillSamples.Count==0)skillSamples.AddRange(SampleRecipe(recipe,pool,actor));
                    recipes.Add(new {samples=skillSamples,id=t.Name,name=blueprint.GetProperty("LocalizedName").GetValue(recipe,null),category=blueprint.GetProperty("Category").GetValue(recipe,null).ToString(),
                        batch=blueprint.GetProperty("BatchSize").GetValue(recipe,null),maxBatches=blueprint.GetProperty("MaxStack").GetValue(recipe,null),
                        disassemble=blueprint.GetProperty("CanDisassemble").GetValue(recipe,null),description=M(blueprint,"xi").Invoke(recipe,null),ingredients=ingredients});
                }
                catch(Exception e){errors.Add("recipe "+t.Name+": "+e.GetBaseException().Message);}
            }
            return Json(new {ok=true,suite=actorMode?"recipe-actor-catalog":"balance-catalog",build="c76248ff1082ce852fbcec25349cd2e15a80696bcee3f1b7e1d74bb19daa8a7c",feats=feats,recipes=recipes,errors=errors});
        }

        private static IEnumerable<object> SampleRecipe(object recipe,List<Tuple<string,object>> pool,object actor)
        {
            var result=new List<object>();var slot=T("cgo");var blueprint=T("cwp");
            var slots=(IDictionary)blueprint.GetProperty("Slots").GetValue(recipe,null);
            var required=new List<Tuple<string,int,List<Tuple<string,object>>>>();
            var match=M(T("cb6"),"ahb",T("coh"));
            foreach(DictionaryEntry e in slots)
            {
                if((bool)slot.GetField("b").GetValue(e.Value))continue;
                var filter=slot.GetField("a").GetValue(e.Value);
                var choices=new List<Tuple<string,object>>();
                foreach(var item in pool)
                    try{if((bool)match.Invoke(filter,new[]{item.Item2}))choices.Add(item);}catch{}
                if(choices.Count==0)return result;
                required.Add(Tuple.Create((string)e.Key,(int)slot.GetField("d").GetValue(e.Value),choices));
            }
            if(required.Count==0)return result;
            var craft=Map(0x060097d2,"0232b5bdb256d2366484995aa3803ceb4452f85a26c0813065a98b2e588d6164","cwp","a");
            var stacks=T("coh").GetProperty("Stacks");var indices=new int[required.Count];
            var clone=M(T("coh"),"fy");
            for(int attempt=0;attempt<256;attempt++)
            {
                try
                {
                    var parts=(IDictionary)Activator.CreateInstance(typeof(Dictionary<,>).MakeGenericType(typeof(string),T("coh")));
                    foreach(DictionaryEntry e in slots)parts.Add(e.Key,null);
                    var names=new List<string>();
                    for(int j=0;j<required.Count;j++)
                    {
                        var item=required[j].Item3[indices[j]];
                        var copy=clone.Invoke(item.Item2,null);
                        stacks.SetValue(copy,required[j].Item2,null);parts[required[j].Item1]=copy;
                        names.Add((string)M(T("bk3"),"az").Invoke(T("coh").GetProperty("Definition").GetValue(copy,null),null));
                    }
                    var r=craft.Invoke(recipe,new object[]{actor,parts});
                    var output=M(T("cfe"),"a").Invoke(r,null);
                    if(output!=null&&(bool)T("cfe").GetField("d").GetValue(r))
                    {
                        var outputs=((IList)T("cfe").GetField("a").GetValue(r)).Cast<object>().Select(o=>new {name=M(T("bk3"),"az").Invoke(T("coh").GetProperty("Definition").GetValue(o,null),null),count=stacks.GetValue(o,null)}).ToArray();
                        result.Add(new {quality=0,requirements=T("cfe").GetField("b").GetValue(r),output=stacks.GetValue(output,null),outputs=outputs,components=names});
                        return result;
                    }
                }catch{}
                int k=indices.Length-1;
                while(k>=0&&++indices[k]>=required[k].Item3.Count){indices[k]=0;k--;}
                if(k<0)break;
            }
            return result;
        }

        private static string CraftedCheck()
        {
            var tip=Map(0x0600bef2,"be029b6012a5dd66323e7d15c8a04001554976be4cbf4089e09c6890138abc01","cq4","g");
            var ap=Map(0x06009cb1,"eba0a4450e4fc07dd013c97560170509b89da1bde7ff52674f3045577686149d","dcu","av");
            var rows=new List<object>();
            foreach(var spec in AdditionalRecipes())
            {
                var weapon=MakeAdditional(spec,40);if(weapon==null)continue;
                var def=T("coh").GetProperty("Definition").GetValue(weapon,null);
                Func<string> stored=()=>string.Join(" | ",((IList)game.ResolveMethod(0x06008973).Invoke(def,null)).Cast<object>().Select(x=>x.ToString()));
                string raw=stored();int rawAp=(int)game.ResolveMethod(0x0600898f).Invoke(def,null);
                var actor=Activator.CreateInstance(T("efk"));
                var defaults=(IDictionary)T("efk").GetProperty("DefaultWeapons").GetValue(actor,null);
                foreach(var key in Enum.GetValues(defaults.GetType().GetGenericArguments()[0]))defaults[key]=weapon;
                var offense=T("efk").GetProperty("Offense").GetValue(actor,null);M(T("dcu"),"o").Invoke(offense,null);
                var cost=(int)ap.Invoke(offense,null);var body=Activator.CreateInstance(T("ecs"));tip.Invoke(null,new[]{body,weapon,null});
                if(raw!=stored()||rawAp!=(int)game.ResolveMethod(0x0600898f).Invoke(def,null))throw new InvalidOperationException("Stored weapon changed.");
                rows.Add(new {key=string.Join("|",spec.Item3),visual=game.ResolveMethod(0x060089de).Invoke(def,null),subtype=game.ResolveMethod(0x06008963).Invoke(def,null).ToString(),storedDamage=raw,storedAp=rawAp,calculatedAp=cost,tooltip=M(T("ecs"),"a").Invoke(body,null)});
            }
            return Json(new {ok=true,suite="crafted-check",results=rows});
        }

        private static string WeaponCatalog()
        {
            var create=Map(0x06008903,"2230a9bcf0a95e8c3a1240312e5e019e83a57463edc021f1adc7995493823f6b","ez2","a");
            var name=Map(0x060089da,"9cd3828324098c56dde2cbe6b6e18e99304a065b3ad09a6f8d1f455eb6cf080a","bk3","az");
            var id=Map(0x060089e2,"fd07f583ce562732939acc7ca4bf71fde94f54d60d69ef0d5fa732243df7c8be","bk3","a5");
            var visual=Map(0x060089de,"f2c628b39c5cbf77aac3565ff7a6980da3f8bf421b1b1fbb49bcd7c91ecee85f","bk3","a3");
            var tip=Map(0x0600bef2,"be029b6012a5dd66323e7d15c8a04001554976be4cbf4089e09c6890138abc01","cq4","g");
            var rows=new List<object>();var skipped=new List<string>();
            Action<object,string,string> add=(weapon,path,model)=>{
                if(weapon==null){skipped.Add(path);return;}
                var def=T("coh").GetProperty("Definition").GetValue(weapon,null);
                if(!T("bke").IsInstanceOfType(def)){skipped.Add(path);return;}
                var subtype=game.ResolveMethod(0x06008963).Invoke(def,null);
                if(subtype==null){skipped.Add(path);return;}
                var raw=(IList)game.ResolveMethod(0x06008973).Invoke(def,null);
                var body=Activator.CreateInstance(T("ecs"));tip.Invoke(null,new[]{body,weapon,null});
                rows.Add(new {tooltip=M(T("ecs"),"a").Invoke(body,null),value=T("coh").GetProperty("SingleItemValue").GetValue(weapon,null),weight=T("coh").GetProperty("SingleItemWeight").GetValue(weapon,null),durability=T("coh").GetProperty("MaxDurability").GetValue(weapon,null),battery=T("coh").GetProperty("MaxBattery").GetValue(weapon,null),name=name.Invoke(def,null),id=id.Invoke(def,null),visual=visual.Invoke(def,null),path=path,model=model,subtype=subtype.ToString(),
                    damage=string.Join(" | ",raw.Cast<object>().Select(x=>x.ToString())),ap=game.ResolveMethod(0x0600898f).Invoke(def,null),
                    crit=game.ResolveMethod(0x06008980).Invoke(def,null),critBonus=game.ResolveMethod(0x06008982).Invoke(def,null),
                    precision=game.ResolveMethod(0x06008993).Invoke(def,null),range=game.ResolveMethod(0x0600897a).Invoke(def,null),
                    maxRange=game.ResolveMethod(0x06008978).Invoke(def,null),burst=game.ResolveMethod(0x06008995).Invoke(def,null),
                    rounds=game.ResolveMethod(0x06008997).Invoke(def,null),reload=game.ResolveMethod(0x06008991).Invoke(def,null)});
            };
            var root=Path.Combine(Path.GetDirectoryName(Paths.ExecutablePath),"data","rules","items");
            foreach(var file in Directory.GetFiles(Path.Combine(root,"weapons"),"*.item",SearchOption.AllDirectories).OrderBy(x=>x))
            {
                var path=file.Substring(root.Length+1);path=path.Substring(0,path.Length-5);
                try{add(create.Invoke(null,new object[]{path}),path,null);}
                catch(Exception e){skipped.Add(path+": "+e.GetBaseException().Message);}
            }
            foreach(var family in new[]{
                new {Recipe="ezh",Frame="PistolFrame",Scope=false,Names=new[]{"Hawker","Hammerer","Neo Luger","Falchion"},Calibers=new[]{"5 762","762 9 44","5 9","762 9"}},
                new {Recipe="d81",Frame="SmgFrame",Scope=false,Names=new[]{"Jaguar","Steel Cat","Jackrabbit","Impala"},Calibers=new[]{"5 762","762 86","5","5 762"}},
                new {Recipe="dp",Frame="AssaultRifleFrame",Scope=false,Names=new[]{"Marauder","Huszar","Hornet","Chimera"},Calibers=new[]{"762 86","86 9","762 86 9","86 9"}},
                new {Recipe="coo",Frame="SniperFrame",Scope=true,Names=new[]{"Corsair","Harbinger","Reaper","Spearhead"},Calibers=new[]{"762 86 127","86 127","762 86","762"}}})
                for(int i=0;i<4;i++)foreach(var caliber in family.Calibers[i].Split(' '))
                    add(MakeWeapon(family.Recipe,family.Frame+(i+1),caliber,family.Scope,40),null,family.Names[i]);
            foreach(var recipe in AdditionalRecipes())
            {
                try
                {
                    var weapon=MakeAdditional(recipe,40);
                    if(weapon!=null)add(weapon,null,"additional");
                }
                catch(Exception e){skipped.Add("craft "+recipe.Item1+": "+e.GetBaseException().Message);}
            }
            return Json(new {ok=true,suite="catalog",build="c76248ff1082ce852fbcec25349cd2e15a80696bcee3f1b7e1d74bb19daa8a7c",results=rows,skipped=skipped});
        }
        private static string Melee()
        {
            var create=Map(0x06008903,"2230a9bcf0a95e8c3a1240312e5e019e83a57463edc021f1adc7995493823f6b","ez2","a");
            var load=Map(0x06002f06,"f52076103604d3449ee9a0063df407c930b7d00594ebd01c32ed349ebeb593b4","zp","a");
            var craft=Map(0x060097d2,"0232b5bdb256d2366484995aa3803ceb4452f85a26c0813065a98b2e588d6164","cwp","a");
            var calc=Map(0x06009d27,"512e991ba69c5480b4db40da4df4c250de58abb740730e9bea782c271fd19f68","euf","a");
            var ap=Map(0x06009cb1,"eba0a4450e4fc07dd013c97560170509b89da1bde7ff52674f3045577686149d","dcu","av");
            var tip=Map(0x0600bef2,"be029b6012a5dd66323e7d15c8a04001554976be4cbf4089e09c6890138abc01","cq4","g");
            var rng=T("euf").GetFields(BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.DeclaredOnly).Single(f=>f.FieldType==typeof(Random));
            var previous=rng.GetValue(null);
            var weapons=new Dictionary<string,object>();
            foreach(var name in new[]{"Jackknife","BoningKnife","SteelCrowbar","BalorsHammer","BoxingGloves","xpbl\\SormirBarenSkerderSword","DefaultUnarmed"})
                weapons.Add(name,create.Invoke(null,new object[]{"Weapons\\"+name}));
            foreach(var spec in new[]{
                new {Name="Crafted knife",Recipe="dqx",Keys=new[]{"metal","mold","handle"},Paths=new[]{"MetalPlates\\Steel","Weapons\\KnifeMold","Weapons\\KnifeHandle"}},
                new {Name="Crafted dagger",Recipe="dqx",Keys=new[]{"metal","mold","handle"},Paths=new[]{"MetalPlates\\Steel","Weapons\\DaggerMold","Weapons\\KnifeHandle"}},
                new {Name="Crafted serrated knife",Recipe="dqx",Keys=new[]{"metal","mold","handle"},Paths=new[]{"MetalPlates\\Steel","Weapons\\SerratedKnifeMold","Weapons\\KnifeHandle"}},
                new {Name="Leather gloves",Recipe="nj",Keys=new[]{"material"},Paths=new[]{"Leather\\RathoundLeather"}},
                new {Name="Metal gloves",Recipe="nj",Keys=new[]{"material"},Paths=new[]{"MetalPlates\\Steel"}},
                new {Name="Crafted spear",Recipe="afl",Keys=new[]{"metal","shaft"},Paths=new[]{"MetalPlates\\Steel","Weapons\\xpbl\\SpearShaft"}},
                new {Name="Straight machete",Recipe="akk",Keys=new[]{"metal","mold","handle"},Paths=new[]{"MetalPlates\\Steel","Weapons\\xpbl\\StraightMacheteBladeMold","Weapons\\xpbl\\MacheteHandle"}},
                new {Name="Curved machete",Recipe="akk",Keys=new[]{"metal","mold","handle"},Paths=new[]{"MetalPlates\\Steel","Weapons\\xpbl\\CurvedMacheteBladeMold","Weapons\\xpbl\\MacheteHandle"}}})
            {
                var recipe=Activator.CreateInstance(T(spec.Recipe));
                var slots=(IDictionary)T("cwp").GetProperty("Slots").GetValue(recipe,null);
                var components=(IDictionary)Activator.CreateInstance(typeof(Dictionary<,>).MakeGenericType(typeof(string),T("coh")));
                foreach(string key in slots.Keys)components.Add(key,null);
                for(int i=0;i<spec.Keys.Length;i++)
                {
                    var part=load.Invoke(null,new object[]{spec.Paths[i]});
                    if(part==null)throw new InvalidOperationException("Missing "+spec.Paths[i]);
                    T("fv").GetProperty("QualityLevel").SetValue(part,40,null);
                    components[spec.Keys[i]]=part;
                }
                var result=craft.Invoke(recipe,new object[]{null,components});
                weapons.Add(spec.Name,M(T("cfe"),"a").Invoke(result,null));
            }
            var rows=new List<object>();
            try
            {
                foreach(var pair in weapons)
                {
                    var weapon=pair.Value;
                    if(weapon==null)throw new InvalidOperationException("Missing weapon "+pair.Key);
                    var def=T("coh").GetProperty("Definition").GetValue(weapon,null);
                    var subtype=game.ResolveMethod(0x06008963).Invoke(def,null);
                    var raw=(IList)game.ResolveMethod(0x06008973).Invoke(def,null);
                    string stored=string.Join(" | ",raw.Cast<object>().Select(x=>x.ToString()));
                    int storedAp=(int)game.ResolveMethod(0x0600898f).Invoke(def,null);
                    var actor=Activator.CreateInstance(T("efk"));
                    var target=Activator.CreateInstance(T("efk"));
                    var offense=T("efk").GetProperty("Offense").GetValue(actor,null);
                    var defaults=(IDictionary)T("efk").GetProperty("DefaultWeapons").GetValue(actor,null);
                    foreach(var key in Enum.GetValues(defaults.GetType().GetGenericArguments()[0]))defaults[key]=weapon;
                    M(T("dcu"),"o").Invoke(offense,null);
                    int cost=(int)ap.Invoke(offense,null);
                    var text=Activator.CreateInstance(T("ecs"));
                    tip.Invoke(null,new[]{text,weapon,null});
                    string tooltip=(string)M(T("ecs"),"a").Invoke(text,null);
                    var hits=new List<object>();
                    foreach(int seed in new[]{1,22,333})
                    {
                        rng.SetValue(null,new Random(seed));
                        var result=calc.Invoke(null,new object[]{actor,target,Activator.CreateInstance(T("cmn")),-10.0,true,1.0,weapon,false});
                        if(!(bool)T("cwt").GetField("b").GetValue(result) || (bool)T("cwt").GetField("e").GetValue(result))
                            throw new InvalidOperationException("Expected noncritical melee hit "+pair.Key);
                        var damage=(IEnumerable)T("cwt").GetField("f").GetValue(result);
                        hits.Add(damage.Cast<object>().Select(x=>new {type=x.GetType().GetProperty("DamageType").GetValue(x,null).ToString(),
                            amount=x.GetType().GetProperty("Amount").GetValue(x,null)}).ToArray());
                    }
                    if(stored!=string.Join(" | ",raw.Cast<object>().Select(x=>x.ToString())) || storedAp!=(int)game.ResolveMethod(0x0600898f).Invoke(def,null))
                        throw new InvalidOperationException("Stored melee definition changed.");
                    rows.Add(new {name=pair.Key,subtype=subtype==null?"null":subtype.ToString(),storedDamage=stored,storedAp=storedAp,calculatedAp=cost,tooltip=tooltip,hits=hits});
                }
            }
            finally {rng.SetValue(null,previous);}
            return Json(new {ok=true,suite="melee",results=rows});
        }
        private static string EquipmentCosts()
        {
            var load=Map(0x06002f06,"f52076103604d3449ee9a0063df407c930b7d00594ebd01c32ed349ebeb593b4","zp","a");
            var craft=Map(0x060097d2,"0232b5bdb256d2366484995aa3803ceb4452f85a26c0813065a98b2e588d6164","cwp","a");
            var factory=Map(0x0600c465,"1f3ccc0100e578aae4414ae2fcf651ab80145c9d2862d1a023ac12c19be7407d","ahu","a");
            var flags=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.DeclaredOnly;
            var count=T("cgo").GetField("d");
            var stacks=T("coh").GetProperty("Stacks");
            var actor=Activator.CreateInstance(T("efk"));
            var rows=new List<object>();
            foreach(var spec in new[]{
                new {Recipe="bew",Key="barrel",Raw=6,Reduced=3,Keys=new[]{"frame","motor","barrel","magazine"},Paths=new[]{"Weapons\\xphw\\MinigunFrame1","Weapons\\xphw\\MinigunMotorJumpstarter1","Weapons\\Barrel44","Weapons\\xphw\\LMGBeltMagazine50"}},
                new {Recipe="cl",Key="scraps",Raw=50,Reduced=25,Keys=new[]{"scraps"},Paths=new[]{"Scraps\\FabricScraps"}},
                new {Recipe="asn",Key="mech_scraps",Raw=150,Reduced=75,Keys=new[]{"mech_scraps","electronic_scraps"},Paths=new[]{"Scraps\\MetalScraps","Scraps\\ElectronicScraps"}},
                new {Recipe="asn",Key="electronic_scraps",Raw=75,Reduced=35,Keys=new[]{"mech_scraps","electronic_scraps"},Paths=new[]{"Scraps\\MetalScraps","Scraps\\ElectronicScraps"}},
                new {Recipe="aol",Key="opticalFiber",Raw=10,Reduced=5,Keys=new[]{"lens","opticalFiber","eyepiece"},Paths=new[]{"Armors\\AdaptiveLens","Devices\\xpbl\\OpticalFiber","Devices\\xpbl\\EndoscopeEyepiece"}},
                new {Recipe="d46",Key="soles",Raw=2,Reduced=1,Keys=new[]{"material","soles"},Paths=new[]{"Fabric\\AluminizedCloth","Armors\\RubberSole"}},
                new {Recipe="aw7",Key="soles",Raw=2,Reduced=1,Keys=new[]{"material","padding","soles"},Paths=new[]{"Leather\\AncientRathoundLeather","Padding\\GalvanicFoamPadding","Armors\\RubberSole"}},
                new {Recipe="dfq",Key="primaryScraps",Raw=40,Reduced=20,Keys=new[]{"primaryScraps"},Paths=new[]{"Scraps\\ElectronicScraps"}},
                new {Recipe="dfq",Key="secondaryScraps",Raw=40,Reduced=20,Keys=new[]{"primaryScraps","secondaryScraps"},Paths=new[]{"Scraps\\ElectronicScraps","Scraps\\ElectronicScraps"}},
                new {Recipe="eez",Key="tnt",Raw=5,Reduced=3,Keys=new[]{"container","tnt","timer"},Paths=new[]{"Containers\\CardboardContainer","Explosives\\RawTNT","Devices\\DigitalTimer"}}
            })
            {
                var recipe=Activator.CreateInstance(T(spec.Recipe));
                var slots=(IDictionary)T("cwp").GetProperty("Slots").GetValue(recipe,null);
                var slot=slots[spec.Key];if((int)count.GetValue(slot)!=spec.Raw)throw new InvalidOperationException("Unexpected cost "+spec.Recipe);
                var ui=System.Runtime.Serialization.FormatterServices.GetUninitializedObject(T("ahu"));
                T("ahu").GetFields(flags).Single(f=>f.FieldType==T("efk")).SetValue(ui,actor);
                T("ahu").GetFields(flags).Single(f=>f.FieldType==T("cwp")).SetValue(ui,recipe);
                var patch=Harmony.GetPatchInfo(factory);
                var prefix=patch==null?null:patch.Prefixes.SingleOrDefault(p=>p.PatchMethod.DeclaringType.FullName=="UnderrailBalance.Plugin.CraftingMaterialPatch");
                object uiSlot=slot;
                if(prefix!=null){var args=new[]{ui,slot};prefix.PatchMethod.Invoke(null,args);uiSlot=args[1];}
                var control=System.Runtime.Serialization.FormatterServices.GetUninitializedObject(T("emy"));
                T("emy").GetFields(flags).Single(f=>f.FieldType==T("cgo")).SetValue(control,uiSlot);
                var samples=new List<object>();
                foreach(var test in new[]{new {Name="native",Actor=(object)null,Qty=spec.Raw},new {Name="full",Actor=actor,Qty=spec.Raw},new {Name="reduced",Actor=actor,Qty=spec.Reduced},new {Name="insufficient",Actor=actor,Qty=spec.Reduced-1},new {Name="nativeRepeat",Actor=(object)null,Qty=spec.Raw}})
                {
                    var parts=(IDictionary)Activator.CreateInstance(typeof(Dictionary<,>).MakeGenericType(typeof(string),T("coh")));
                    foreach(DictionaryEntry e in slots)parts.Add(e.Key,null);
                    for(int i=0;i<spec.Keys.Length;i++)
                    {
                        var part=load.Invoke(null,new object[]{spec.Paths[i]});
                        if(part==null)throw new InvalidOperationException("Missing "+spec.Paths[i]);
                        stacks.SetValue(part,spec.Keys[i]==spec.Key?test.Qty:(int)count.GetValue(slots[spec.Keys[i]]),null);
                        parts[spec.Keys[i]]=part;
                    }
                    var result=craft.Invoke(recipe,new[]{test.Actor,parts});
                    var valid=(bool)T("cfe").GetField("d").GetValue(result);
                    var output=M(T("cfe"),"a").Invoke(result,null);
                    var remainder=(IDictionary)T("cfe").GetField("c").GetValue(result);
                    int? left=valid?(remainder.Contains(spec.Key)?(int)stacks.GetValue(remainder[spec.Key],null):0):(int?)null;
                    if((int)count.GetValue(slot)!=spec.Raw||(int)stacks.GetValue(parts[spec.Key],null)!=test.Qty)throw new InvalidOperationException("Native state mutated");
                    T("emy").GetFields(flags).Single(f=>f.FieldType==T("coh")).SetValue(control,parts[spec.Key]);
                    samples.Add(new {name=test.Name,quantity=test.Qty,valid=valid,leftover=left,output=output==null?0:(int)stacks.GetValue(output,null),uiInsufficient=(bool)M(T("emy"),"ath").Invoke(control,null)});
                }
                rows.Add(new {recipe=spec.Recipe,key=spec.Key,stored=spec.Raw,displayed=(int)count.GetValue(uiSlot),reduced=spec.Reduced,samples=samples});
            }
            return Json(new {ok=true,suite="equipment-costs",results=rows});
        }

        private static string Materials()
        {
            var load=Map(0x06002f06,"f52076103604d3449ee9a0063df407c930b7d00594ebd01c32ed349ebeb593b4","zp","a");
            var craft=Map(0x060097d2,"0232b5bdb256d2366484995aa3803ceb4452f85a26c0813065a98b2e588d6164","cwp","a");
            var factory=Map(0x0600c465,"1f3ccc0100e578aae4414ae2fcf651ab80145c9d2862d1a023ac12c19be7407d","ahu","a");
            var slotTooltip=Map(0x0600bedc,"391f66279dabe7699a03b4dd6a0102ed57335adeb5ffe793b1b91637f46dce33","cq4","a");
            var stacks=T("coh").GetProperty("Stacks");
            var actor=Activator.CreateInstance(T("efk"));
            var flags=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.DeclaredOnly;
            var count=T("cgo").GetField("d");
            var rows=new List<object>();
            foreach(var spec in new[]{
                new {Name="Advanced Health Hypo",Recipe="drk",Key="blood",Raw=3,Reduced=2,Full=5,
                    Keys=new[]{"blood","electrolyte","taurine","syringe"},
                    Paths=new[]{"Chemicals\\Blood","Chemicals\\OrganicGelElectrolyte","Chemicals\\Taurine","Medical\\Syringe"}},
                new {Name="Chemical Ammo",Recipe="c8n",Key="vial",Raw=10,Reduced=5,Full=12,
                    Keys=new[]{"chem","bondingAgent","vial"},
                    Paths=new[]{"Chemicals\\Acid","Chemicals\\BondingAgent","Medical\\Vial"}}})
            {
                var recipe=Activator.CreateInstance(T(spec.Recipe));
                var slots=(IDictionary)T("cwp").GetProperty("Slots").GetValue(recipe,null);
                var slot=slots[spec.Key];
                if((int)count.GetValue(slot)!=spec.Raw)throw new InvalidOperationException("Unexpected recipe count.");
                var ui=System.Runtime.Serialization.FormatterServices.GetUninitializedObject(T("ahu"));
                T("ahu").GetFields(flags).Single(f=>f.FieldType==T("efk")).SetValue(ui,actor);
                T("ahu").GetFields(flags).Single(f=>f.FieldType==T("cwp")).SetValue(ui,recipe);
                var patch=Harmony.GetPatchInfo(factory);
                var prefix=patch==null?null:patch.Prefixes.SingleOrDefault(p=>p.PatchMethod.DeclaringType.FullName=="UnderrailBalance.Plugin.CraftingMaterialPatch");
                object uiSlot=slot;
                if(prefix!=null)
                {
                    var arguments=new[]{ui,slot};
                    prefix.PatchMethod.Invoke(null,arguments);
                    uiSlot=arguments[1];
                }
                var control=System.Runtime.Serialization.FormatterServices.GetUninitializedObject(T("emy"));
                T("emy").GetFields(flags).Single(f=>f.FieldType==T("cgo")).SetValue(control,uiSlot);
                int displayed=(int)count.GetValue(uiSlot);
                var tooltip=(string)M(T("ecs"),"a").Invoke(slotTooltip.Invoke(null,new[]{uiSlot}),null);
                var results=new List<object>();
                foreach(var test in new[]{
                    new {Name="native",Actor=(object)null,Quantity=spec.Full},
                    new {Name="full",Actor=actor,Quantity=spec.Full},
                    new {Name="reduced",Actor=actor,Quantity=spec.Reduced},
                    new {Name="insufficient",Actor=actor,Quantity=spec.Reduced-1},
                    new {Name="nativeRepeat",Actor=(object)null,Quantity=spec.Full}})
                {
                    var parts=(IDictionary)Activator.CreateInstance(typeof(Dictionary<,>).MakeGenericType(typeof(string),T("coh")));
                    for(int i=0;i<spec.Keys.Length;i++)
                    {
                        var part=load.Invoke(null,new object[]{spec.Paths[i]});
                        if(part==null)throw new InvalidOperationException("Missing "+spec.Paths[i]);
                        stacks.SetValue(part,spec.Keys[i]==spec.Key?test.Quantity:2,null);
                        parts.Add(spec.Keys[i],part);
                    }
                    var result=craft.Invoke(recipe,new[]{test.Actor,parts});
                    var valid=(bool)T("cfe").GetField("d").GetValue(result);
                    var output=M(T("cfe"),"a").Invoke(result,null);
                    var remainder=(IDictionary)T("cfe").GetField("c").GetValue(result);
                    int? left=valid?(remainder.Contains(spec.Key)?(int)stacks.GetValue(remainder[spec.Key],null):0):(int?)null;
                    if(valid)
                        foreach(var key in spec.Keys.Where(k=>k!=spec.Key))
                            if(!remainder.Contains(key) || (int)stacks.GetValue(remainder[key],null)!=1)
                                throw new InvalidOperationException("Single-unit cost changed: "+key);
                    if((int)stacks.GetValue(parts[spec.Key],null)!=test.Quantity || (int)count.GetValue(slot)!=spec.Raw)
                        throw new InvalidOperationException("Recipe or input mutated.");
                    // The real slot control uses the cloned slot's count for its insufficient-stack state.
                    T("emy").GetFields(flags).Single(f=>f.FieldType==T("coh")).SetValue(control,parts[spec.Key]);
                    bool insufficient=(bool)M(T("emy"),"ath").Invoke(control,null);
                    results.Add(new {name=test.Name,quantity=test.Quantity,valid=valid,leftover=left,output=output==null?0:(int)stacks.GetValue(output,null),uiInsufficient=insufficient});
                }
                rows.Add(new {name=spec.Name,stored=spec.Raw,displayed=displayed,patchEnabled=prefix!=null,tooltip=tooltip,results=results});
            }
            return Json(new {ok=true,suite="materials",results=rows});
        }
        private static string Crafting()
        {
            var load=Map(0x06002f06,"f52076103604d3449ee9a0063df407c930b7d00594ebd01c32ed349ebeb593b4","zp","a");
            var recipe=Map(0x060097d2,"0232b5bdb256d2366484995aa3803ceb4452f85a26c0813065a98b2e588d6164","cwp","a");
            var qualifies=Map(0x060097b2,"adf2f3916221af205848f1689d4a02dbcb468ecb8256c435c05ba16d3827e54a","cfe","a");
            var quality=T("fv").GetProperty("QualityLevel");
            var stacks=T("coh").GetProperty("Stacks");
            var actor=Activator.CreateInstance(T("efk"));
            var skills=T("efk").GetProperty("Skills").GetValue(actor,null);
            var mechanics=M(T("ech"),"a",typeof(string)).Invoke(skills,new object[]{"Mechanics"});
            M(mechanics.GetType(),"b",typeof(int)).Invoke(mechanics,new object[]{30});
            var rows=new List<object>();
            foreach(var spec in new[]{
                new {Name="Hawker",Recipe="ezh",Frame="PistolFrame1",Caliber="5",Scope=false},
                new {Name="Jaguar",Recipe="d81",Frame="SmgFrame1",Caliber="5",Scope=false},
                new {Name="Marauder",Recipe="dp",Frame="AssaultRifleFrame1",Caliber="762",Scope=false},
                new {Name="Reaper",Recipe="coo",Frame="SniperFrame3",Caliber="762",Scope=true}})
            foreach(int q in new[]{20,60})
            {
                var frame=load.Invoke(null,new object[]{"Weapons\\"+spec.Frame});
                var barrel=load.Invoke(null,new object[]{"Weapons\\Barrel"+spec.Caliber});
                quality.SetValue(frame,q,null);
                stacks.SetValue(frame,2,null);stacks.SetValue(barrel,2,null);
                var parts=(IDictionary)Activator.CreateInstance(typeof(Dictionary<,>).MakeGenericType(typeof(string),T("coh")));
                parts.Add("frame",frame);parts.Add("barrel",barrel);parts.Add("enhancement1",null);parts.Add("enhancement2",null);
                if(spec.Scope)parts.Add("scope",load.Invoke(null,new object[]{"Weapons\\Scope"}));
                var obj=Activator.CreateInstance(T(spec.Recipe));
                var samples=new List<object>();
                foreach(var who in new[]{null,actor,actor,null})
                {
                    var output=recipe.Invoke(obj,new[]{who,parts});
                    if(!(bool)T("cfe").GetField("d").GetValue(output))throw new InvalidOperationException("Recipe invalid: "+spec.Name);
                    var weapon=M(T("cfe"),"a").Invoke(output,null);
                    var def=T("coh").GetProperty("Definition").GetValue(weapon,null);
                    var damage=(IList)game.ResolveMethod(0x06008973).Invoke(def,null);
                    var required=(Dictionary<string,int>)T("cfe").GetField("b").GetValue(output);
                    var leftover=(IDictionary)T("cfe").GetField("c").GetValue(output);
                    if((int)stacks.GetValue(leftover["frame"],null)!=1 || (int)stacks.GetValue(leftover["barrel"],null)!=1 ||
                        (int)quality.GetValue(leftover["frame"],null)!=q || (int)quality.GetValue(frame,null)!=q ||
                        (int)stacks.GetValue(frame,null)!=2 || (int)stacks.GetValue(barrel,null)!=2)
                        throw new InvalidOperationException("Component input or remainder changed.");
                    samples.Add(new {damage=damage[0].ToString(),durability=T("coh").GetProperty("MaxDurability").GetValue(weapon,null),
                        requirements=required,eligible=who==null?(bool?)null:(bool)qualifies.Invoke(output,new[]{who})});
                }
                rows.Add(new {model=spec.Name,quality=q,samples=samples});
            }
            return Json(new {ok=true,suite="crafting",mechanics=M(mechanics.GetType(),"g").Invoke(mechanics,null),results=rows});
        }
        private static string Loot()
        {
            var create=Map(0x06008903,"2230a9bcf0a95e8c3a1240312e5e019e83a57463edc021f1adc7995493823f6b","ez2","a");
            var generate=Map(0x06002f52,"f93f8af6cf7702fa95f60bbfe9cda8dff73194c0559c448cf15dec8dd52a0592","c9y","c");
            var target=Map(0x06006da3,"72065723413cca6f81207f8f6c899eb3ca6bb674f258c1d01bbc54398b5eecd3","ery","mx");
            var patch=Harmony.GetPatchInfo(target);
            bool enabled=patch!=null && patch.Transpilers.Any(p=>p.PatchMethod.DeclaringType.FullName=="UnderrailBalance.Plugin.LootPlugin");
            MethodInfo wrapper=null;
            if(enabled)
            {
                var plugin=AppDomain.CurrentDomain.GetAssemblies().Select(a=>a.GetType("UnderrailBalance.Plugin.LootPlugin",false)).Single(t=>t!=null);
                wrapper=plugin.GetMethod("Generate",BindingFlags.Static|BindingFlags.NonPublic).MakeGenericMethod(generate.ReturnType);
            }
            var entity=Activator.CreateInstance(T("c5x"));
            var container=Activator.CreateInstance(T("c7j"),new[]{entity});
            var character=Activator.CreateInstance(T("amc"),new[]{entity});
            var stacks=T("coh").GetProperty("Stacks");
            var definition=T("coh").GetProperty("Definition");
            var lootable=T("coh").GetProperty("Lootable");
            var itemProperty=T("bmd").GetProperty("Item");
            var modeProperty=T("bmd").GetProperty("AutoEquipMode");
            var random=T("zp").GetFields(BindingFlags.Public|BindingFlags.Static|BindingFlags.DeclaredOnly).Single(f=>f.FieldType==typeof(Random));
            var previous=random.GetValue(null);
            var rows=new List<object>();
            try
            {
                foreach(var spec in new[]{
                    new {Name="charons",Path="Currency\\StygianCoin",Count=37,Lootable=true,Equip=false},
                    new {Name="credits",Path="Currency\\SGSCredits",Count=13,Lootable=true,Equip=false},
                    new {Name="standardAmmo",Path="Ammo\\Caliber_5_Std",Count=20,Lootable=true,Equip=false},
                    new {Name="specialAmmo",Path="Ammo\\Caliber_5_W2C",Count=20,Lootable=true,Equip=false},
                    new {Name="hypo",Path="Consumables\\Medicine\\HealthHypo",Count=5,Lootable=true,Equip=false},
                    new {Name="bandageCap",Path="Consumables\\Medicine\\Bandage",Count=800,Lootable=true,Equip=false},
                    new {Name="food",Path="Consumables\\Food\\CannedMeat",Count=3,Lootable=true,Equip=false},
                    new {Name="notLootable",Path="Currency\\StygianCoin",Count=37,Lootable=false,Equip=false},
                    new {Name="autoEquip",Path="Currency\\StygianCoin",Count=37,Lootable=true,Equip=true},
                    new {Name="plot",Path="Plot\\BalorsEye",Count=1,Lootable=true,Equip=false}})
                {
                    var value=create.Invoke(null,new object[]{spec.Path});
                    if(value==null)throw new InvalidOperationException("Missing loot asset: "+spec.Path);
                    stacks.SetValue(value,spec.Count,null);
                    var pool=Activator.CreateInstance(T("c9y"));
                    var opportunity=Activator.CreateInstance(T("xs"));
                    var replicator=Activator.CreateInstance(T("a64"),new[]{value,(object)false,(object)false});
                    T("xs").GetProperty("Generator").SetValue(opportunity,replicator,null);
                    T("xs").GetProperty("Lootable").SetValue(opportunity,spec.Lootable,null);
                    T("xs").GetProperty("AutoEquipMode").SetValue(opportunity,Enum.ToObject(modeProperty.PropertyType,spec.Equip?1:0),null);
                    ((IList)M(T("c9y"),"g").Invoke(pool,null)).Add(opportunity);
                    var counts=new List<int>();
                    foreach(var scope in new[]{"native","container","repeat","character","noContainer"})
                    {
                        random.SetValue(null,new Random(12345));
                        object result=scope=="native" || !enabled?generate.Invoke(pool,null):
                            wrapper.Invoke(null,new[]{pool,scope=="character"?character:null,scope=="noContainer"?null:container,null});
                        var entries=(IList)result;
                        if(entries.Count!=1)throw new InvalidOperationException("Unexpected generation count: "+spec.Name);
                        var item=itemProperty.GetValue(entries[0],null);
                        int n=(int)stacks.GetValue(item,null);
                        if((bool)lootable.GetValue(item,null)!=spec.Lootable || Convert.ToInt32(modeProperty.GetValue(entries[0],null))!=(spec.Equip?1:0))
                            throw new InvalidOperationException("Generation flags changed: "+spec.Name);
                        counts.Add(n);
                        // Native insertion (same inventory type used by a generated container).
                        var bag=Activator.CreateInstance(T("dcw"));
                        M(T("dcw"),"z3",T("coh"),typeof(bool)).Invoke(bag,new[]{item,(object)true});
                        var inserted=((IEnumerable)M(T("dcw"),"z2").Invoke(bag,null)).Cast<object>().Sum(x=>(int)stacks.GetValue(x,null));
                        if(inserted!=n)throw new InvalidOperationException("Native insertion mismatch: "+spec.Name);
                    }
                    if((int)stacks.GetValue(value,null)!=spec.Count)throw new InvalidOperationException("Template modified: "+spec.Name);
                    rows.Add(new {name=spec.Name,original=spec.Count,native=counts[0],container=counts[1],repeat=counts[2],character=counts[3],noContainer=counts[4]});
                }
            }
            finally {random.SetValue(null,previous);}
            return Json(new {ok=true,suite="loot",patchEnabled=enabled,results=rows});
        }
        private static string Stock(string merchantId="test-detached")
        {
            var entity=Activator.CreateInstance(T("c5x"));
            var merchant=Activator.CreateInstance(T("dvp"),new[]{entity});
            var store=Activator.CreateInstance(T("p9"));
            M(T("dvp"),"b",typeof(string)).Invoke(merchant,new object[]{merchantId});
            T("dvp").GetFields(BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.DeclaredOnly).Single(f=>f.FieldType==T("p9")).SetValue(merchant,store);
            var create=Map(0x06008903,"2230a9bcf0a95e8c3a1240312e5e019e83a57463edc021f1adc7995493823f6b","ez2","a");
            var coin=create.Invoke(null,new object[]{"Currency\\StygianCoin"});
            var credits=create.Invoke(null,new object[]{"Currency\\SGSCredits"});
            var weapon=MakeWeapon("ezh","PistolFrame1","5",false,40);
            var stacks=T("coh").GetProperty("Stacks");
            var definition=T("coh").GetProperty("Definition");
            Func<object,string> id=item=>(string)M(T("bk3"),"a5").Invoke(definition.GetValue(item,null),null);
            stacks.SetValue(coin,37,null); stacks.SetValue(credits,13,null);
            ((IList)M(T("p9"),"e").Invoke(store,null)).Add(id(coin));
            var template=Activator.CreateInstance(T("dcw"));
            var insert=M(T("dcw"),"z3",T("coh"),typeof(bool));
            foreach(var item in new[]{coin,credits,weapon})insert.Invoke(template,new[]{item,(object)false});
            var shipment=Activator.CreateInstance(T("d6w"));
            M(T("d6w"),"a",typeof(string)).Invoke(shipment,new object[]{"test-shipment"});
            M(T("d6w"),"a",T("dcw")).Invoke(shipment,new[]{template});
            ((IList)M(T("p9"),"b").Invoke(store,null)).Add(shipment);
            var generate=Map(0x060029da,"db8aaa0ef366460223a9bb54c9917601f27bdccce90765d26a70f17e177d8e25","p9","a");
            var runs=new List<object>();
            for(int i=0;i<2;i++)
            {
                var result=generate.Invoke(store,new[]{merchant});
                var list=(IList)T("iv").GetField("c").GetValue(result);
                if(list.Count!=3)throw new InvalidOperationException("Unexpected shipment count.");
                var count=new Dictionary<string,int>();
                foreach(var item in list) count.Add(ReferenceEquals(item,weapon)?"weapon":id(item),(int)stacks.GetValue(item,null));
                runs.Add(count);
                if((int)stacks.GetValue(coin,null)!=37 || (int)stacks.GetValue(credits,null)!=13)
                    throw new InvalidOperationException("Shipment templates changed.");
            }
            var demandList=(IList)M(T("p9"),"h").Invoke(store,null);
            var categories=Enum.GetValues(T("a0")).Cast<object>().Distinct().Take(4).ToArray();
            for(int i=0;i<4;i++)
            {
                var entry=Activator.CreateInstance(T("d9n"));
                T("d9n").GetProperty("Category").SetValue(entry,categories[i],null);
                T("d9n").GetProperty("AlwaysInclude").SetValue(entry,i!=3,null);
                T("d9n").GetProperty("UnlimitedDemand").SetValue(entry,i==1,null);
                T("d9n").GetProperty("MinDemand").SetValue(entry,i==2?0:4,null);
                T("d9n").GetProperty("MaxDemand").SetValue(entry,i==2?0:4,null);
                demandList.Add(entry);
            }
            M(T("p9"),"a",typeof(int)).Invoke(store,new object[]{1});
            var rebuild=Map(0x06006d57,"b3f6634771aea998e2ebde6cd89049dd80d7eaab884b15865116d27ce4052ac3","dvp","b");
            var demandGetter=Map(0x06006d4e,"0618e57bdfa756e0a7d69bbea6051f328e9fe17039c862cdd692785ef4cf082d","dvp","aqb");
            rebuild.Invoke(merchant,new[]{store});
            var table=(IDictionary)demandGetter.Invoke(merchant,null);
            var first=categories.Select(c=>(int)table[c]).ToArray();
            table[categories[0]]=1;
            var remaining=(int)((IDictionary)demandGetter.Invoke(merchant,null))[categories[0]];
            rebuild.Invoke(merchant,new[]{store});
            var second=categories.Select(c=>(int)table[c]).ToArray();
            return Json(new {ok=true,suite="stock",acceptedId=id(coin),unacceptedId=id(credits),shipments=runs,
                storedAccepted=stacks.GetValue(coin,null),storedUnaccepted=stacks.GetValue(credits,null),
                demand=first,remaining=remaining,rebuild=second});
        }

        private static string Restock()
        {
            var getter=Map(0x060029ca,"64401ea56b49b4e354c5d758c19bf39115d0049ac2e8de86442f67539b621c55","p9","c");
            var field=T("p9").GetFields(BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.DeclaredOnly).Single(f=>f.FieldType==typeof(int?));
            var results=new List<object>();
            foreach(int? interval in new int?[]{null,0,1,90,91,180})
            {
                var store=Activator.CreateInstance(T("p9"));
                M(T("p9"),"a",typeof(int?)).Invoke(store,new object[]{interval});
                var effective=getter.Invoke(store,null);
                var raw=field.GetValue(store);
                if(!Equals(raw,interval))throw new InvalidOperationException("Stored restock interval changed.");
                results.Add(new {stored=raw,effective=effective});
            }
            var stores=new List<object>();
            var load=Map(0x060029dc,"8ae6cee5278f8b43fa731f3d4fba9c913781cce02249b1a8061f71805b6b0b28","c8j","a");
            foreach(var name in new[]{"bigbret","blaine","cc_derica"})
            {
                var store=load.Invoke(null,new object[]{name});
                if(store==null)throw new InvalidOperationException("Missing store "+name);
                stores.Add(new {name=name,stored=field.GetValue(store),effective=getter.Invoke(store,null)});
            }
            return Json(new {ok=true,suite="restock",results=results,stores=stores});
        }

        private static string Economy(string merchantId="test-detached")
        {
            var entity=Activator.CreateInstance(T("c5x"));
            var merchant=Activator.CreateInstance(T("dvp"),new[]{entity});
            var store=Activator.CreateInstance(T("p9"));
            M(T("dvp"),"b",typeof(string)).Invoke(merchant,new object[]{merchantId});
            T("dvp").GetFields(BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.DeclaredOnly).Single(field=>field.FieldType==T("p9")).SetValue(merchant,store);
            var actor=Activator.CreateInstance(T("efk"));
            var buy=Map(0x06006d52,"71e13c36c1d22b521410df1cd63c7ec57013c48f7527e45d117db08574edbbc9","dvp","aqd");
            var sell=Map(0x0600244c,"8b39774270577daac157957bae4080f0aed788dd3108926e5c0860df1f91dc91","b6o","d");
            // This exact method has no instance field reads; avoid constructing a trade window.
            var window=System.Runtime.Serialization.FormatterServices.GetUninitializedObject(T("b6o"));
            T("b6o").GetFields(BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.DeclaredOnly).Single(f=>f.FieldType==T("eg")).SetValue(window,merchant);
            float buyFactor=(float)buy.Invoke(merchant,new[]{actor});
            float sellFactor=(float)sell.Invoke(window,null);
            var skills=T("efk").GetProperty("Skills").GetValue(actor,null);
            var skill=M(T("ech"),"b",typeof(Type)).Invoke(skills,new object[]{T("e70")});
            if(skill==null) throw new InvalidOperationException("Detached Mercantile skill missing.");
            M(T("e70"),"b",typeof(int)).Invoke(skill,new object[]{50});
            int effectiveSkill=(int)M(T("e70"),"g").Invoke(skill,null);
            float skilledBuyFactor=(float)buy.Invoke(merchant,new[]{actor});
            var weapon=MakeWeapon("ezh","PistolFrame1","5",false,40);
            var load=Map(0x06002f06,"f52076103604d3449ee9a0063df407c930b7d00594ebd01c32ed349ebeb593b4","zp","a");
            var currency=Map(0x06008903,"2230a9bcf0a95e8c3a1240312e5e019e83a57463edc021f1adc7995493823f6b","ez2","a").Invoke(null,new object[]{"Currency\\StygianCoin"});
            if(currency==null) throw new InvalidOperationException("Currency asset missing.");
            T("coh").GetProperty("Stacks").SetValue(currency,37,null);
            var def=T("coh").GetProperty("Definition").GetValue(currency,null);
            string currencyId=(string)M(T("bk3"),"a5").Invoke(def,null);
            if(string.IsNullOrEmpty(currencyId)) throw new InvalidOperationException("Missing currency ID.");
            var ids=new HashSet<string>{currencyId};
            var basket=Map(0x06008890,"1bafd1b1ee20eb0558821346fc6a22c1bd0c00fed9019e77eb5a719bea148d57","e7a","a");
            var price=T("coh").GetProperty("ItemValue");
            int rawWeapon=(int)price.GetValue(weapon,null),rawCurrency=(int)price.GetValue(currency,null);
            var results=new List<object>();
            foreach(var side in new[]{new {name="buy",factor=buyFactor},new {name="sell",factor=sellFactor}})
            {
                var prices=new List<int>();
                foreach(var items in new[]{new[]{weapon},new[]{currency},new[]{weapon,currency}})
                {
                    var typed=Array.CreateInstance(T("coh"),items.Length);
                    for(int i=0;i<items.Length;i++)typed.SetValue(items[i],i);
                    prices.Add((int)basket.Invoke(null,new object[]{typed,ids,side.factor}));
                }
                results.Add(new {side=side.name,factor=side.factor,weapon=prices[0],currency=prices[1],mixed=prices[2]});
            }
            if((int)price.GetValue(weapon,null)!=rawWeapon || (int)price.GetValue(currency,null)!=rawCurrency)
                throw new InvalidOperationException("Raw item values changed.");
            return Json(new {ok=true,suite="economy",rawWeapon=rawWeapon,rawCurrency=rawCurrency,currencyId=currencyId,mercantile=effectiveSkill,skilledBuyFactor=skilledBuyFactor,results=results});
        }

        private static object ActionStats(object weapon, string model)
        {
            var def=T("coh").GetProperty("Definition").GetValue(weapon,null);
            var entity=Activator.CreateInstance(T("c5x"));
            var aspect=Activator.CreateInstance(T("amc"),new[]{entity});
            var accessor=T("c5x").GetField("h",BindingFlags.Public|BindingFlags.Instance|BindingFlags.DeclaredOnly).GetValue(entity);
            accessor.GetType().GetField("b").SetValue(accessor,aspect);
            var actor=M(T("amc"),"aa").Invoke(aspect,null);
            var offense=T("efk").GetProperty("Offense").GetValue(actor,null);
            var defaults=(IDictionary)T("efk").GetProperty("DefaultWeapons").GetValue(actor,null);
            foreach(var key in Enum.GetValues(defaults.GetType().GetGenericArguments()[0])) defaults[key]=weapon;
            M(T("dcu"),"o").Invoke(offense,null);
            M(T("dcu"),"i",typeof(double)).Invoke(offense,new object[]{1.0});
            var ctx=Activator.CreateInstance(T("eoj"),new object[]{actor,weapon,weapon});
            var explicitReload=Activator.CreateInstance(T("a4o"));
            var reloadAp=M(T("c3n"),"afh",T("cnm"));
            var rawPrecision=(double)game.ResolveMethod(0x06008995).Invoke(def,null);
            var rawRounds=(int)game.ResolveMethod(0x06008997).Invoke(def,null);
            var rawReload=(double)game.ResolveMethod(0x06008991).Invoke(def,null);
            var reload=reloadAp.Invoke(explicitReload,new[]{ctx});
            var current=Activator.CreateInstance(T("dg4"));
            var currentCtx=Activator.CreateInstance(T("eoj"),new object[]{actor,weapon,entity});
            var currentReload=reloadAp.Invoke(current,new[]{currentCtx});
            object burst=null;
            if(model!="Reaper")
            {
                bool pistol=model=="Hawker";
                var penalty=Map(pistol?0x060083f0:0x0600b200,"0d8a88bcae5b775cf0df45222666b04135f684915e4676c7582d8b20d9df57af",pistol?"d54":"c91","a");
                var count=pistol?Map(0x060083f2,"65bd16017bd38e74a14d6f217ad3376d025faedb25643dfc94335c8a76e8ca85","d54","a"):Map(0x0600b201,"18f66ea076cd21bc1902fdd24f96830028df100d2a8f428d463c58b158cb2203","c91","c");
                var action=Activator.CreateInstance(T(pistol?"d54":"c91"));
                var distance=(double)(float)game.ResolveMethod(0x06008978).Invoke(def,null)/2;
                burst=new { rounds=count.Invoke(null,new[]{ctx}), penalty=penalty.Invoke(null,new[]{(object)distance,def}), distance=distance, ap=reloadAp.Invoke(action,new[]{ctx}), scaledActionCost=M(T("ehl"),"s",T("cnm")).Invoke(action,new[]{ctx}) };
            }
            if((double)game.ResolveMethod(0x06008995).Invoke(def,null)!=rawPrecision ||
                (int)game.ResolveMethod(0x06008997).Invoke(def,null)!=rawRounds ||
                (double)game.ResolveMethod(0x06008991).Invoke(def,null)!=rawReload)
                throw new InvalidOperationException("Stored action definition changed.");
            return new {rawPrecision=rawPrecision,rawRounds=rawRounds,rawReload=rawReload,reloadAp=reload,currentReloadAp=currentReload,burst=burst};
        }

        private static object RangeStats(object weapon,string caliber)
        {
            var def=T("coh").GetProperty("Definition").GetValue(weapon,null);
            var raw=(float)game.ResolveMethod(0x0600897a).Invoke(def,null);
            var max=(float)game.ResolveMethod(0x06008978).Invoke(def,null);
            var actor=Activator.CreateInstance(T("efk"));
            var target=Activator.CreateInstance(T("efk"));
            var ammo=Enum.Parse(T("TimelapseVertigo.Rules.Items.AmmoType"),"Caliber_"+caliber+"_Std");
            var acc=Map(0x06009d28,"5d717be9650693a53cb13181a9dd04fe34e09b24963cd974eefe9d9a3dc812b8","euf","a");
            var flags=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance;
            var samples=new List<object>();
            foreach(double distance in new[]{3.0, (double)raw, (double)max})
            {
                var value=acc.Invoke(null,new object[]{actor,target,distance,1.0,false,ammo,false,1.0,Activator.CreateInstance(T("cmn")),weapon,50});
                samples.Add(new {distance=distance,rangeFactor=value.GetType().GetField("f",flags).GetValue(value),
                    hitChance=value.GetType().GetField("a",flags).GetValue(value)});
            }
            if((float)game.ResolveMethod(0x0600897a).Invoke(def,null)!=raw || (float)game.ResolveMethod(0x06008978).Invoke(def,null)!=max)
                throw new InvalidOperationException("Stored range changed.");
            return new {rawOptimal=raw,rawMaximum=max,samples=samples};
        }
        private static object Stats(object weapon,string caliber)
        {
            var def=T("coh").GetProperty("Definition").GetValue(weapon,null);
            double chance=(double)game.ResolveMethod(0x06008980).Invoke(def,null);
            double bonus=(double)game.ResolveMethod(0x06008982).Invoke(def,null);
            double precision=(double)game.ResolveMethod(0x06008993).Invoke(def,null);
            var actor=Activator.CreateInstance(T("efk"));
            var target=Activator.CreateInstance(T("efk"));
            var ammo=Enum.Parse(T("TimelapseVertigo.Rules.Items.AmmoType"),"Caliber_"+caliber+"_Std");
            var acc=Map(0x06009d28,"5d717be9650693a53cb13181a9dd04fe34e09b24963cd974eefe9d9a3dc812b8","euf","a");
            var value=acc.Invoke(null,new object[]{actor,target,3.0,1.0,false,ammo,false,1.0,Activator.CreateInstance(T("cmn")),weapon,50});
            var flags=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance;
            var field=value.GetType().GetField("j",flags);
            return new {rawChance=chance,rawBonus=bonus,rawPrecision=precision,
                enginePrecision=field.GetValue(value), hitChance=value.GetType().GetField("a",flags).GetValue(value), movementPenalty=value.GetType().GetField("c",flags).GetValue(value), skillPenalty=value.GetType().GetField("d",flags).GetValue(value), closePenalty=value.GetType().GetField("b",flags).GetValue(value), direct=Combat(weapon,caliber,0.5,10,false,true),
                cached=Combat(weapon,caliber,0.5,10,true,true),
                naturalDirect=Combat(weapon,caliber,0.5,0,false,null),
                naturalCached=Combat(weapon,caliber,0.5,0,true,null)};
        }
        private static object Combat(object weapon, string caliber, double roll = 0.5, double critOffset = -10.0, bool cached = false, bool? expectedCritical = false)
        {
            // Detached actors only; never use or mutate the loaded player or world.
            var actor = Activator.CreateInstance(T("efk"));
            var target = Activator.CreateInstance(T("efk"));
            var offense = T("efk").GetProperty("Offense").GetValue(actor, null);
            var defaults = (IDictionary)T("efk").GetProperty("DefaultWeapons").GetValue(actor, null);
            var keyType = defaults.GetType().GetGenericArguments()[0];
            foreach (var key in Enum.GetValues(keyType)) defaults[key] = weapon;
            M(T("dcu"), "o").Invoke(offense, null);
            var ap = Map(0x06009cb1, "eba0a4450e4fc07dd013c97560170509b89da1bde7ff52674f3045577686149d", "dcu", "av").Invoke(offense, null);
            var ammo = Enum.Parse(T("TimelapseVertigo.Rules.Items.AmmoType"), "Caliber_" + caliber + "_Std");
            var modifiers = Activator.CreateInstance(T("cmn"));
            var def = T("coh").GetProperty("Definition").GetValue(weapon, null);
            double rawChance = (double)game.ResolveMethod(0x06008980).Invoke(def,null);
            double rawBonus = (double)game.ResolveMethod(0x06008982).Invoke(def,null);
            M(T("dcu"),"c",typeof(double)).Invoke(offense,new object[]{rawChance});
            M(T("dcu"),"g",typeof(double)).Invoke(offense,new object[]{rawBonus});
            var calculate = Map(0x06009d2b, "443c6e14d06abc683f8ea39fd508fc34133acb8704963688d482685c5f834029", "euf", "a");
            var result = calculate.Invoke(null, new object[] { actor, target, 3.0, modifiers, critOffset, 1.0, false,
                ammo, false, 1.0, true, weapon, null, cached, roll });
            var fields = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
            var damage = (IEnumerable)T("cwt").GetField("f", fields).GetValue(result);
            var amounts = new List<object>();
            foreach (var entry in damage)
                amounts.Add(new { type = entry.GetType().GetProperty("DamageType").GetValue(entry, null).ToString(),
                    amount = entry.GetType().GetProperty("Amount").GetValue(entry, null) });
            if ((double)game.ResolveMethod(0x06008980).Invoke(def,null)!=rawChance || (double)game.ResolveMethod(0x06008982).Invoke(def,null)!=rawBonus ||
                (double)M(T("dcu"),"a0").Invoke(offense,null)!=rawChance || (double)M(T("dcu"),"am").Invoke(offense,null)!=rawBonus) throw new InvalidOperationException("Critical backing values changed.");
            if (!(bool)T("cwt").GetField("b", fields).GetValue(result) ||
                (expectedCritical.HasValue && (bool)T("cwt").GetField("e", fields).GetValue(result) != expectedCritical.Value) || amounts.Count == 0)
                throw new InvalidOperationException("Expected forced non-critical hit with damage.");
            return new { calculatedAp = ap, fixedRoll = roll, damage = amounts, critical = (bool)T("cwt").GetField("e",fields).GetValue(result), cachedChance = M(T("dcu"),"a0").Invoke(offense,null), cachedBonus = M(T("dcu"),"am").Invoke(offense,null) };
        }
    }
}
