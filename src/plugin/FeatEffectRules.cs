namespace UnderrailBalance.Plugin
{
    internal static partial class FeatEffects
    {
        internal sealed class Rule
        {
            internal readonly string Feat,Key,Label,Unit,Detail;
            internal readonly int Original,Min,Max;
            internal Rule(string feat,string key,string label,int original,int min,int max,string unit,string detail)
            {Feat=feat;Key=key;Label=label;Original=original;Min=min;Max=max;Unit=unit;Detail=detail;}
        }
        internal static bool WeaponToggle(Rule r)=>(r.Feat=="b03"||r.Feat=="dtc"||r.Feat=="q1")&&r.Min==0&&r.Max==1;
        internal static bool WeaponToggle(string key)=>System.Array.Exists(Rules,r=>r.Key==key&&WeaponToggle(r));
        internal static readonly Rule[] Rules={
            new Rule("c4y","interloperStealthPenalty","Stealth movement speed penalty",30,0,100,"%","Base penalty when Interloper is owned. Native specialization reduces it further, to a minimum of zero."),
            new Rule("c4y","interloperRetainedMovement","Retained movement points",15,0,1000,"MP","Maximum native movement points retained in combat while stealthed, before specialization."),
            new Rule("y6","specialTacticsInCombat","Allow activation during combat",0,0,1,"","0 = original; 1 = allow combat activation. Native requirements, cooldown and special bolt effects remain."),
            new Rule("alw","sprintMovement","Movement point bonus",30,0,1000,"MP","Base bonus; native specialization still applies."),
            new Rule("alw","sprintDuration","Duration",7,1,600,"seconds","Native status duration, including Expert Sprint."),
            new Rule("alw","sprintCooldown","Cooldown",10,1,100,"turns","Base cooldown; native cooldown modifiers still apply."),
            new Rule("bnj","packRathoundCapacity","Carry capacity bonus",50,0,10000,"points","Extra carrying capacity before specialization."),
            new Rule("enb","nimblePenaltyReduction","Armor penalty reduction",15,0,100,"%","Percentage points removed from armor penalty."),
            new Rule("enb","nimbleDefenseBonus","Dodge and evasion bonus",15,0,1000,"%","Applies only at zero armor penalty, retaining native specialization."),
            new Rule("bbn","snipeDamagePercent","Base damage multiplier",225,100,1000,"%","Base Snipe damage before stealth and specialization."),
            new Rule("bbn","snipeStealthPercent","Bonus per stealth point",1,0,20,"%","Additional damage per stealth skill point."),
            new Rule("bbn","snipeCooldown","Cooldown",3,1,100,"turns","Time before Snipe can be used again."),
            new Rule("bbn","snipeFiringDelayMs","Firing preparation delay",4000,0,4000,"ms","4000 = vanilla; 500 = Aimed Shot timing; 0 removes the preparation delay, not the normal firing animation."),
            new Rule("a3p","versatilityPercent","Skill effectiveness",60,0,100,"%","Minimum effective skill relative to the highest eligible combat skill."),
            new Rule("cd7","criticalPowerStep","Critical damage step",1,1,100,"%","Additional bonus is awarded for each step above the threshold."),
            new Rule("cd7","criticalPowerThreshold","Critical damage threshold",100,0,500,"%","Only the portion of critical damage above this threshold counts."),
            new Rule("cd7","criticalPowerBonus","Bonus per step",1,0,100,"%","Additional critical damage for each step."),
            new Rule("be1","suppressiveAccuracy","Accuracy penalty",10,0,100,"%","Base ranged accuracy penalty on affected enemies."),
            new Rule("be1","suppressiveAp","Action point penalty",5,0,100,"AP","Base action point reduction."),
            new Rule("be1","suppressiveMovement","Movement point penalty",10,0,100,"MP","Base movement point reduction."),
            new Rule("be1","suppressiveDuration","Duration",1,1,100,"turns","Duration of suppression."),
            new Rule("m6","specOpsBurstReduction","Burst AP reduction",100,0,200,"%","Subtracts this many percentage points from the normal SMG burst multiplier."),
            new Rule("m6","specOpsGrenadeReduction","Grenade cooldown reduction",1,0,10,"turns","Reduction for eligible tactical grenades; native minimum still applies."),
            new Rule("q1","bulletTimeReduction","AP cost reduction",30,0,100,"%","Base reduction for eligible weapon types. Native minimum AP and specialization still apply."),
            new Rule("q1","bulletTimeCooldown","Cooldown",10,1,100,"turns","Time before Bullet Time can be activated again."),
            new Rule("q1","bulletTimePistols","Firearm pistols",1,0,1,"","Original conventional-firearm eligibility."),
            new Rule("q1","bulletTimeSmgs","Submachine guns",0,0,1,"","Allows Bullet Time AP reduction with SMGs."),
            new Rule("q1","bulletTimeRifles","Assault rifles",0,0,1,"","Allows Bullet Time AP reduction with assault rifles."),
            new Rule("q1","bulletTimeSnipers","Sniper rifles",0,0,1,"","Allows Bullet Time AP reduction with sniper rifles."),
            new Rule("q1","bulletTimeShotguns","Shotguns",0,0,1,"","Allows Bullet Time AP reduction with shotguns."),
            new Rule("q1","bulletTimeCrossbows","Crossbows",0,0,1,"","Allows Bullet Time AP reduction with crossbows."),
            new Rule("b8s","fastMetabolismHealing","Healing bonus",25,0,200,"%", "Base healing bonus before specialization."),
            new Rule("bk8","blitzAp","Maximum AP gain",20,0,100,"AP","Native movement-point conversion and specialization still apply."),
            new Rule("bk8","blitzCooldown","Cooldown",10,1,100,"turns","Native specialization still applies."),
            new Rule("dtc","gunslingerApReduction","AP cost reduction",3,0,50,"AP","Base attack AP reduction for eligible weapons; the native minimum still applies."),
            new Rule("dtc","gunslingerInitiative","Initiative bonus",7,0,100,"points","Base bonus while wielding an eligible weapon; specialization still applies."),
            new Rule("dtc","gunslingerPistols","Firearm pistols",1,0,1,"","Original firearm-pistol eligibility."),
            new Rule("dtc","gunslingerEnergyPistols","Energy pistols",0,0,1,"","Allows the Gunslinger AP and initiative bonus with energy pistols."),
            new Rule("dtc","gunslingerSmgs","Submachine guns",0,0,1,"","Allows the Gunslinger AP and initiative bonus with SMGs."),
            new Rule("dtc","gunslingerRifles","Assault rifles",0,0,1,"","Allows the Gunslinger AP and initiative bonus with assault rifles."),
            new Rule("dtc","gunslingerSnipers","Sniper rifles",0,0,1,"","Allows the Gunslinger AP and initiative bonus with sniper rifles."),
            new Rule("dtc","gunslingerShotguns","Shotguns",0,0,1,"","Allows the Gunslinger AP and initiative bonus with shotguns."),
            new Rule("dtc","gunslingerCrossbows","Crossbows",0,0,1,"","Allows the Gunslinger AP and initiative bonus with crossbows."),
            new Rule("avk","aimedShotCooldown","Cooldown",3,1,12,"turns","Time before Aimed Shot can be used again."),
            new Rule("elo","rapidFireCooldown","Cooldown",2,1,12,"turns","Time before Rapid Fire can be used again."),
            new Rule("elo","rapidFireApPercent","AP cost",150,100,300,"%","Percentage of a normal attack cost. Specialization still applies."),
            new Rule("cld","pointShotCooldown","Cooldown",1,1,12,"turns","Time before Point Shot can be used again."),
            new Rule("cld","pointShotApPercent","AP cost",50,25,150,"%","Percentage of a normal attack cost. Specialization still applies."),
            new Rule("b03","sharpshooterBonus","Critical damage bonus",30,0,100,"%","Base bonus; specialization still applies."),
            new Rule("b03","sharpshooterPistols","Pistols",1,0,1,"","Original pistol focus rules apply."),
            new Rule("b03","sharpshooterCrossbows","Crossbows",1,0,1,"","Requires full focus."),
            new Rule("b03","sharpshooterSnipers","Sniper rifles",1,0,1,"","Requires full focus."),
            new Rule("b03","sharpshooterRifles","Assault rifles",0,0,1,"","Requires full focus."),
            new Rule("b03","sharpshooterSmgs","Submachine guns",0,0,1,"","Requires full focus."),
            new Rule("b03","sharpshooterShotguns","Shotguns",0,0,1,"","Requires full focus."),
            new Rule("dfb","recklessnessBonus","Critical hit chance bonus",7,0,50,"%","Base bonus to critical hit chance."),
            new Rule("dfb","recklessnessPenalty","Incoming critical hit chance",3,0,50,"%","Additional chance of receiving critical hits.")
        };
    }
}
