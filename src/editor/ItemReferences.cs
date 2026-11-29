using System.Globalization;
using System.Text.Json;
using UnderrailBalance.Plugin;

namespace UnderrailBalance.Editor;

internal sealed record ItemReference(string key,string group,string name,double weight,int value,double? baseValue,int stackLimit,int? durability,int energy,bool tradeEditable=false)
{
    internal string Category => group switch
    {
        "ammo"=>"Ammunition", "armor"=>"Armor", "components"=>"Crafting components", "consumables"=>"Consumables",
        "devices"=>"Devices", "expendables"=>"Supplies", "grenades"=>"Grenades", "luxury"=>"Valuables",
        "traps"=>"Traps", "vehicleparts"=>"Vehicle parts", "weapons"=>"Weapons", _=>"Other items"
    };
    internal bool PriceEditable=>tradeEditable&&baseValue.HasValue&&baseValue.Value>=0&&baseValue.Value<=ItemSettings.MaximumPrice;
    internal string PriceKey=>"item."+key+ItemSettings.PriceSuffix;
    internal DirectField PriceField=>new(new Field(PriceKey,"Base item value",0,ItemSettings.MaximumPrice,"Changes the value used in trade. Condition and merchant modifiers still apply."),(int)Math.Round(baseValue??value),(baseValue??value).ToString("0.##",CultureInfo.CurrentCulture),"");
    internal string WeightKey => "item."+key+ItemSettings.WeightSuffix;
    internal DirectField WeightField => new(new Field(WeightKey,"Weight per item",0,ItemSettings.MaximumWeight,
        "Changes the weight you carry and the weight shown on the item."),
        (int)Math.Round(weight*100),weight.ToString("0.00",CultureInfo.CurrentCulture),"",2);
}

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
            !double.IsFinite(i.weight)||i.weight<0||i.weight>ItemSettings.MaximumWeight*.01||i.stackLimit<1||i.value<0||i.durability<0||i.energy<0))
            throw new InvalidDataException("The item list contains an invalid entry.");
        Items=items.OrderBy(i=>i.name,StringComparer.CurrentCultureIgnoreCase).ToArray();
    }
}
