using System.Text.Json;
using UnderrailBalance.Plugin;
namespace UnderrailBalance.Editor;
internal sealed record MerchantReference(string id,int? restock)
{
    internal string Name
    {
        get
        {
            var parts=id.Split('/');string raw=parts.Last();string[] prefix=raw.Split('_',2);
            var names=new Dictionary<string,string>{{"bigbret","Big Bret"},{"oldjonas","Old Jonas"},{"jackquicksilver","Jack Quicksilver"},{"lucasarmory","Lucas (Armory)"},{"hangingrat","Hanging Rat"},{"lostvaulttrader","Lost Vault Trader"},{"cc_coretechquartermaster","Coretech Quartermaster"},{"cc_jkkquartermaster","JKK Quartermaster"},{"cc_praetorianquartermaster","Praetorian Quartermaster"},{"cc_dirtytom","Dirty Tom"}};
            if(names.TryGetValue(raw,out var name))return name;
            var area=new Dictionary<string,string>{{"cc","Core City"},{"jy","Junkyard"},{"sgs","South Gate Station"},{"rc","Rail Crossing"},{"fo","Foundry"},{"pb","Protectorate"},{"wa","Oculus"},{"tch","Tchort"},{"fd","Free Drones"}};
            var label=System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase((prefix.Length==2&&area.ContainsKey(prefix[0])?prefix[1]:raw).Replace('_',' '));
            if(parts.Contains("travelingmerchants"))return "Traveling merchant - "+label;
            return prefix.Length==2&&area.TryGetValue(prefix[0],out var region)?label+" ("+region+")":label;
        }
    }
    internal IEnumerable<DirectField> Fields()
    {
        foreach(var pair in new[]{("buy","Purchase prices","Price paid by the player, relative to the normal quote."),("sell","Sale prices","Price received by the player, relative to the normal quote."),("currency","Currency stock","Newly generated accepted currency. No artificial maximum; native purchasing-power modifiers and integer limits apply."),("demand","Purchase limits","New finite purchase limits. Zero and unlimited categories remain unchanged.")})
        {
            var key="merchant."+id+"."+pair.Item1;
            if(!EconomySettings.Direct(key,out int min,out int max))throw new InvalidDataException("Invalid merchant key.");
            yield return new(new Field(key,pair.Item2,min,max,pair.Item3+" Overrides the global modifier for this store."),100,"100% of native value","%");
        }
        if(restock is int minutes&&minutes>0&&minutes<=1440)
            yield return new(new Field("merchant."+id+".restock","Restock interval",1,1440,"Game minutes between newly scheduled restocks. Existing deadlines are unchanged."),minutes,minutes+" min","min");
    }
}
internal static class MerchantReferences
{
    internal static MerchantReference[] Stores{get;private set;}=[];
    internal static void Load(byte[] bytes)
    {
        Stores=[];if(bytes==null)return;
        using var doc=JsonDocument.Parse(bytes);var root=doc.RootElement;
        if(!root.GetProperty("ok").GetBoolean()||!string.Equals(root.GetProperty("build").GetString(),ProfileStore.SupportedHash,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("The merchant list belongs to another game version.");
        var rows=root.GetProperty("results").Deserialize<MerchantReference[]>();
        if(rows==null||rows.Length==0||rows.Select(r=>r.id).Distinct().Count()!=rows.Length||rows.Any(r=>!EconomySettings.Direct("merchant."+r.id+".buy",out _,out _)))throw new InvalidDataException("Invalid merchant list.");
        Stores=rows.OrderBy(r=>r.Name,StringComparer.OrdinalIgnoreCase).ThenBy(r=>r.id,StringComparer.Ordinal).ToArray();
    }
}
