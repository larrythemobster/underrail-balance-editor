using System.Text.Json;
using System.Text.RegularExpressions;
using UnderrailBalance.Plugin;

namespace UnderrailBalance.Editor;

internal sealed record FeatRequirement(int index,string text,string kind,int? value);
internal sealed record FeatReference(string id,string name,string description,bool editable,bool purchasable,bool enabled,bool veteran,string dlc,int level,FeatRequirement[] requirements,string[] parameters);
internal sealed record IngredientReference(string key,string label,int count,bool optional);
internal sealed record RecipeOutput(string name,int count);
internal sealed record RecipeSample(int quality,Dictionary<string,int> requirements,int output,RecipeOutput[] outputs=null,string[] components=null);
internal sealed record RecipeReference(string id,string name,string category,int batch,int maxBatches,bool disassemble,string description,IngredientReference[] ingredients,RecipeSample[] samples);
internal sealed record DirectField(Field Field,int Original,string Reference,string Unit,int Decimals=0,bool ShowOriginalValue=true);
internal static class BalanceReferences
{
    internal static FeatReference[] Feats {get;private set;}=[];
    internal static RecipeReference[] Recipes {get;private set;}=[];
    internal static void Load(byte[] bytes)
    {
        Feats=[];Recipes=[];
        if(bytes==null)return;
        using var doc=JsonDocument.Parse(bytes);
        var root=doc.RootElement;
        if(!root.GetProperty("ok").GetBoolean()||root.GetProperty("suite").GetString()!="balance-catalog"||
           !string.Equals(root.GetProperty("build").GetString(),ProfileStore.SupportedHash,StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Balance reference belongs to a different game build.");
        var feats=root.GetProperty("feats").Deserialize<FeatReference[]>();
        var recipes=root.GetProperty("recipes").Deserialize<RecipeReference[]>();
        if(feats==null||recipes==null||feats.Length>1000||recipes.Length>1000||
            feats.Select(f=>f.id).Distinct().Count()!=feats.Length||recipes.Select(r=>r.id).Distinct().Count()!=recipes.Length)
            throw new InvalidDataException("Ambiguous balance reference.");
        Feats=feats.OrderBy(f=>f.name,StringComparer.OrdinalIgnoreCase).ToArray();
        Recipes=recipes.OrderBy(r=>r.name,StringComparer.OrdinalIgnoreCase).ToArray();
    }
    // The supported game's native numeric minimum-level formulas use its original
    // allocation constants. Nonnumeric prerequisites may impose additional limits.
    internal static int NumericRequirementLevel(FeatReference feat,Dictionary<(string Section,string Key),string> values)
    {
        int level=1;
        foreach(var r in feat.requirements)
        {
            if(r.value==null||r.kind is not ("ability" or "skill"))continue;
            string key="feat."+feat.id+"."+r.kind+"."+r.index;
            int value=values.TryGetValue(("",key),out var raw)&&int.TryParse(raw,out int n)?n:r.value.Value;
            level=Math.Max(level,r.kind=="ability"?(value-10)*4:(value-10)/5);
        }
        return level;
    }
    internal static IEnumerable<DirectField> Fields(FeatReference f)
    {
        if(f.enabled&&f.purchasable&&f.editable)
            foreach(var r in f.requirements)
            {
                if(!r.value.HasValue||r.kind==null)continue;
                string key="feat."+f.id+"."+r.kind+"."+r.index;
                if(!DirectRules.Feat(key,out int min,out int max)||r.value.Value<min||r.value.Value>max)continue;
                string name=Regex.Replace(r.text,@"\s+\d+$","")+" requirement";
                yield return new(new Field(key,name,min,max,"The game recalculates the derived minimum level. Other prerequisites still apply."),r.value.Value,r.text,"points");
            }
        foreach(var rule in FeatEffects.Rules.Where(r=>r.Feat==f.id))yield return new(new Field(rule.Key,rule.Label,rule.Min,rule.Max,rule.Detail),rule.Original,FeatEffects.WeaponToggle(rule)?(rule.Original==1?"Yes":"No"):(rule.Original+" "+rule.Unit).Trim(),rule.Unit);
        if(f.id=="b6t")yield return new(new Field("expertiseDamageCap","Maximum bonus damage",0,40,"Additional damage on noncritical hits, still limited by character level."),20,"20 damage","damage");
    }
    internal static string IngredientName(RecipeReference r,IngredientReference i)
    {
        if(i.key.StartsWith("enhancement",StringComparison.OrdinalIgnoreCase))return "Attachment"+(i.key.EndsWith("1")?" 1":i.key.EndsWith("2")?" 2":"");
        if(i.key=="primaryScraps")return "Primary scraps";
        if(i.key=="secondaryScraps")return "Additional scraps";
        return i.label;
    }
    private static bool Consumable(RecipeReference r)=>r.category is "Ammo" or "Medicine" or "Grenades" or "Traps";
    internal static IEnumerable<DirectField> Fields(RecipeReference r)
    {
        foreach(var ingredient in r.ingredients)
        {
            bool consumable=Consumable(r);
            if(!consumable&&(!DirectRules.EquipmentCost(r.id,ingredient.key)||ingredient.count<=1))continue;
            string key="recipe."+r.id+".ingredient."+ingredient.key;
            if(!DirectRules.Recipe(key,out int min,out int max)||ingredient.count<min||ingredient.count>max)continue;
            yield return new(new Field(key,IngredientName(r,ingredient),min,consumable?max:ingredient.count,"Number consumed per batch. The component is still needed."),ingredient.count,ingredient.count.ToString(),"items");
        }
        if(Consumable(r)&&r.samples.Length>0&&r.samples.All(s=>s.outputs?.Length==1))
        {
            var example=r.samples[0];
            string key="recipe."+r.id+".output.quantity";
            if(DirectRules.Recipe(key,out int min,out int max)&&example.output>=min&&example.output<=max)
                yield return new(new Field(key,"Output per batch",min,max,"Sets the actual number of items produced by a successful batch. Ingredient costs stay separate."),example.output,example.output.ToString(),"items");
        }
        foreach(var skill in r.samples.SelectMany(s=>s.requirements.Keys).Distinct())
        {
            string key="recipe."+r.id+".skill."+skill;
            if(!DirectRules.Recipe(key,out int min,out int max))continue;
            var samples=r.samples.Where(s=>s.requirements.ContainsKey(skill)).ToArray();
            var basis=samples.FirstOrDefault(s=>s.quality==40)??samples[0];
            int original=basis.requirements[skill];
            if(original>max||original<min)continue;
            var examples=samples.Length>1?string.Join(" / ",samples.Select(s=>s.requirements[skill])):original.ToString();
            yield return new(new Field(key,skill+" requirement",min,max,"Sets a fixed requirement when this skill is needed."),original,examples,"points");
        }
    }
}
