using System.Text.Json;
using System.Globalization;
using UnderrailBalance.Plugin;

namespace UnderrailBalance.Editor;

internal sealed record WeaponReference(string name,string id,string visual,string model,string subtype,string damage,int ap,double crit,double critBonus,double precision,double range,double maxRange,double burst,int rounds,double reload,string tooltip=null,int? value=null,double? weight=null,int? durability=null,int? battery=null)
{
    internal string Selector=>model=="additional"?CraftedSelector.Key(subtype,visual):model!=null?"variant:"+model+"@"+subtype:NamedSelector.Key(id,visual);
    internal bool Crafted=>model!=null;
    internal bool SingleDamage=>System.Text.RegularExpressions.Regex.IsMatch(damage??"", @"^\d+-\d+ [^|]+$");
    internal int DamageBound(bool upper)
    {
        var match=System.Text.RegularExpressions.Regex.Match(damage??"", @"^(\d+)-(\d+) [^|]+$");
        return match.Success?int.Parse(match.Groups[upper?2:1].Value,CultureInfo.InvariantCulture):0;
    }
    internal string OriginalSummary()
    {
        var lines=new List<string>();
        if(!string.IsNullOrWhiteSpace(tooltip))lines.Add(tooltip);
        else
        {
            lines.Add("Damage: "+damage+" | Base attack: "+ap+" AP");
            lines.Add("Range: "+maxRange.ToString("0.##",CultureInfo.InvariantCulture)+" (optimal "+range.ToString("0.##",CultureInfo.InvariantCulture)+")");
            lines.Add("Critical chance: "+Percent(crit)+" | Critical bonus: "+Percent(critBonus));
        }
        var details=new List<string>();
        if(value.HasValue)details.Add("Base item value: "+value);
        if(weight.HasValue)details.Add("Weight: "+weight.Value.ToString("0.##",CultureInfo.InvariantCulture));
        if(durability.HasValue&&durability.Value>0)details.Add("Maximum durability: "+durability);
        if(battery.HasValue&&battery.Value>0)details.Add("Maximum energy: "+battery);
        if(details.Count>0)lines.Add(string.Join(" | ",details));
        return string.Join(Environment.NewLine+Environment.NewLine,lines);
    }
    internal string Value(Field f)=>f.Key switch
    {
        "damageMin"=>DamageBound(false).ToString(CultureInfo.InvariantCulture),
        "damageMax"=>DamageBound(true).ToString(CultureInfo.InvariantCulture),
        "damagePercent"=>damage,
        "baseAttackAp"=>ap+" AP",
        "criticalChance"=>Percent(crit),
        "criticalDamageBonus"=>Percent(critBonus),
        "precisionBonus"=>Percent(precision),
        "optimalRangeTiles" or "optimalRangePercent"=>range.ToString("0.##",CultureInfo.InvariantCulture)+" tiles (max "+maxRange.ToString("0.##",CultureInfo.InvariantCulture)+")",
        "maximumRangeTiles" or "maximumRangePercent"=>maxRange.ToString("0.##",CultureInfo.InvariantCulture)+" tiles",
        "burstPrecision"=>Percent(burst),
        "extraBurstRounds"=>rounds.ToString(CultureInfo.InvariantCulture)+" rounds",
        "reloadCostPercent"=>Percent(reload),
        "batteryCapacityPercent"=>battery.HasValue?battery+" energy":"",
        _=>""
    };
    internal int Initial(Field f)=>Math.Clamp(f.Key switch
    {
        "damageMin"=>DamageBound(false),"damageMax"=>DamageBound(true),"baseAttackAp"=>ap,"criticalChance"=>(int)Math.Round(crit*100),"criticalDamageBonus"=>(int)Math.Round(critBonus*100),
        "precisionBonus"=>(int)Math.Round(precision*100),"burstPrecision"=>(int)Math.Round(burst*100),"extraBurstRounds"=>rounds,_=>100
    },f.Min,f.Max);
    private static string Percent(double value)=>(value*100).ToString("0.##",CultureInfo.InvariantCulture)+"%";
}
internal static class WeaponReferences
{
    private static Dictionary<string,WeaponReference> rows=new(StringComparer.Ordinal);
    internal static WeaponReference Find(string section)=>rows.GetValueOrDefault(section);
    internal static string[] Selectors(string id)=>rows.Values.Where(r=>(!r.Crafted||r.model=="additional")&&Supported(id,r.subtype)).OrderBy(r=>r.name,StringComparer.OrdinalIgnoreCase).Select(r=>r.Selector).ToArray();
    private static bool Supported(string id,string subtype)=>id=="firearms"?
        FirearmRules.Families.Values.Any(a=>a.Contains(subtype)):
        id=="melee"&&MeleeRules.Families.Values.Any(a=>a.Contains(subtype));
    internal static void Load(byte[] bytes)
    {
        var next=new Dictionary<string,WeaponReference>(StringComparer.Ordinal);
        if(bytes!=null)
        {
            using var doc=JsonDocument.Parse(bytes);
            var root=doc.RootElement;
            if(!root.GetProperty("ok").GetBoolean()||root.GetProperty("suite").GetString()!="catalog"||
                !string.Equals(root.GetProperty("build").GetString(),ProfileStore.SupportedHash,StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Weapon reference belongs to a different game build.");
            foreach(var r in root.GetProperty("results").EnumerateArray())
            {
                var row=r.Deserialize<WeaponReference>();
                if(row==null||(!Supported("firearms",row.subtype)&&!Supported("melee",row.subtype)))continue;
                if(row.Selector==null || (row.model=="additional"?!CraftedSelector.Valid(row.Selector):row.Crafted?!FirearmRules.Variants().Contains(row.Selector):!NamedSelector.Valid(row.Selector)))continue;
                if(row.model=="additional" && next.ContainsKey(row.Selector))continue;
                if(string.IsNullOrWhiteSpace(row.name)||row.name.Length>200||!next.TryAdd(row.Selector,row))
                    throw new InvalidDataException("Ambiguous weapon reference.");
            }
        }
        rows=next;
    }
}
