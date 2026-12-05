using System;
using System.IO;
using System.Globalization;
using System.Collections.Generic;

namespace UnderrailBalance.Plugin
{
    internal sealed class CraftingSettings
    {
        internal readonly int SkillPercent, FirearmQualityPercent, MaterialPercent, PistolEnhancementSlots, RifleEnhancementSlots, MetalArmorEnhancementSlots, CrossbowEnhancementSlots, ShotgunEnhancementSlots, EnergyPistolEnhancementSlots;
        internal readonly Dictionary<string,int> Direct;
        private CraftingSettings(int skill,int quality,int material,Dictionary<string,int> direct,int pistolSlots,int rifleSlots,int armorSlots,int crossbowSlots,int shotgunSlots,int energySlots) { SkillPercent=skill; FirearmQualityPercent=quality; MaterialPercent=material; Direct=direct; PistolEnhancementSlots=pistolSlots; RifleEnhancementSlots=rifleSlots; MetalArmorEnhancementSlots=armorSlots; CrossbowEnhancementSlots=crossbowSlots; ShotgunEnhancementSlots=shotgunSlots; EnergyPistolEnhancementSlots=energySlots; }
        internal bool Enabled => SkillPercent!=100 || FirearmQualityPercent!=100 || MaterialPercent!=100 || Direct.Count!=0;
        internal static CraftingSettings Read(Stream stream)
        {
            if(stream.Length>32768) throw new InvalidDataException("Crafting profile too large.");
            var fields=new Dictionary<string,int>(StringComparer.Ordinal);var direct=new Dictionary<string,int>(StringComparer.Ordinal);
            bool schema=false;
            using(var reader=new StreamReader(stream))
            {
                string line;
                while((line=reader.ReadLine())!=null)
                {
                    line=line.Trim();
                    if(line.Length==0 || line[0]=='#') continue;
                    if(!schema)
                    {
                        if(line!="schemaVersion=1") throw new InvalidDataException("Expected crafting schemaVersion=1.");
                        schema=true; continue;
                    }
                    int pos=line.IndexOf('='),value;
                    if(pos<1 || !int.TryParse(line.Substring(pos+1).Trim(),NumberStyles.None,CultureInfo.InvariantCulture,out value) )
                        throw new InvalidDataException("Invalid crafting percentage: "+line);
                    var key=line.Substring(0,pos).Trim();
                    if(DirectRules.Recipe(key,out var min,out var max)){if(value<min||value>max||direct.ContainsKey(key))throw new InvalidDataException("Invalid recipe setting: "+key);direct.Add(key,value);continue;}
                    if(key=="pistolEnhancementSlots"||key=="rifleEnhancementSlots"||key=="metalArmorEnhancementSlots"||key=="crossbowEnhancementSlots"||key=="shotgunEnhancementSlots"||key=="energyPistolEnhancementSlots"){if(value<(key=="shotgunEnhancementSlots"?1:key=="metalArmorEnhancementSlots"?3:2)||value>5||fields.ContainsKey(key))throw new InvalidDataException("Invalid enhancement slot count.");fields.Add(key,value);continue;}
                    if(value<25||value>200||(key!="skillRequirementPercent" && key!="firearmQualityEffectPercent" && key!="consumableMaterialPercent") || fields.ContainsKey(key))
                        throw new InvalidDataException("Unknown or duplicate crafting setting: "+key);
                    fields.Add(key,value);
                }
            }
            if(!schema) throw new InvalidDataException("Missing crafting schema.");
            int skill,quality,material;
            return new CraftingSettings(fields.TryGetValue("skillRequirementPercent",out skill)?skill:100,fields.TryGetValue("firearmQualityEffectPercent",out quality)?quality:100,fields.TryGetValue("consumableMaterialPercent",out material)?material:100,direct,fields.TryGetValue("pistolEnhancementSlots",out var pistolSlots)?pistolSlots:2,fields.TryGetValue("rifleEnhancementSlots",out var rifleSlots)?rifleSlots:2,fields.TryGetValue("metalArmorEnhancementSlots",out var armorSlots)?armorSlots:3,fields.TryGetValue("crossbowEnhancementSlots",out var crossbowSlots)?crossbowSlots:2,fields.TryGetValue("shotgunEnhancementSlots",out var shotgunSlots)?shotgunSlots:1,fields.TryGetValue("energyPistolEnhancementSlots",out var energySlots)?energySlots:2);
        }
        internal static int ScaleRequirement(int value,int percent)
        {
            if(value<=0 || percent==100) return value;
            return (int)Math.Max(1,Math.Min(int.MaxValue,Math.Ceiling(value*(double)percent/100.0)));
        }
        internal static int ScaleMaterial(int value,int percent)
        {
            return value<=1 ? value : ScaleRequirement(value,percent);
        }
        internal static bool IsCraftingSkill(string skill)
        {
            return string.Equals(skill,"Mechanics",StringComparison.OrdinalIgnoreCase) ||
                string.Equals(skill,"Electronics",StringComparison.OrdinalIgnoreCase) ||
                string.Equals(skill,"Chemistry",StringComparison.OrdinalIgnoreCase) ||
                string.Equals(skill,"Biology",StringComparison.OrdinalIgnoreCase) ||
                string.Equals(skill,"Tailoring",StringComparison.OrdinalIgnoreCase);
        }
    }
}
