using System;
using System.IO;
using BepInEx;
using BepInEx.NET.Common;

namespace UnderrailBalance.Plugin
{
    [BepInPlugin("underrailbalance.weapon", "Underrail Balance: Weapons", "0.2.0")]
    public sealed class WeaponPlugin : BasePlugin
    {
        public override void Load()
        {
            try
            {
                var game = SteamBuild.Resolve(Paths.ExecutablePath);
                var configPath = Path.Combine(Paths.ConfigPath, "underrailbalance.weapon.cfg");
                if (File.Exists(Path.Combine(Paths.ConfigPath, "underrailbalance.melee.cfg")))
                {
                    Log.LogWarning("Melee profile supersedes legacy two-knife profile; absolute legacy rules are disabled.");
                    return;
                }
                WeaponRule[] rules;
                try
                {
                    using (var input = File.OpenRead(configPath))
                        rules = WeaponSettings.Read(input);
                }
                catch (FileNotFoundException)
                {
                    Log.LogInfo("Steam build verified. Weapon changes are disabled; no weapon config file.");
                    return;
                }

                if (rules.Length == 0)
                {
                    Log.LogInfo("Steam build verified. Weapon changes are disabled; profile is empty.");
                    return;
                }

                WeaponPatch.Install(HarmonyInstance, game.LoadDefinition, game.GetDamage, game.GetDamageType,
                    game.SetAttackAp, game.RangeConstructor, game.Mechanical, rules, message => Log.LogInfo(message));
                Log.LogInfo("Weapon patch installed. Configured definitions: " + rules.Length);
            }
            catch (Exception error)
            {
                Log.LogError("Weapon patch not enabled: " + error);
            }
        }
    }
}
