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
        internal static readonly Rule[] Rules={
            new Rule("avk","aimedShotCooldown","Cooldown",3,1,12,"turns","Time before Aimed Shot can be used again."),
            new Rule("elo","rapidFireCooldown","Cooldown",2,1,12,"turns","Time before Rapid Fire can be used again."),
            new Rule("elo","rapidFireApPercent","AP cost",150,100,300,"%","Percentage of a normal attack cost. Specialization still applies."),
            new Rule("cld","pointShotCooldown","Cooldown",1,1,12,"turns","Time before Point Shot can be used again."),
            new Rule("cld","pointShotApPercent","AP cost",50,25,150,"%","Percentage of a normal attack cost. Specialization still applies."),
            new Rule("b03","sharpshooterBonus","Critical damage bonus",30,0,100,"%","Base bonus; specialization still applies."),
            new Rule("b03","sharpshooterRifles","Include assault rifles",0,0,1,"","0 = original weapons; 1 = also apply to fully focused assault rifles."),
            new Rule("dfb","recklessnessBonus","Critical hit chance bonus",7,0,50,"%","Base bonus to critical hit chance."),
            new Rule("dfb","recklessnessPenalty","Incoming critical hit chance",3,0,50,"%","Additional chance of receiving critical hits.")
        };
    }
}
