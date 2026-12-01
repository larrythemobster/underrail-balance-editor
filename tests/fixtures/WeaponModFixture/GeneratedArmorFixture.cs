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
            var q40=ItemSettings.ReadArmor(new MemoryStream(Encoding.UTF8.GetBytes(settings+"generatedArmor.leather.q40ResistanceMechanical=30\ngeneratedArmor.leather.q40ThresholdMechanical=10\ngeneratedArmor.leather.q40Penalty=0\n")));
            Check(ItemSettings.ResolveArmorFactor(q40,"leather","q40ResistanceMechanical","resistancePercent")==1.5,"Absolute target overrides multiplier");
            Check(ItemSettings.ResolveArmorFactor(q40,"leather","q40ThresholdMechanical","thresholdPercent")==2,"Absolute threshold overrides zero multiplier");
            Check(ItemSettings.ResolveArmorFactor(q40,"leather","q40Penalty","penaltyPercent")==0,"Explicit zero target");
            Check(ItemSettings.ResolveArmorFactor(q40,"leather","q40ResistanceCold","resistancePercent")==2,"Other damage types still inherit");
            q40.Remove("generatedArmor.leather.q40ResistanceMechanical");
            Check(ItemSettings.ResolveArmorFactor(q40,"leather","q40ResistanceMechanical","resistancePercent")==2,"Target reset restores multiplier");
            Invalid("generatedArmor.body.q40ResistanceMechanical=30");
            Invalid("generatedArmor.balaclava.q40ThresholdCold=5");
            Invalid("generatedArmor.tabi.q40Penalty=5");
            Invalid("generatedArmor.leather.q40ResistanceMechanical=101");
            Invalid("generatedArmor.leather.q40ThresholdMechanical=501");
            Invalid("generatedArmor.leather.q40Penalty=-1");
            int count=0;
            foreach(var group in ItemSettings.GeneratedArmorGroups)
            foreach(var property in ItemSettings.ArmorTargetProperties)
            {
                if(!ItemSettings.TryArmorReference(group,property,out int reference))continue;
                Check(ItemSettings.GeneratedArmorKey("generatedArmor."+group+"."+property,out int max)&&reference>0&&reference<=max,"Valid Q40 reference");
                count++;
            }
            Check(count==33,"Q40 reference count: "+count);
            Console.WriteLine("Generated armor family classification, Q40 targets and profile precedence passed.");
        }
    }
}
