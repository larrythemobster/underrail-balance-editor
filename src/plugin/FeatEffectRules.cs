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
        internal static bool WeaponToggle(Rule r)=>r.Feat=="b03"&&r.Min==0&&r.Max==1;
        internal static bool WeaponToggle(string key)=>System.Array.Exists(Rules,r=>r.Key==key&&WeaponToggle(r));
        internal static readonly Rule[] Rules={
            new Rule("q1","bulletTimeReduction","AP cost reduction",30,0,100,"%","Base reduction for eligible firearm pistols. Native minimum AP and specialization still apply."),
            new Rule("q1","bulletTimeCooldown","Cooldown",10,1,100,"turns","Time before Bullet Time can be activated again."),
            new Rule("dtc","gunslingerApReduction","AP cost reduction",3,0,50,"AP","Base pistol attack AP reduction; the native minimum still applies."),
            new Rule("dtc","gunslingerInitiative","Initiative bonus",7,0,100,"points","Base bonus while wielding an eligible pistol; specialization still applies."),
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
