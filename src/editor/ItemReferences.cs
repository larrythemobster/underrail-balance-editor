using System.Globalization;
using System.Text.Json;
using UnderrailBalance.Plugin;

namespace UnderrailBalance.Editor;

internal sealed record ItemReference(string key,string group,string name,double weight,int value,double? baseValue,int stackLimit,int? durability,int energy,bool tradeEditable=false,ArmorReference armor=null)
{
    internal IEnumerable<DirectField> ArmorFields()
    {
        if(armor==null)yield break;
        if(armor.penalty>=0&&armor.penalty<=1)
            yield return new(new Field("item."+key+".armorPenalty","Armor penalty",0,100,"Base penalty before character bonuses and total armor penalty limits."),(int)Math.Round(armor.penalty*100),(armor.penalty*100).ToString("0.##")+"%","%");
        foreach(var r in armor.resistances)
        {
            string resistanceKey="item."+key+".resistance"+r.type,thresholdKey="item."+key+".threshold"+r.type;
            if(ItemSettings.ArmorKey(resistanceKey,out _,out _,out _)&&r.resistance>=0&&r.resistance<=1)
                yield return new(new Field(resistanceKey,r.type+" resistance",0,100,"Percentage damage resistance before native condition and other modifiers."),(int)Math.Round(r.resistance*100),(r.resistance*100).ToString("0.##")+"%","%");
            if(ItemSettings.ArmorKey(thresholdKey,out _,out _,out _)&&r.threshold>=0&&r.threshold<=500)
                yield return new(new Field(thresholdKey,r.type+" threshold",0,500,"Flat damage threshold before native condition and other modifiers."),r.threshold,r.threshold.ToString(),"");
        }
    }
    internal string Category => group switch
    {
        "ammo"=>"Ammunition", "armor"=>"Armor", "components"=>"Crafting components", "consumables"=>"Consumables",
        "devices"=>"Devices", "expendables"=>"Supplies", "grenades"=>"Grenades", "luxury"=>"Valuables",
        "traps"=>"Traps", "vehicleparts"=>"Vehicle parts", "weapons"=>"Weapons", _=>"Other items"
    };
    internal bool PriceEditable=>tradeEditable&&(baseValue??value)>=0&&(baseValue??value)<=ItemSettings.MaximumPrice;
    internal string PriceKey=>"item."+key+ItemSettings.PriceSuffix;
    internal DirectField PriceField=>new(new Field(PriceKey,"Base item value",0,ItemSettings.MaximumPrice,baseValue.HasValue?"Changes the value used in trade. Condition and merchant modifiers still apply.":group=="components"?"Base trade value at zero quality. Native component quality bonuses and merchant modifiers still apply.":"Replaces the calculated base trade value. Condition and merchant modifiers still apply."),(int)Math.Round(baseValue??value),(baseValue??value).ToString("0.##",CultureInfo.CurrentCulture),"");
    internal string WeightKey => "item."+key+ItemSettings.WeightSuffix;
    internal DirectField WeightField => new(new Field(WeightKey,"Weight per item",0,ItemSettings.MaximumWeight,
        "Changes the weight you carry and the weight shown on the item."),
        (int)Math.Round(weight*100),weight.ToString("0.00",CultureInfo.CurrentCulture),"",2);
}

internal sealed record ArmorReference(double penalty,ArmorResistance[] resistances);
internal sealed record ArmorResistance(string type,int threshold,double resistance);
internal static class ItemReferences
{
    internal const string FileName="underrailbalance.item-catalog.json";
    internal static ItemReference[] Items {get;private set;}=[];

    internal static void Load(byte[] bytes)
    {
        Items=[];
        if(bytes==null)return;
        using var catalog=JsonDocument.Parse(bytes,new JsonDocumentOptions{MaxDepth=8});
        var root=catalog.RootElement;
        if(!root.TryGetProperty("build",out var build)||!string.Equals(build.GetString(),ProfileStore.SupportedHash,StringComparison.OrdinalIgnoreCase)||
            !root.TryGetProperty("ok",out var ok)||ok.ValueKind!=JsonValueKind.True)
            throw new InvalidDataException("The item list does not match this game version.");
        var items=root.GetProperty("results").Deserialize<ItemReference[]>();
        var keys=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if(items==null||items.Length==0||items.Any(i=>i==null||!ItemSettings.IsLibraryPath(i.key)||!keys.Add(i.key)||
            !ItemSettings.Groups.Contains(i.group)||!i.key.StartsWith(i.group+"\\",StringComparison.OrdinalIgnoreCase)||string.IsNullOrWhiteSpace(i.name)||
            (i.armor!=null&&(i.group!="armor"||!double.IsFinite(i.armor.penalty)||i.armor.resistances==null||i.armor.resistances.Any(r=>r==null||!double.IsFinite(r.resistance)||string.IsNullOrEmpty(r.type))||i.armor.resistances.Select(r=>r.type).Distinct().Count()!=i.armor.resistances.Length))||!double.IsFinite(i.weight)||i.weight<0||i.weight>ItemSettings.MaximumWeight*.01||i.stackLimit<1||i.value<0||i.durability<0||i.energy<0))
            throw new InvalidDataException("The item list contains an invalid entry.");
        Items=items.OrderBy(i=>i.name,StringComparer.CurrentCultureIgnoreCase).ToArray();
    }
}
