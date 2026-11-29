using System.Text.Json;
using UnderrailBalance.Plugin;
namespace UnderrailBalance.Editor;
internal sealed record PsiReference(string id,string name,string school,bool aura)
{
    internal string SchoolName=>school switch{"ThoughtControl"=>"Thought Control","TemporalManipulation"=>"Temporal Manipulation",_=>school};
    internal IEnumerable<DirectField> Fields()
    {
        var rule=PsiRules.Rules.Single(r=>r.Id==id);
        foreach(var field in new[]{"ap","cost","cooldown"})
        {
            string key="psi."+id+"."+field;
            if(!PsiRules.Field(key,out _,out _,out int min,out int max))continue;
            int original=rule.Original(field).Value;
            string label=field switch{"ap"=>"Base action points","cost"=>"Base psi cost",_=>"Cooldown"};
            string unit=field switch{"ap"=>"AP","cost"=>"psi",_=>"turns"};
            string detail=field switch{"ap"=>"Action points before character and equipment modifiers.","cost"=>"Psi needed before character and equipment modifiers.",_=>"Ability-specific cooldown. Shared cooldowns and other reductions remain."};
            yield return new(new Field(key,label,min,max,detail),original,original+" "+unit,unit);
        }
        foreach(var range in PsiRules.DamageRanges.Where(r=>r.Id==id))
        {
            foreach(bool upper in new[]{false,true})
            {
                string key="psi."+id+"."+range.Prefix+(upper?"Max":"Min");
                int original=upper?range.High:range.Low;
                double scale=upper?range.HighScale:range.LowScale;
                string label=range.Label+(upper?" maximum":" minimum");
                string detail="Base at zero effective skill. Adds "+scale.ToString("0.##",System.Globalization.CultureInfo.InvariantCulture)+" per effective skill point before other modifiers.";
                yield return new(new Field(key,label,0,500,detail),original,original.ToString(),"");
            }
        }
    }
}
internal static class PsiReferences
{
    internal static PsiReference[] Abilities{get;private set;}=[];
    internal static void Load(byte[] bytes)
    {
        Abilities=[];
        if(bytes==null)return;
        using var doc=JsonDocument.Parse(bytes);
        var root=doc.RootElement;
        if(!root.GetProperty("ok").GetBoolean()||!string.Equals(root.GetProperty("build").GetString(),ProfileStore.SupportedHash,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("The psionics list belongs to another game version.");
        var rows=root.GetProperty("results").Deserialize<PsiReference[]>();
        if(rows==null||rows.Length!=PsiRules.Rules.Length||rows.Select(r=>r.id).Distinct().Count()!=rows.Length||rows.Any(r=>!PsiRules.Rules.Any(rule=>rule.Id==r.id)||string.IsNullOrWhiteSpace(r.name)))throw new InvalidDataException("Incomplete psionics list.");
        Abilities=rows.OrderBy(r=>r.name,StringComparer.OrdinalIgnoreCase).ToArray();
    }
}
