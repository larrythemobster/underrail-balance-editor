using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace UnderrailBalance.Plugin
{
    internal static class FishingSettings
    {
        internal const string FileName="underrailbalance.gameplay.cfg";
        internal static readonly ProgressionSettings.Rule[] Rules={
            new ProgressionSettings.Rule("difficultyDominatingUncapped","DOMINATING: remove level cap",0,0,1,"1 removes the gameplay level cap with Expedition. 0 retains the original cap. Native integer storage limits still apply. Explicit Custom caps and other difficulty mechanics remain unchanged."),
            new ProgressionSettings.Rule("difficultyNpcHealthPercent","Enemy health multiplier",100,1,1000,"Absolute difficulty percentage. Applies on any selected difficulty when customized; 100% = normal, 200% = DOMINATING. Other health modifiers remain."),
            new ProgressionSettings.Rule("difficultyBossHealthPercent","Boss health multiplier",100,1,1000,"Absolute difficulty percentage; 100% = normal, 400% = DOMINATING. Other health modifiers remain."),
            new ProgressionSettings.Rule("difficultyDegradationPercent","Item degradation rate",100,0,1000,"Absolute durability-loss percentage; 25% = quarter wear, 0% = no difficulty-scaled wear. Applies on any selected difficulty."),
            new ProgressionSettings.Rule("enemyMechanicalResistancePercent","Target mechanical resistance multiplier",100,0,300,"Percent of native mechanical resistance for player-origin attacks against other characters. Native ammo modifiers and immunities remain. 50 = half resistance."),
            new ProgressionSettings.Rule("enemyMechanicalThresholdPercent","Target mechanical damage threshold multiplier",100,0,300,"Percent of native mechanical damage threshold for player-origin attacks against other characters. 50 = half threshold. Does not change player armor."),
            new ProgressionSettings.Rule("enemyPenetration5Percent","5mm armor penetration",0,0,100,"Additional in-game mechanical resistance and threshold bypass for player attacks using this ammo family. Stacks multiplicatively with native ammo effects; 0 = original."),
            new ProgressionSettings.Rule("enemyPenetration762Percent","7.62mm armor penetration",0,0,100,"Additional in-game mechanical resistance and threshold bypass for player attacks using this ammo family."),
            new ProgressionSettings.Rule("enemyPenetration9Percent","9mm armor penetration",0,0,100,"Additional in-game mechanical resistance and threshold bypass for player attacks using this ammo family."),
            new ProgressionSettings.Rule("enemyPenetration44Percent",".44 armor penetration",0,0,100,"Additional in-game mechanical resistance and threshold bypass for player attacks using this ammo family."),
            new ProgressionSettings.Rule("enemyPenetration86Percent","8.6mm armor penetration",0,0,100,"Additional in-game mechanical resistance and threshold bypass for player attacks using this ammo family."),
            new ProgressionSettings.Rule("enemyPenetration127Percent","12.7mm armor penetration",0,0,100,"Additional in-game mechanical resistance and threshold bypass for player attacks using this ammo family."),
            new ProgressionSettings.Rule("generatedQualityPercent","Generated quality multiplier",100,10,300,"Scales new random rolls and can change material/item tiers, including NPC gear. Fixed-quality and existing items are unchanged. Default ceiling when active: Q300."),
            new ProgressionSettings.Rule("generatedQualityMin","Generated quality floor",1,1,300,"Optional floor for randomized quality rolls, before any item-specific native restrictions."),
            new ProgressionSettings.Rule("generatedQualityMax","Generated quality ceiling",300,1,300,"Ceiling when quality generation is enabled; default Q300. Raising the ceiling alone does not raise original rolls."),
            new ProgressionSettings.Rule("weaponRetrofitEnabled","Install attachments on existing weapons",0,0,1,"1 enables right-click attachment installation in the player inventory outside combat. Requires compatible components, available slots and crafting skill. Supports eligible crafted, purchased, looted and unique conventional firearms, crossbows and energy pistols. Heavy weapons and melee weapons are not supported."),
            new ProgressionSettings.Rule("sightCompatibilityExpanded","Expanded sight compatibility",0,0,1,"1 allows reflex sights on pistols, SMGs, shotguns and energy pistols, laser sights on assault rifles, shotguns and energy pistols, and rapid reloaders on shotguns and energy pistols. Crossbows with expanded slots accept a conventional scope, reflex sight, laser sight, string and either reloader. Applies when crafting or retrofitting eligible weapons."),
            new ProgressionSettings.Rule("deviceLanternEnergyPercent","Electric lantern: power consumption",100,0,300,"Percent of original recurring drain and activation charge requirement. 25 = quarter consumption. 0 = no recurring drain."),
            new ProgressionSettings.Rule("deviceNightVisionEnergyPercent","Night vision goggles: power consumption",100,0,300,"Percent of original battery usage and charge requirements. Existing active effects use the new rate after restart."),
            new ProgressionSettings.Rule("deviceEnergyWeaponPercent","Energy weapons: energy per shot",100,0,300,"Overall percent of energy used per shot by all energy weapons, applied after attachment costs. Includes existing and named weapons; stored item stats are unchanged. 50 = twice the shots per charge; 0 = no energy use."),
            new ProgressionSettings.Rule("deviceEnergyCoreCapacityPercent","Plasma core: weapon battery capacity",100,25,500,"Percent of maximum energy for crafted energy weapons built with a plasma core, including weapons you already own. Multiplies with the weapon's own battery capacity setting. Unique weapons without a core are unaffected."),
            new ProgressionSettings.Rule("attachmentLaserPrecisionPercent","Laser sight: precision bonus",100,0,300,"Percent of native laser precision bonus. 100 = vanilla; 200 = double."),
            new ProgressionSettings.Rule("attachmentPistolMagazinePercent","Pistol extended magazine: capacity",125,100,300,"Final capacity as percent of unextended capacity. 125 = vanilla; 200 = double capacity."),
            new ProgressionSettings.Rule("attachmentSmgMagazinePercent","SMG extended magazine: capacity",125,100,300,"Final capacity as percent of unextended capacity. 125 = vanilla; 200 = double capacity."),
            new ProgressionSettings.Rule("attachmentRifleMagazinePercent","Assault rifle extended magazine: capacity",125,100,300,"Final capacity as percent of unextended capacity. 125 = vanilla; 200 = double capacity."),
            new ProgressionSettings.Rule("attachmentSniperMagazinePercent","Sniper extended magazine: capacity",125,100,300,"Final capacity as percent of unextended capacity. 125 = vanilla; 200 = double capacity."),
            new ProgressionSettings.Rule("attachmentRapidApPercent","Rapid reloader: attack AP reduction",20,1,80,"Native attack AP reduction percentage (20 = original). Native minimum reduction of one AP remains."),
            new ProgressionSettings.Rule("attachmentRapidChancePercent","Rapid reloader: proc chance",25,0,100,"Chance of the native rapid-reload effect, in percent. 25 = vanilla."),
            new ProgressionSettings.Rule("attachmentSmartPercent","Smart module: special attack damage bonus",100,0,300,"Percent of the native quality-scaled special attack bonus."),
            new ProgressionSettings.Rule("attachmentEnergySmartPercent","Smart module: energy cost (energy pistols)",100,0,300,"Percent of the energy per shot the module adds (native: +1 and +10%). Applies to crafted energy pistols you already own."),
            new ProgressionSettings.Rule("attachmentEnergyAmplifierPercent","Circular wave amplifier: energy cost",100,0,300,"Percent of the energy per shot the amplifier adds (native: +1 and +10%). Applies to crafted energy pistols you already own."),
            new ProgressionSettings.Rule("attachmentEnergyPolarizerPercent","Polarizer: energy cost",100,0,300,"Percent of the polarizer's added energy per shot (native: +20%). Applies to crafted energy pistols you already own."),
            new ProgressionSettings.Rule("attachmentEnergyConverterPercent","Energy converter: energy saving",100,0,200,"Percent of the converter's native reduction (40-80% depending on quality). Cost never drops below zero. Applies to crafted energy pistols you already own."),
            new ProgressionSettings.Rule("attachmentCompensatorPercent","Barrel compensator: burst precision bonus",100,0,300,"Percent of the native burst precision contribution."),
            new ProgressionSettings.Rule("attachmentMuzzleRounds","Muzzle brake: extra burst shots",2,0,10,"Number of additional burst shots. 2 = vanilla."),
            new ProgressionSettings.Rule("attachmentBipodPrecisionPercent","Bipod: precision bonus",100,0,300,"Percent of native precision bonus and associated move-and-shoot penalty; native family scaling is preserved."),
            new ProgressionSettings.Rule("attachmentBipodApPercent","Bipod: AP penalty",100,0,300,"Percent of native AP penalty; native family rounding and scaling remain."),
            new ProgressionSettings.Rule("attachmentScopePrecisionPercent","Scope: precision bonus",100,0,300,"Percent of the standard scope's native precision bonus."),
            new ProgressionSettings.Rule("attachmentScopeCritPercent","Scope: critical chance bonus",100,0,300,"Percent of native critical chance contribution."),
            new ProgressionSettings.Rule("attachmentAnatomicalPrecisionBonus","Anatomically aware scope: added precision",0,0,100,"Additional percentage points of weapon precision; 0 preserves native behavior. Applies when crafting or installing the scope."),
            new ProgressionSettings.Rule("attachmentDigitalPrecisionBonus","Digital scope: added precision",0,0,100,"Additional percentage points of weapon precision; 0 preserves native behavior. Applies when crafting or installing the scope."),
            new ProgressionSettings.Rule("attachmentAnatomicalCritDamagePercent","Anatomically aware scope: critical damage",100,0,300,"Percent of native critical damage bonus."),
            new ProgressionSettings.Rule("attachmentDigitalCritPercent","Digital scope: critical chance",100,0,300,"Percent of native critical chance bonus."),
            new ProgressionSettings.Rule("attachmentReflexPrecisionPercent","Reflex sight: precision bonus",100,0,300,"Percent of native precision bonus."),
            new ProgressionSettings.Rule("attachmentReflexCritPercent","Reflex sight: critical chance bonus",100,0,300,"Percent of native critical chance bonus."),
            new ProgressionSettings.Rule("attachmentReflexFocusPercent","Reflex sight: move-and-shoot modifier",100,0,300,"Percent of the native move-and-shoot modifier; large values can turn the penalty into a bonus."),
            new ProgressionSettings.Rule("fishingWaitSeconds","Time between bite checks",5,1,30,"Average seconds between checks. A bite is not guaranteed."),
            new ProgressionSettings.Rule("fishingReelSeconds","Time to reel in a fish",4,1,60,"Average seconds a fish remains on the line. Fish selection and catch conditions are unchanged."),
            new ProgressionSettings.Rule("taserAp","Taser action point cost",10,1,100,"Base AP cost before other game modifiers."),
            new ProgressionSettings.Rule("taserCooldown","Taser cooldown",3,1,100,"Turns before using the taser again."),
            new ProgressionSettings.Rule("taserStun","Taser stun duration",1,1,100,"Base duration of the taser stun; native immunity rules remain."),
            new ProgressionSettings.Rule("taserDamagePercent","Taser damage multiplier",100,0,1000,"Percent of native electrical damage; retains component quality scaling."),
            new ProgressionSettings.Rule("taserEnergyPercent","Taser energy cost multiplier",100,0,1000,"Percent of native battery charge consumption; retains component quality scaling."),
            new ProgressionSettings.Rule("disableTimedRespawns","Disable ordinary timed enemy respawns",0,0,1,"1 prevents ordinary timed character respawns on area reload. Globally tracked characters and scripted spawns remain. Re-enabling can allow pending timers to expire."),
            new ProgressionSettings.Rule("expandedWorldContent","More random dungeons and side quests",0,0,1,"New campaign only. Enables more compatible random dungeon/quest fragments; native difficulty, DLC, entrance availability and prerequisites still apply. 0 = original, 1 = expanded. Does not unlock mutually exclusive story choices or random events."),
            new ProgressionSettings.Rule("randomEncounterMinimumChancePercent","Random encounter minimum chance",0,0,100,"Each encounter rolls at this chance or its own, whichever is higher. 100 = always, 0 = original. Encounters switched off by quests stay off; zone cooldowns still apply.")
        };
        internal static Dictionary<string,int> Read(Stream stream)=>ReadFor(stream,null);
        // The editor validates the entire document. Each runtime plugin validates
        // its own keys so a damaged unrelated setting cannot disable its feature.
        // A bad file header or excessive file size remains a shared failure.
        internal static Dictionary<string,int> ReadFor(Stream stream,string prefix)
        {
            if(stream.Length>8192)throw new InvalidDataException("Gameplay settings are too large.");
            var result=new Dictionary<string,int>(StringComparer.Ordinal);
            bool schema=false;
            using(var reader=new StreamReader(stream))
            {
                string line;
                while((line=reader.ReadLine())!=null)
                {
                    line=line.Trim();
                    if(line.Length==0||line[0]=='#')continue;
                    if(!schema){if(line!="schemaVersion=1")throw new InvalidDataException("Invalid gameplay settings version.");schema=true;continue;}
                    int split=line.IndexOf('=');
                    if(prefix!=null&&!line.StartsWith(prefix,StringComparison.Ordinal))continue;
                    if(split<1)throw new InvalidDataException("Invalid gameplay setting.");
                    var key=line.Substring(0,split).Trim();
                    var rule=Array.Find(Rules,r=>r.Key==key);
                    int value;
                    if(rule==null||!int.TryParse(line.Substring(split+1).Trim(),NumberStyles.None,CultureInfo.InvariantCulture,out value)||value<rule.Min||value>rule.Max||result.ContainsKey(key))
                        throw new InvalidDataException("Invalid or duplicate gameplay setting: "+key);
                    result.Add(key,value);
                }
            }
            if(!schema)throw new InvalidDataException("Missing gameplay settings version.");
            if(result.TryGetValue("generatedQualityMin",out var min)&&result.TryGetValue("generatedQualityMax",out var max)&&min>max)
                throw new InvalidDataException("Generated quality floor must not exceed the ceiling.");
            return result;
        }
    }
}
