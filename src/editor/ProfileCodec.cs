using System.Globalization;
using System.Text;
using UnderrailBalance.Plugin;

namespace UnderrailBalance.Editor;

internal record Field(string Key,string Label,int Min,int Max,string Detail);
internal record PanelSpec(string Id,string Title,string Hint,string[] BaseSelectors,Field[] Fields,Action<Stream> Validate)
{
    internal string FileName => "underrailbalance."+Id+".cfg";
    internal bool Sectioned => BaseSelectors.Length>0;
    internal string[] Selectors=>BaseSelectors.Concat(Id=="firearms"?FirearmRules.Variants():Array.Empty<string>()).Concat(WeaponReferences.Selectors(Id)).ToArray();
}
internal static class Catalog
{
    private static Field F(string key,string label,int min,int max,string detail)=>new(key,label,min,max,detail);
    private static Field[] Combat()=>[
        F("damageMin","Minimum damage",0,1000,"Absolute lower bound for a single damage type."),
        F("damageMax","Maximum damage",0,1000,"Absolute upper bound for a single damage type."),
        F("damagePercent","Damage %",25,300,"Native damage multiplier; 100 = unchanged."),
        F("baseAttackAp","Base AP",1,50,"Base target before character modifiers. Recognized crafted firearms retain attachment adjustments.")];
    private static string[] Selectors(Dictionary<string,string[]> groups)=>groups.SelectMany(g=>new[]{"category:"+g.Key}.Concat(g.Value.Select(s=>"subtype:"+s))).ToArray();
    internal static readonly PanelSpec[] Panels=[
        new("firearms","Firearms","Blank = inherit from category/subtype, or use vanilla. Model overrides apply to crafted models. Both player and NPC weapons use these rules.",
            Selectors(FirearmRules.Families)
            .Concat(new[]{"Hawker","Hammerer","Neo Luger","Falchion","Jaguar","Steel Cat","Jackrabbit","Impala","Marauder","Huszar","Hornet","Chimera","Corsair","Harbinger","Reaper","Spearhead"}.Select(x=>"model:"+x)).ToArray(),
            Combat().Concat(new[]{
                F("criticalChance","Crit chance %",0,100,"Base target; recognized crafted firearms retain attachment differences from their reference."),
                F("criticalDamageBonus","Crit bonus %",0,500,"Base target; recognized crafted firearms retain attachment differences from their reference."),
                F("precisionBonus","Precision %",-100,100,"Base target; recognized crafted firearms retain attachment differences (sniper reference includes standard scope)."),
                F("optimalRangeTiles","Effective shooting range",1,100,"Distance in tiles."),
                F("maximumRangeTiles","Maximum shooting range",1,100,"Distance in tiles."),
                F("optimalRangePercent","Legacy effective range %",25,300,"Existing percentage override."),
                F("maximumRangePercent","Legacy maximum range %",25,300,"Existing percentage override."),
                F("burstPrecision","Burst precision %",-100,100,"Base target; recognized crafted firearms retain attachment differences."),
                F("extraBurstRounds","Extra burst rounds",0,10,"Extra rounds, on supported burst attacks."),
                F("reloadCostPercent","Reload cost %",25,300,"Multiplier; 100 = unchanged."),
                F("batteryCapacityPercent","Battery capacity %",25,500,"Energy weapons only; multiplier on maximum energy, 100 = unchanged.")}).ToArray(),s=>FirearmRules.Read(s)),
        new("melee","Melee","Blank = inherited or vanilla. Changes affect matching player and NPC weapons. Unarmed is excluded.",Selectors(MeleeRules.Families),Combat(),s=>MeleeRules.Read(s)),
        new("economy","Merchants","100% = vanilla. Newly generated stock and demand are not retroactively reverted.",
            [],[F("buyPricePercent","Buy price %",25,300,"Price paid by the player."),F("sellPricePercent","Sell price %",25,300,"Price received by the player."),F("restockIntervalPercent","Restock interval %",25,300,"50 = half the vanilla interval."),F("merchantCurrencyPercent","Merchant currency %",25,int.MaxValue,"Newly generated accepted currency. No artificial maximum; native integer limits apply."),F("merchantDemandPercent","Merchant demand %",25,1000,"New finite purchase limits.")],s=>EconomySettings.Read(s)),
        new("loot","Container loot","Only supported common stackable items in newly generated non-character containers. No enemy drops or spawn chance changes.",
            [],[F("currencyPercent","Currency %",25,300,"Charons and SGS credits."),F("ammoPercent","Standard ammo %",25,300,"Supported standard ammo and bolts."),F("consumablePercent","Consumables %",25,300,"Health hypo, bandage, antidote and canned meat.")],s=>LootSettings.Read(s)),
        new("crafting","Crafting","Character-driven recipes. Crafted output stats persist; existing components are not modified.",
            [],[F("skillRequirementPercent","Skill requirements %",25,200,"Mechanics, Electronics, Chemistry, Biology and Tailoring."),F("firearmQualityEffectPercent","Firearm quality effect %",25,200,"Component contribution, not final damage."),F("consumableMaterialPercent","Consumable material %",25,200,"Multi-unit ammunition and medicine ingredients."),F("pistolEnhancementSlots","Pistol enhancement slots",2,5,"Original 2. Extra slots accept distinct native-compatible pistol enhancements. Existing crafted weapons remain unchanged."),F("rifleEnhancementSlots","SMG / rifle enhancement slots",2,5,"Original 2. Applies to SMGs, assault rifles and sniper rifles; native compatibility remains."),F("crossbowEnhancementSlots","Crossbow enhancement slots",2,5,"Original 2. Enable expanded sight compatibility for separate scope, reflex sight, laser sight, string and reloader slots. Only one reloader and one conventional scope."),F("shotgunEnhancementSlots","Shotgun enhancement slots",1,5,"Original 1. Regular and combat shotguns. Distinct compatible enhancements only; enable expanded sight compatibility for laser and reflex sights."),F("energyPistolEnhancementSlots","Energy pistol enhancement slots",2,5,"Original 2. Supports distinct energy pistol enhancements; expanded sight compatibility enables laser, reflex and rapid reloader."),F("metalArmorEnhancementSlots","Metal armor enhancement slots",3,5,"Original 3. Extra metal armor enhancements use native component effects.")],s=>CraftingSettings.Read(s)),
        new("feats","Feats","Only mapped feats. Blank = vanilla. Does not grant or remove learned feats.",
            [],[F("ripperDexterity","Ripper: Dexterity",3,18,"Vanilla 10."),F("ripperWill","Ripper: Will",3,18,"Vanilla 5."),F("ripperSkill","Ripper: Melee or Throwing",0,160,"Vanilla 50."),F("shieldArmStrength","Shield Arm: Strength",3,18,"Vanilla 8."),F("expertiseDamageCap","Expertise: damage cap",0,40,"Vanilla 20; level cap and specialization remain.")],s=>FeatSettings.Read(s)),
        new("progression","Character Progression","",[],
            ProgressionSettings.Creation.Concat(ProgressionSettings.Leveling).Concat(ProgressionSettings.Limits).Concat(ProgressionSettings.Effects).Concat(ProgressionSettings.SkillEffects)
                .Select(r=>F(r.Key,r.Label,r.Min,r.Max,r.Detail)).ToArray(),s=>ProgressionSettings.Read(s)),
        new("items","Items","",[],[],s=>ItemSettings.Read(s)),
        new("gameplay","Taser & gameplay","",[],FishingSettings.Rules.Select(r=>F(r.Key,r.Label,r.Min,r.Max,r.Detail)).ToArray(),s=>FishingSettings.Read(s)),
        new("psi","Psionics","",[],[],s=>PsiRules.Read(s)),
        new("zones","Zone Management","",[],[],s=>ZoneSettings.Read(s))
    ];
}
internal static class ProfileCodec
{
    private static bool Direct(PanelSpec spec,string key,out int min,out int max)
    {
        if(spec.Id=="zones"){min=0;max=ZoneSettings.Levels.Length-1;return ZoneSettings.IsKey(key);}
        if(spec.Id=="economy")return EconomySettings.Direct(key,out min,out max);
        if(spec.Id=="psi")return PsiRules.Field(key,out _,out _,out min,out max);
        if(spec.Id=="crafting")return DirectRules.Recipe(key,out min,out max);
        if(spec.Id=="feats")return DirectRules.Feat(key,out min,out max);
        if(spec.Id=="loot"){min=1;max=LootSettings.Limit;return LootSettings.IsBound(key);}
        if(spec.Id=="items")
        {
            min=0;max=ItemSettings.MaximumWeight;
            if(ItemSettings.PriceKey(key,out _)){max=ItemSettings.MaximumPrice;return true;}
            if(ItemSettings.ArmorKey(key,out _,out _,out int armorMax)){max=armorMax;return true;}
            if(ItemSettings.GeneratedArmorKey(key,out int generatedMax)){max=generatedMax;return true;}
            return ItemSettings.WeightKey(key,out _);
        }
        min=max=0;return false;
    }
    internal static Dictionary<(string Section,string Key),string> Decode(PanelSpec spec,byte[] bytes)
    {
        using(var stream=new MemoryStream(bytes))spec.Validate(stream);
        var values=new Dictionary<(string,string),string>();
        string section="";
        using var reader=new StreamReader(new MemoryStream(bytes));
        while(reader.ReadLine() is string raw)
        {
            var line=raw.Trim();
            if(line.Length==0 || line.StartsWith('#') || line=="schemaVersion=1")continue;
            if(line.StartsWith('[')){section=line[1..^1];continue;}
            int pos=line.IndexOf('=');
            string key=line[..pos].Trim(),value=line[(pos+1)..].Trim();
            if((!spec.Fields.Any(f=>f.Key==key)&&!Direct(spec,key,out _,out _)) || (spec.Sectioned&&!spec.Selectors.Contains(section)))
                throw new InvalidDataException("Editor cannot represent "+section+"/"+key);
            values.Add((section,key),value);
        }
        return values;
    }
    internal static byte[] Encode(PanelSpec spec,Dictionary<(string Section,string Key),string> values)
    {
        var sb=new StringBuilder("schemaVersion=1\r\n");
        var remaining=new HashSet<(string,string)>(values.Keys);
        foreach(var section in spec.Sectioned?spec.Selectors:new[]{""})
        {
            var rows=new List<string>();
            foreach(var f in spec.Fields)
            {
                if(!values.TryGetValue((section,f.Key),out var text))continue;
                remaining.Remove((section,f.Key));
                if(string.IsNullOrWhiteSpace(text))continue;
                if(f.Key is "optimalRangeTiles" or "maximumRangeTiles")
                {
                    if(!decimal.TryParse(text.Trim(),NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var tiles)||tiles<f.Min||tiles>f.Max||decimal.Round(tiles,2)!=tiles)throw new InvalidDataException("Invalid tile range: "+text);
                    rows.Add(f.Key+"="+tiles.ToString(CultureInfo.InvariantCulture));continue;
                }
                if(!int.TryParse(text.Trim(),NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out var n)||n<f.Min||n>f.Max)
                    throw new InvalidDataException(spec.Title+" / "+section+" / "+f.Label+": enter "+f.Min+" to "+f.Max+", or leave blank.");
                rows.Add(f.Key+"="+n.ToString(CultureInfo.InvariantCulture));
            }
            if(rows.Count==0)continue;
            if(spec.Sectioned)sb.AppendLine("["+section+"]");
            foreach(var row in rows)sb.AppendLine(row);
        }
        foreach(var key in remaining.OrderBy(k=>k.Item2,StringComparer.Ordinal))
        {
            if(key.Item1!=""||!Direct(spec,key.Item2,out int min,out int max))throw new InvalidDataException("Unknown profile fields.");
            var text=values[key];
            if(string.IsNullOrWhiteSpace(text))continue;
            if(!int.TryParse(text,NumberStyles.None,CultureInfo.InvariantCulture,out var n)||n<min||n>max)throw new InvalidDataException("Invalid direct value: "+key.Item2);
            sb.AppendLine(key.Item2+"="+n.ToString(CultureInfo.InvariantCulture));
        }
        var bytes=Encoding.UTF8.GetBytes(sb.ToString());
        using(var stream=new MemoryStream(bytes))spec.Validate(stream);
        return bytes;
    }
}
