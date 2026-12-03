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
            new ProgressionSettings.Rule("difficultyNpcHealthPercent","Enemy health multiplier",200,1,1000,"Absolute difficulty percentage. Applies on any selected difficulty when customized; 100% = normal, 200% = DOMINATING. Other health modifiers remain."),
            new ProgressionSettings.Rule("difficultyBossHealthPercent","Boss health multiplier",400,1,1000,"Absolute difficulty percentage; 100% = normal, 400% = DOMINATING. Other health modifiers remain."),
            new ProgressionSettings.Rule("difficultyDegradationPercent","Item degradation rate",100,0,1000,"Absolute durability-loss percentage; 25% = quarter wear, 0% = no difficulty-scaled wear. Applies on any selected difficulty."),
            new ProgressionSettings.Rule("generatedQualityPercent","Generated quality multiplier",100,10,300,"Scales random quality rolls for newly generated components and equipment (including NPC gear). Fixed-quality items and existing items are unchanged."),
            new ProgressionSettings.Rule("generatedQualityMin","Generated quality floor",1,1,300,"Optional floor for randomized quality rolls, before any item-specific native restrictions."),
            new ProgressionSettings.Rule("generatedQualityMax","Generated quality ceiling",300,1,300,"Optional ceiling for randomized quality rolls, before any item-specific native restrictions. A higher ceiling alone does not raise the original rolls."),
            new ProgressionSettings.Rule("fishingWaitSeconds","Time between bite checks",5,1,30,"Average seconds between checks. A bite is not guaranteed."),
            new ProgressionSettings.Rule("fishingReelSeconds","Time to reel in a fish",4,1,60,"Average seconds a fish remains on the line. Fish selection and catch conditions are unchanged."),
            new ProgressionSettings.Rule("taserAp","Taser action point cost",10,1,100,"Base AP cost before other game modifiers."),
            new ProgressionSettings.Rule("taserCooldown","Taser cooldown",3,1,100,"Turns before using the taser again."),
            new ProgressionSettings.Rule("taserStun","Taser stun duration",1,1,100,"Base duration of the taser stun; native immunity rules remain."),
            new ProgressionSettings.Rule("taserDamagePercent","Taser damage multiplier",100,0,1000,"Percent of native electrical damage; retains component quality scaling."),
            new ProgressionSettings.Rule("taserEnergyPercent","Taser energy cost multiplier",100,0,1000,"Percent of native battery charge consumption; retains component quality scaling."),
            new ProgressionSettings.Rule("disableTimedRespawns","Disable ordinary timed enemy respawns",0,0,1,"1 prevents ordinary timed character respawns on area reload. Globally tracked characters and scripted spawns remain. Re-enabling can allow pending timers to expire."),
            new ProgressionSettings.Rule("expandedWorldContent","More random dungeons and side quests",0,0,1,"New campaign only. Enables more compatible random dungeon/quest fragments; native difficulty, DLC, entrance availability and prerequisites still apply. 0 = original, 1 = expanded. Does not unlock mutually exclusive story choices or random events.")
        };
        internal static Dictionary<string,int> Read(Stream stream)
        {
            if(stream.Length>2048)throw new InvalidDataException("Gameplay settings are too large.");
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
