using System;
using System.Text.RegularExpressions;
namespace UnderrailBalance.Plugin
{
    internal static class DirectRules
    {
        internal static bool Feat(string key,out int min,out int max)
        {
            foreach(var rule in FeatEffects.Rules)if(rule.Key==key){min=rule.Min;max=rule.Max;return true;}
            var m=Regex.Match(key,@"\Afeat\.([a-z0-9]{1,12})\.(ability|skill)\.([0-9]{1,2})\z");
            min=m.Success&&m.Groups[2].Value=="ability"?3:0;
            max=m.Success&&m.Groups[2].Value=="ability"?18:160;
            return m.Success;
        }
        internal static bool EquipmentCost(string recipe,string slot)
        {
            switch(recipe)
            {
                case "bew":return slot=="barrel";
                case "cl":return slot=="scraps";
                case "asn":return slot=="mech_scraps"||slot=="electronic_scraps";
                case "aol":return slot=="opticalFiber";
                case "d46":case "aw7":return slot=="soles";
                case "dfq":return slot=="primaryScraps"||slot=="secondaryScraps";
                case "eez":return slot=="tnt";
                default:return false;
            }
        }
        internal static bool Recipe(string key,out int min,out int max)
        {
            if(Regex.IsMatch(key,@"\Arecipe\.[a-z0-9]{1,12}\.output\.quantity\z")){min=1;max=100;return true;}
            var m=Regex.Match(key,@"\Arecipe\.([a-z0-9]{1,12})\.(skill|ingredient)\.([A-Za-z0-9_]{1,64})\z");
            bool skill=m.Success&&m.Groups[2].Value=="skill";
            min=skill?0:1;max=skill?200:m.Success&&EquipmentCost(m.Groups[1].Value,m.Groups[3].Value)?500:50;
            return m.Success&&(!skill||CraftingSettings.IsCraftingSkill(m.Groups[3].Value));
        }
    }
}
