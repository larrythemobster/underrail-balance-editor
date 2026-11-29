using System;
using System.IO;
using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using BepInEx.NET.Common;

namespace UnderrailBalance.Plugin
{
    [BepInPlugin("underrailbalance.pistol", "Underrail Balance: Firearm Rules", "0.3.0")]
    public sealed class PistolPlugin : BasePlugin
    {
        public override void Load()
        {
            try
            {
                var config = Path.Combine(Paths.ConfigPath, "underrailbalance.pistol.cfg");
                var firearmConfig = Path.Combine(Paths.ConfigPath, "underrailbalance.firearms.cfg");
                bool modern = File.Exists(firearmConfig);
                if (!modern && !File.Exists(config)) return;
                FirearmRules profile = null;
                PistolSettings settings = null;
                if (modern)
                {
                    using (var input = File.OpenRead(firearmConfig)) profile = FirearmRules.Read(input);
                    if (File.Exists(config)) Log.LogWarning("Firearm profile supersedes legacy pistol profile; rules are not stacked.");
                }
                else
                {
                    using (var input = File.OpenRead(config)) settings = PistolSettings.Read(input);
                    if (!settings.DamagePercent.HasValue && !settings.BaseAttackAp.HasValue) return;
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
                    new Dictionary<object, PistolSettings> { { Enum.Parse(enumType, "Pistol_5"), settings } };
                Func<object, object, PistolSettings, PistolSettings> modelResolver = null;
                if (modern && profile.HasModels)
                {
                    var visual = Map(module, 0x060089de, "f2c628b39c5cbf77aac3565ff7a6980da3f8bf421b1b1fbb49bcd7c91ecee85f", "bk3", "a3");
                    var technical = Map(module, 0x060089e2, "fd07f583ce562732939acc7ca4bf71fde94f54d60d69ef0d5fa732243df7c8be", "bk3", "a5");
                    modelResolver = (definition, key, fallback) => profile.ResolveModel(key,
                        (string)visual.Invoke(definition, null), (string)technical.Invoke(definition, null), fallback);
                }
                if (rules.Count == 0 && modelResolver == null) return;
                var tooltip = Map(module, 0x0600bef2, "be029b6012a5dd66323e7d15c8a04001554976be4cbf4089e09c6890138abc01", "cq4", "g");
                var damage1 = Map(module, 0x06009d27, "512e991ba69c5480b4db40da4df4c250de58abb740730e9bea782c271fd19f68", "euf", "a");
                var damage2 = Map(module, 0x06009d2b, "443c6e14d06abc683f8ea39fd508fc34133acb8704963688d482685c5f834029", "euf", "a");
                var ap = Map(module, 0x06009cb1, "eba0a4450e4fc07dd013c97560170509b89da1bde7ff52674f3045577686149d", "dcu", "av");
                PistolReadPatch.Install(HarmonyInstance, build.GetDamage, build.GetAttackAp, subtype,
                    build.GetDamageType, min, max, build.RangeConstructor, build.Mechanical, rules, modelResolver,
                    new PistolReadPatch.Site(tooltip, 5, 1), new PistolReadPatch.Site(damage1, 1, 0),
                    new PistolReadPatch.Site(damage2, 1, 0), new PistolReadPatch.Site(ap, 0, 1));
                Log.LogInfo("Firearm read patch installed. Configured subtypes: " + rules.Count + "; model rules: " + (modelResolver != null));
            }
            catch (Exception error) { Log.LogError("Pistol read patch not enabled: " + error); }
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
