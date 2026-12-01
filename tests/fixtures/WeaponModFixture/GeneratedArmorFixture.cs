using System;
using System.IO;
using System.Text;
using UnderrailBalance.Plugin;

namespace WeaponModFixture
{
    internal static class GeneratedArmorFixture
    {
        private static void Check(bool ok,string message)
        {
            if(!ok)throw new InvalidOperationException(message);
        }
        private static void Invalid(string key)
        {
            try{ItemSettings.ReadArmor(new MemoryStream(Encoding.UTF8.GetBytes("schemaVersion=1\n"+key))); }
            catch(InvalidDataException){return;}
            throw new InvalidOperationException("Invalid generated armor setting accepted: "+key);
        }
        internal static void Run()
        {
            foreach(var row in new[]{
                new[]{"body","Armor.Leather.Rathound","leather"},new[]{"body","Armor.Leather.Overcoat.Pig","leather"},
                new[]{"body","Armor.Metal.Steel","metal"},new[]{"body","Armor.Vest.Sturdy","tacticalVest"},
                new[]{"body","riotGearVest.4","riotGear"},new[]{"body","riotGearCoat.4","riotGear"},
                new[]{"feet","Greaves.Metal.Steel","greaves"},new[]{"feet","Boots.Leather.Rathound","boots"},
                new[]{"head","Helmet.Metal.Steel","metalHelmet"},new[]{"head","balaclava.0","balaclava"},
                new[]{"feet","Armors.210","tabi"},new[]{"feet","TabiBoots.1.2","tabi"},
                new[]{"feet","Armors.999","feet"},new[]{"body","Boots.Leather.Rathound","body"},
                new[]{"head","Armor.Metal.Steel","head"},new[]{"body","Armor.Leather.","body"},
                new[]{"feet",null,"feet"},new[]{"body","Unknown","body"}})
                Check(ItemSettings.GeneratedArmorGroup(row[0],row[1])==row[2],"Armor classification: "+row[1]);
            var settings="schemaVersion=1\ngeneratedArmor.all.resistancePercent=125\ngeneratedArmor.body.resistancePercent=150\ngeneratedArmor.leather.resistancePercent=200\ngeneratedArmor.leather.thresholdPercent=0\ngeneratedArmor.metal.resistancePercent=100\n";
            var rules=ItemSettings.ReadArmor(new MemoryStream(Encoding.UTF8.GetBytes(settings)));
            Check(ItemSettings.ResolveGeneratedArmorPercent(rules,"leather","resistancePercent")==200,"Family precedence");
            Check(ItemSettings.ResolveGeneratedArmorPercent(rules,"metal","resistancePercent")==100,"Explicit native override");
            Check(ItemSettings.ResolveGeneratedArmorPercent(rules,"riotGear","resistancePercent")==150,"Slot fallback");
            Check(ItemSettings.ResolveGeneratedArmorPercent(rules,"boots","resistancePercent")==125,"Global fallback");
            Check(ItemSettings.ResolveGeneratedArmorPercent(rules,"leather","thresholdPercent")==0,"Explicit zero override");
            Check(ItemSettings.ResolveGeneratedArmorPercent(rules,"metal","thresholdPercent")==100,"Independent field fallback");
            Check(ItemSettings.ResolveGeneratedArmorPercent(rules,"all","penaltyPercent")==100,"Native fallback");
            foreach(var group in ItemSettings.GeneratedArmorGroups)
            foreach(var property in ItemSettings.GeneratedArmorProperties)
                Check(ItemSettings.GeneratedArmorKey("generatedArmor."+group+"."+property),"Registered group/property");
            Invalid("generatedArmor.unknown.resistancePercent=150");
            Invalid("generatedArmor.leather.resistancePercent=301");
            Invalid("generatedArmor.leather.resistancePercent=-1");
            Invalid("generatedArmor.leather.damage=1");
            Invalid("generatedArmor.leather.resistancePercent=125\ngeneratedArmor.leather.resistancePercent=150");
            Console.WriteLine("Generated armor family classification and profile precedence passed.");
        }
    }
}
