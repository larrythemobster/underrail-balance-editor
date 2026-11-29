using System;
using System.Text.RegularExpressions;
namespace UnderrailBalance.Plugin
{
    internal static class DirectRules
    {
        internal static bool Feat(string key,out int min,out int max)
        {
            var m=Regex.Match(key,@"\Afeat\.([a-z0-9]{1,12})\.(ability|skill)\.([0-9]{1,2})\z");
            min=m.Success&&m.Groups[2].Value=="ability"?3:0;
            max=m.Success&&m.Groups[2].Value=="ability"?18:160;
            return m.Success;
        }
        internal static bool Recipe(string key,out int min,out int max)
        {
            if(Regex.IsMatch(key,@"\Arecipe\.[a-z0-9]{1,12}\.output\.quantity\z")){min=1;max=100;return true;}
            var m=Regex.Match(key,@"\Arecipe\.([a-z0-9]{1,12})\.(skill|ingredient)\.([A-Za-z0-9_]{1,64})\z");
            bool skill=m.Success&&m.Groups[2].Value=="skill";
            min=skill?0:1;max=skill?200:50;
            return m.Success&&(!skill||CraftingSettings.IsCraftingSkill(m.Groups[3].Value));
        }
    }
}
