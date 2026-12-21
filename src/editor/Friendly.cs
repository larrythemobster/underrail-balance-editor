namespace UnderrailBalance.Editor;

internal static class Friendly
{
    internal static string Name(string selector)
    {
        var reference=WeaponReferences.Find(selector);
        if(reference!=null){var name=reference.name;if(reference.model=="additional"){name=System.Text.RegularExpressions.Regex.Replace(name,@"\b\d+-round |\b\d+-Chamber |\b\d+-Mag |\bJS ","");}return name+(reference.Crafted?" (crafted)":"");}
        if(selector.StartsWith("variant:"))
        {
            var variant=selector[8..].Split('@');
            return variant[0]+" — "+Name("subtype:"+variant[1]);
        }
        if(selector.StartsWith("model:"))return selector[6..]+" (crafted model)";
        var key=selector.Split(':')[1];
        if(selector.StartsWith("category:"))return key switch
        {
            "pistol"=>"All pistols","smg"=>"All submachine guns","assaultRifle"=>"All assault rifles","sniper"=>"All sniper rifles",
            "shotgun"=>"Shotguns","crossbow"=>"Crossbows","energy"=>"Energy and sonic weapons","chemical"=>"Chemical pistols","machineGun"=>"Machine guns and miniguns","launcher"=>"Grenade and rocket launchers","fusion"=>"Fusion cannons",
            "knife"=>"All knives","blunt"=>"All blunt weapons","glove"=>"All combat gloves","spear"=>"All spears","sword"=>"All swords and machetes",_=>key
        };
        var parts=key.Split('_');
        if(parts.Length==2 && new[]{"Pistol","Smg","AssaultRifle","Sniper"}.Contains(parts[0]))
        {
            var caliber=parts[1] switch{"5"=>"5 mm","762"=>"7.62 mm","9"=>"9 mm","44"=>".44","86"=>"8.6 mm","127"=>"12.7 mm",_=>parts[1]};
            var family=parts[0] switch{"Pistol"=>"pistols","Smg"=>"submachine guns","AssaultRifle"=>"assault rifles",_=>"sniper rifles"};
            return caliber+" "+family;
        }
        return key switch{"Knife"=>"Standard knives","Dagger"=>"Daggers","SerratedKnife"=>"Serrated knives","Crowbar"=>"Crowbars","Sledgehammer"=>"Sledgehammers",
            "Glove_Leather"=>"Leather combat gloves","Glove_Metal"=>"Metal combat gloves","Glove_Boxing"=>"Boxing gloves","Spear"=>"Spears","Sword"=>"Swords",
            "Machete_Straight"=>"Straight machetes","Machete_Curved"=>"Curved machetes","Shotgun_Regular"=>"Standard shotguns","Shotgun_Combat"=>"Combat shotguns","Crossbow"=>"Crossbows","Pistol_Laser"=>"Laser pistols","Pistol_Plasma"=>"Plasma pistols","Pistol_Electro"=>"Electroshock pistols","Pistol_Sonic"=>"Sonic weapons","Pistol_Acid_Blob"=>"Acid pistols","Pistol_Cryo_Blob"=>"Cryogenic pistols","Pistol_Indendiary_Blob"=>"Incendiary pistols","LMG_9"=>"9 mm machine guns","LMG_44"=>".44 machine guns","Minigun_44"=>".44 miniguns","Minigun_127"=>"12.7 mm miniguns","GrenadeLauncher_25"=>"25 mm grenade launchers","GrenadeLauncher_40"=>"40 mm grenade launchers","RocketLauncher_84"=>"84 mm rocket launchers","RocketLauncher_40"=>"40 mm rocket launchers","RocketLauncher_66"=>"66 mm rocket launchers","FusionCannon"=>"Fusion cannons",_=>key};
    }
    internal static string Group(string section)
    {
        if(section.StartsWith("category:"))return "";
        var reference=WeaponReferences.Find(section);
        if(reference!=null)return Group("subtype:"+reference.subtype);
        if(section.StartsWith("variant:"))return Group("subtype:"+section.Split('@')[1]);
        var key=section.Split(':')[1];
        if(section.StartsWith("model:"))
        {
            if(new[]{"Hawker","Hammerer","Neo Luger","Falchion"}.Contains(key))return "category:pistol";
            if(new[]{"Jaguar","Steel Cat","Jackrabbit","Impala"}.Contains(key))return "category:smg";
            if(new[]{"Marauder","Huszar","Hornet","Chimera"}.Contains(key))return "category:assaultRifle";
            return "category:sniper";
        }
        foreach(var family in UnderrailBalance.Plugin.MeleeRules.Families)
            if(family.Value.Contains(key))return "category:"+family.Key;
        foreach(var family in UnderrailBalance.Plugin.FirearmRules.Families)
            if(family.Value.Contains(key))return "category:"+family.Key;
        return "category:"+(key.Split('_')[0] switch{"Pistol"=>"pistol","Smg"=>"smg","AssaultRifle"=>"assaultRifle",_=>"sniper"});
    }
    internal static string Title(Field f)=>f.Key switch
    {
        "damageMin"=>"Minimum damage","damageMax"=>"Maximum damage","damagePercent"=>"Damage multiplier (keeps quality scaling)","baseAttackAp"=>"Base action points per attack","criticalChance"=>"Critical hit chance","criticalDamageBonus"=>"Critical hit damage bonus",
        "precisionBonus"=>"Weapon accuracy bonus","optimalRangeTiles"=>"Effective shooting range","maximumRangeTiles"=>"Maximum shooting range","optimalRangePercent"=>"Legacy effective range (%)","maximumRangePercent"=>"Legacy maximum range (%)","burstPrecision"=>"Burst fire accuracy bonus",
        "extraBurstRounds"=>"Additional rounds per burst","reloadCostPercent"=>"Reload action point cost","batteryCapacityPercent"=>"Battery capacity",
        "buyPricePercent"=>"Prices you pay","sellPricePercent"=>"Money you receive","restockIntervalPercent"=>"Time between restocks",
        "merchantCurrencyPercent"=>"Merchant cash reserves","merchantDemandPercent"=>"Items merchants will buy",
        "currencyPercent"=>"Money found in containers","ammoPercent"=>"Ammunition found in containers","consumablePercent"=>"Medical supplies and food",
        "skillRequirementPercent"=>"Required crafting skill","firearmQualityEffectPercent"=>"Firearm component effectiveness","consumableMaterialPercent"=>"Ammunition and medicine ingredients",
        "ripperDexterity"=>"Ripper — Dexterity requirement","ripperWill"=>"Ripper — Will requirement","ripperSkill"=>"Ripper — Melee or Throwing requirement",
        "shieldArmStrength"=>"Shield Arm — Strength requirement","expertiseDamageCap"=>"Expertise — maximum bonus damage",_=>f.Label
    };
    internal static bool Multiplier(Field f)=>new[]{"damagePercent","optimalRangePercent","maximumRangePercent","reloadCostPercent","batteryCapacityPercent","buyPricePercent","sellPricePercent","restockIntervalPercent","merchantCurrencyPercent","merchantDemandPercent","currencyPercent","ammoPercent","consumablePercent","skillRequirementPercent","firearmQualityEffectPercent","consumableMaterialPercent"}.Contains(f.Key);
    internal static int Suggested(Field f)=>Multiplier(f)?100:f.Key switch{"optimalRangeTiles"=>10,"maximumRangeTiles"=>15,"baseAttackAp"=>12,"criticalChance"=>10,"criticalDamageBonus"=>100,"ripperDexterity"=>10,"ripperWill"=>5,"ripperSkill"=>50,"shieldArmStrength"=>8,"expertiseDamageCap"=>20,_=>0};
    internal static string Unit(Field f)=>f.Key is "optimalRangeTiles" or "maximumRangeTiles"?"tiles":Multiplier(f)||new[]{"criticalChance","criticalDamageBonus","precisionBonus","burstPrecision"}.Contains(f.Key)?"%":f.Key=="baseAttackAp"?"AP":f.Key=="extraBurstRounds"?"rounds":f.Key is "expertiseDamageCap" or "damageMin" or "damageMax"?"damage":"points";
    internal static string Explain(Field f)=>f.Key switch
    {
        "damageMin"=>"Sets the lower base damage. Generated weapons scale this value relative to the original reference.","damageMax"=>"Sets the upper base damage. Generated weapons scale this value relative to the original reference.","damagePercent"=>"Scales each weapon's own base damage. 100% is unchanged; 150% adds 50%. Individual damage bounds take priority.",
        "baseAttackAp"=>"Base AP shown on the item. The actual attack cost still uses Dexterity for eligible weapons, feats and the native minimum AP.",
        "criticalChance"=>"Base critical hit chance before character bonuses.",
        "criticalDamageBonus"=>"Extra critical hit damage. 100% means double damage.",
        "precisionBonus"=>"Base accuracy modifier. Negative values reduce accuracy.",
        "optimalRangeTiles"=>"Sets the distance before accuracy drops, in tiles. Capped at maximum range.",
        "maximumRangeTiles"=>"Sets the maximum targeting distance in tiles. Vision and line of sight still apply.",
        "optimalRangePercent"=>"Legacy multiplier. A tile override in this section takes priority.",
        "maximumRangePercent"=>"Legacy multiplier. A tile override in this section takes priority.",
        "burstPrecision"=>"Reduces or increases the accuracy penalty during burst fire. Applies only to supported burst attacks.",
        "extraBurstRounds"=>"Sets the weapon's extra rounds in a burst, not the total number of shots. Does not unlock burst fire or grant feats.",
        "reloadCostPercent"=>"Scales the AP cost to reload. 100% is unchanged.",
        "batteryCapacityPercent"=>"Scales the weapon's maximum energy, including weapons you already own. 200% doubles the shots per full charge. Combines with the plasma core setting on the Gameplay page.",
        "buyPricePercent"=>"Makes merchant goods cheaper or more expensive for you. 75% means you pay 25% less. Mercantile bonuses still apply.",
        "sellPricePercent"=>"Changes the value merchants offer for your items. 125% means you receive 25% more. Currency face values stay unchanged.",
        "restockIntervalPercent"=>"Scales the time until future restocks. Existing timers are unchanged.",
        "merchantCurrencyPercent"=>"Changes how much accepted currency merchants receive in new shipments. 200% doubles the amount; current cash is unaffected.",
        "merchantDemandPercent"=>"Changes how many items of each category a merchant will buy after a restock. 150% turns a limit of four into six. Unlimited demand stays unlimited.",
        "currencyPercent"=>"Changes charons and SGS credits in newly generated containers. 200% turns 50 coins into 100. It does not create new loot drops.",
        "ammoPercent"=>"Changes supported standard ammunition and ordinary bolts in new containers. 150% turns 20 bullets into 30. Special ammunition is excluded.",
        "consumablePercent"=>"Changes quantities of health hypos, bandages, antidotes and canned meat. Does not change the chance of finding them.",
        "skillRequirementPercent"=>"Changes required Mechanics, Electronics, Chemistry, Biology and Tailoring. At 50%, a requirement of 49 becomes 25.",
        "firearmQualityEffectPercent"=>"Changes how much component quality contributes to crafted firearm stats such as damage and durability. Does not alter the component itself or existing weapons.",
        "consumableMaterialPercent"=>"Changes multi-unit ingredients for ammo and medicine. At 50%, ten vials become five; single-unit ingredients and output counts are unchanged.",
        "ripperDexterity"=>"Minimum base Dexterity needed to learn Ripper. Original requirement: 10.",
        "ripperWill"=>"Minimum base Will needed to learn Ripper. Original requirement: 5.",
        "ripperSkill"=>"Minimum base Melee OR Throwing skill needed to learn Ripper. Original requirement: 50. Either skill can qualify.",
        "shieldArmStrength"=>"Minimum base Strength needed to learn Shield Arm. Original requirement: 8.",
        "expertiseDamageCap"=>"Maximum extra mechanical damage Expertise adds to a normal noncritical hit, before specialization. Original cap: 20; character level still limits the bonus.",
        _=>f.Detail
    };
    internal static string Intro(PanelSpec p)=>p.Id switch
    {
        "firearms"=>"Balance pistols, submachine guns, assault rifles and sniper rifles. Changes affect both you and enemies using matching weapons.",
        "melee"=>"Balance knives, blunt weapons, combat gloves, spears and swords. Changes affect matching weapons for both you and enemies; unarmed attacks are unchanged.",
        "economy"=>"Adjust how expensive items are, how often stores restock and how much merchants can buy. Existing inventory and past trades are not undone.",
        "loot"=>"Change quantities found in new loot containers, without changing drop chances, enemy loot, quest items or existing containers.",
        "crafting"=>"Adjust crafting requirements and the effectiveness of firearm components. Existing items are not rewritten; newly crafted items keep their stats.",
        "feats"=>"Adjust specific feat requirements and bonuses. Learning requirements remain in effect; no feats are granted or removed automatically.",_=>p.Hint
    };
}
