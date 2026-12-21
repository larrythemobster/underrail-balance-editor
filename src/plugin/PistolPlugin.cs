using System;
using System.IO;
using System.Collections.Generic;
using System.Collections;
using System.Reflection;
using BepInEx;
using BepInEx.NET.Common;
using HarmonyLib;

namespace UnderrailBalance.Plugin
{
    [BepInPlugin("underrailbalance.pistol", "Underrail Balance: Weapon Read Rules", "0.12.0")]
    public sealed class PistolPlugin : BasePlugin
    {
        public override void Load()
        {
            try
            {
                var config = Path.Combine(Paths.ConfigPath, "underrailbalance.pistol.cfg");
                var firearmConfig = Path.Combine(Paths.ConfigPath, "underrailbalance.firearms.cfg");
                bool modern = File.Exists(firearmConfig);
                var meleeConfig = Path.Combine(Paths.ConfigPath, "underrailbalance.melee.cfg");
                bool melee = File.Exists(meleeConfig);
                if (!modern && !File.Exists(config) && !melee) return;
                FirearmRules profile = null;
                PistolSettings settings = null;
                if (modern)
                {
                    using (var input = File.OpenRead(firearmConfig)) profile = FirearmRules.Read(input);
                    if (File.Exists(config)) Log.LogWarning("Firearm profile supersedes legacy pistol profile; rules are not stacked.");
                }
                else if (File.Exists(config))
                {
                    using (var input = File.OpenRead(config)) settings = PistolSettings.Read(input);
                    if (!settings.Any) settings = null;
                }
                var build = SteamBuild.Resolve(Paths.ExecutablePath);
                var module = build.GetDamage.Module;
                var subtype = Map(module, 0x06008963, "b74d0ff6fd0b7a82ec82ad395481450d49462d6f94205bd7a7efb7fc1218729c", "bke", "ae");
                var min = Map(module, 0x06009d95, "50b4bc3fcf9adfb83e035436a7fd94d71179645d14cf54dbc0adc57eed8e08fe", "a1q", "a");
                var max = Map(module, 0x06009d97, "4db8f7e463d4808d3a02ef16fbea069ed9ea15746bae20b3ac47bdb6a47a3aa4", "a1q", "b");
                var enumType = Nullable.GetUnderlyingType(subtype.ReturnType);
                if (enumType == null || enumType.FullName != "TimelapseVertigo.Rules.Combat.WeaponSubtype")
                    throw new InvalidDataException("Unexpected weapon subtype.");
                var rules = modern ? profile.Bind(enumType) :
                    new Dictionary<object, PistolSettings>();
                if (!modern && settings != null) rules.Add(Enum.Parse(enumType, "Pistol_5"), settings);
                MeleeRules meleeProfile=null;
                if (melee)
                {
                    using (var input = File.OpenRead(meleeConfig)) meleeProfile=MeleeRules.Read(input);
                    foreach(var pair in meleeProfile.Bind(enumType))rules.Add(pair.Key,pair.Value);
                }
                var catalogPath=Path.Combine(Paths.ConfigPath,"underrailbalance.weapon-catalog.json");
                int rapidRate=20,bipodRate=100;
                var gameplayPath=Path.Combine(Paths.ConfigPath,FishingSettings.FileName);
                if(File.Exists(gameplayPath))
                {
                    try{using(var input=File.OpenRead(gameplayPath)){var gameplay=FishingSettings.ReadFor(input,"attachment");if(gameplay.TryGetValue("attachmentRapidApPercent",out int value))rapidRate=value;if(gameplay.TryGetValue("attachmentBipodApPercent",out int bipod))bipodRate=bipod;}}
                    catch(Exception e){Log.LogWarning("Unable to read rapid reloader setting; using native attachment rates: "+e.Message);}
                }
                if(profile!=null)profile.BindDamageReferences(catalogPath,message=>Log.LogWarning(message),rapidRate,bipodRate);
                if(meleeProfile!=null)meleeProfile.BindDamageReferences(catalogPath);
                Func<object, object, PistolSettings, PistolSettings> modelResolver = null;
                if ((modern && (profile.HasModels||profile.HasCraftedStats)) || (meleeProfile!=null && meleeProfile.HasNamed))
                {
                    var visual = Map(module, 0x060089de, "f2c628b39c5cbf77aac3565ff7a6980da3f8bf421b1b1fbb49bcd7c91ecee85f", "bk3", "a3");
                    var technical = Map(module, 0x060089e2, "fd07f583ce562732939acc7ca4bf71fde94f54d60d69ef0d5fa732243df7c8be", "bk3", "a5");
                    var properties=technical.DeclaringType.GetMethod("a7",Type.EmptyTypes);
                    var metadata=properties?.ReturnType.GetProperty("Item");
                    if(properties==null||metadata==null)throw new InvalidDataException("Unexpected weapon metadata mapping.");
                    var effects=module.Assembly.GetType("bke",true).GetMethod("aa",Type.EmptyTypes);
                    var effectKey=module.Assembly.GetType("edm",true).GetField("b",BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic);
                    if(effects==null||!typeof(IList).IsAssignableFrom(effects.ReturnType)||effectKey?.FieldType!=typeof(string))throw new InvalidDataException("Unexpected attack effect mapping.");
                    modelResolver = (definition,key,fallback)=> {
                        string v=(string)visual.Invoke(definition,null), id=(string)technical.Invoke(definition,null);
                        bool rapid=false;
                        string subtypeName=key.ToString();
                        if(string.IsNullOrEmpty(id)&&(subtypeName=="Crossbow"||Array.IndexOf(FirearmRules.Families["energy"],subtypeName)>=0||Array.IndexOf(FirearmRules.Families["shotgun"],subtypeName)>=0))
                        {
                            var list=(IList)effects.Invoke(definition,null);
                            if(list!=null)foreach(var effect in list)if(Equals(effectKey.GetValue(effect),"rapidReload")){rapid=true;break;}
                        }
                        string[] retrofitParts=null;
                        if(profile!=null&&!string.IsNullOrEmpty(id))
                        {
                            var collection=properties.Invoke(definition,null);
                            var saved=collection==null?null:metadata.GetValue(collection,new object[]{"ube.retrofit.parts"}) as string;
                            if(!string.IsNullOrEmpty(saved))retrofitParts=saved.Split(new[]{','},StringSplitOptions.RemoveEmptyEntries);
                        }
                        var result=profile==null?fallback:profile.ResolveModel(key,v,id,fallback,rapid,retrofitParts);
                        return meleeProfile==null?result:meleeProfile.ResolveNamed(key,id,v,result);
                    };
                }
                if (rules.Count == 0 && modelResolver == null) return;
                var tooltip = Map(module, 0x0600bef2, "be029b6012a5dd66323e7d15c8a04001554976be4cbf4089e09c6890138abc01", "cq4", "g");
                var damage1 = Map(module, 0x06009d27, "512e991ba69c5480b4db40da4df4c250de58abb740730e9bea782c271fd19f68", "euf", "a");
                var damage2 = Map(module, 0x06009d2b, "443c6e14d06abc683f8ea39fd508fc34133acb8704963688d482685c5f834029", "euf", "a");
                var ap = Map(module, 0x06009cb1, "eba0a4450e4fc07dd013c97560170509b89da1bde7ff52674f3045577686149d", "dcu", "av");
                var combatStats = Map(module, 0x060026bb, "ce4a9245e138eb4efd4d5d3738790a1184c05d3c1c622adf376cf5de8ebaf6f1", "dm1", "f");
                PistolReadPatch.Install(HarmonyInstance, build.GetDamage, build.GetAttackAp, subtype,
                    build.GetDamageType, min, max, build.RangeConstructor, build.Mechanical, rules, modelResolver,
                    new PistolReadPatch.Site(tooltip, 5, 1), new PistolReadPatch.Site(damage1, 1, 0),
                    new PistolReadPatch.Site(damage2, 1, 0), new PistolReadPatch.Site(ap, 0, 1),
                    new PistolReadPatch.Site(combatStats, 5, 0));
                if (modern && profile.HasExtra)
                    FirearmExtraPatch.Install(HarmonyInstance, new[] {
                        Map(module,0x06008980,"0c72e7bc93e426cf463928eb59941b814c3d10152f5994523903be26c03165d7","bke","ai"),
                        Map(module,0x06008982,"d8f1661beea309a50c13eff92a8d80ce1e5e7f9dbc3087a8252a37f85608199a","bke","y"),
                        Map(module,0x06008993,"55dc91ada69a64a2a4c0433ac1b6d98659266359fb324095cd0cef4a9e96b0ef","bke","ab"),
                        Map(module,0x06009c95,"6bf0e14a06f36af8ecfc7c5084a1d30e36701343296c565d1ce89fb0a8d8552f","dcu","a0"),
                        Map(module,0x06009c9b,"0fc218f57e1608c8bbfb3b6b09ca34c9906bf14c078dc0a1b80eb222b797a92e","dcu","am"),
                        Map(module,0x0600897a,"cdb69acb959807b7045aafb79df6fb42b66e651092abe97a0fbda9e756033a63","bke","h"),
                        Map(module,0x06008995,"333374901fd205444081b688db526515b8225e301411dbcc5acc2042b4bad6ad","bke","s"),
                        Map(module,0x06008997,"c1a8409ce441b46e0fdb34a7890e3609fa25629994064beaa70450229b881b48","bke","d"),
                        Map(module,0x06008991,"5d772eafb0bf4263fe8868145f2be9b564a56c90bdac92ac41ffaa47119a7022","bke","r")
                    }, module.Assembly.GetType("dcu").GetMethod("u",Type.EmptyTypes),
                    module.Assembly.GetType("cd1").GetProperty("TypedDefinition").GetGetMethod(),
                    Map(module,0x06008978,"45dc86d6c744a2c4b038eaa0d08a6832a61afbe7542314079c867846f74970f5","bke","ad"),
                    tooltip,damage1,damage2,Map(module,0x06009d28,"5d717be9650693a53cb13181a9dd04fe34e09b24963cd974eefe9d9a3dc812b8","euf","a"),
                    Map(module,0x0600b200,"0d8a88bcae5b775cf0df45222666b04135f684915e4676c7582d8b20d9df57af","c91","a"),
                    Map(module,0x060083f0,"0d8a88bcae5b775cf0df45222666b04135f684915e4676c7582d8b20d9df57af","d54","a"),
                    Map(module,0x0600b201,"18f66ea076cd21bc1902fdd24f96830028df100d2a8f428d463c58b158cb2203","c91","c"),
                    Map(module,0x060083f2,"65bd16017bd38e74a14d6f217ad3376d025faedb25643dfc94335c8a76e8ca85","d54","a"),
                    Map(module,0x0600bcac,"b9ad7600b2d3ca39129d1e539fd62eb38cf026d5e86b3354b65af7c891f15713","a6u","cl"),
                    combatStats,profile.HasMaximumRange);
                if (modern && profile.HasBattery)
                    HarmonyInstance.Patch(EnergyWeaponPower.Bind(module), postfix: new HarmonyMethod(typeof(PistolPlugin).GetMethod(nameof(WeaponCapacity), BindingFlags.NonPublic | BindingFlags.Static)));
                Log.LogInfo("Weapon read patch installed. Configured subtypes: " + rules.Count + "; model rules: " + (modelResolver != null));
            }
            catch (Exception error) { PistolReadPatch.Uninstall(HarmonyInstance); Log.LogError("Pistol read patch not enabled: " + error); }
        }

        // Read-time maximum energy; the stored charge and definition stay native.
        private static void WeaponCapacity(object __instance, ref int __result)
        {
            if (__result <= 0) return;
            var weapon = EnergyWeaponPower.EnergyDefinition(__instance);
            var percent = weapon == null ? null : PistolReadPatch.RuleFor(weapon)?.BatteryCapacityPercent;
            if (percent.HasValue) __result = PistolReadPatch.Scale(__result, percent.Value);
        }

        private static MethodInfo Map(Module module, int token, string hash, string type, string name)
        {
            var method = SteamBuild.Verify(module, token, hash) as MethodInfo;
            if (method == null || method.DeclaringType.FullName != type || method.Name != name)
                throw new InvalidDataException("Unexpected pistol mapping: " + token.ToString("x8"));
            return method;
        }
    }
}
