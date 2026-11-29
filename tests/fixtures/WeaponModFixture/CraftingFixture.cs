using System;
using System.IO;
using System.Text;
using UnderrailBalance.Plugin;
namespace WeaponModFixture
{
    internal static class CraftingFixture
    {
        private static CraftingSettings Parse(string text)=>CraftingSettings.Read(new MemoryStream(Encoding.UTF8.GetBytes(text)));
        private static void Check(bool ok){if(!ok)throw new Exception("Crafting assertion failed.");}
        internal static void Run()
        {
            const string h="schemaVersion=1\n";
            Check(!Parse(h).Enabled);
            var p=Parse(h+"skillRequirementPercent=50\nfirearmQualityEffectPercent=150");
            Check(p.SkillPercent==50 && p.FirearmQualityPercent==150);
            Check(CraftingSettings.ScaleRequirement(49,50)==25 && CraftingSettings.ScaleRequirement(0,50)==0 && CraftingSettings.ScaleRequirement(1,25)==1);
            Check(Parse(h+"consumableMaterialPercent=50").MaterialPercent==50);
            Check(CraftingSettings.ScaleMaterial(1,200)==1 && CraftingSettings.ScaleMaterial(3,50)==2 && CraftingSettings.ScaleMaterial(10,50)==5);
            Check(CraftingSettings.IsCraftingSkill("mechanics") && !CraftingSettings.IsCraftingSkill("Hacking"));
            foreach(var bad in new[]{"","schemaVersion=2",h+"skillRequirementPercent=24",h+"firearmQualityEffectPercent=201",h+"skillRequirementPercent=100\nskillRequirementPercent=90",h+"unknown=100"})
            {bool rejected=false;try{Parse(bad);}catch(InvalidDataException){rejected=true;}Check(rejected);}
            Console.WriteLine("CraftingFixture passed");
        }
    }
}
