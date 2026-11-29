using System.Text.Json;
using System.Text.RegularExpressions;
using UnderrailBalance.Plugin;

namespace UnderrailBalance.Editor;

internal sealed record FeatRequirement(int index,string text,string kind,int? value);
internal sealed record FeatReference(string id,string name,string description,bool editable,bool purchasable,bool enabled,bool veteran,string dlc,int level,FeatRequirement[] requirements,string[] parameters);
internal sealed record IngredientReference(string key,string label,int count,bool optional);
internal sealed record RecipeSample(int quality,Dictionary<string,int> requirements,int output);
internal sealed record RecipeReference(string id,string name,string category,int batch,int maxBatches,bool disassemble,string description,IngredientReference[] ingredients,RecipeSample[] samples);
internal sealed record DirectField(Field Field,int Original,string Reference,string Unit);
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
    internal static IEnumerable<DirectField> Fields(FeatReference f)
    {
        if(f.enabled&&f.purchasable&&f.editable)
            foreach(var r in f.requirements)
            {
                if(!r.value.HasValue||r.kind==null)continue;
                string key="feat."+f.id+"."+r.kind+"."+r.index;
                if(!DirectRules.Feat(key,out int min,out int max)||r.value.Value<min||r.value.Value>max)continue;
                string name=Regex.Replace(r.text,@"\s+\d+$","")+" requirement";
                yield return new(new Field(key,name,min,max,"Changes this prerequisite only. Other feat and level requirements remain in effect."),r.value.Value,r.text,"points");
            }
        if(f.id=="b6t")yield return new(new Field("expertiseDamageCap","Maximum bonus damage",0,40,"Additional damage on noncritical hits, still limited by character level."),20,"20 damage","damage");
    }
    internal static IEnumerable<DirectField> Fields(RecipeReference r)
    {
        foreach(var ingredient in r.ingredients)
        {
            // Initial exact-cost support uses the validated ammunition/medicine recipe path.
            if(r.category!="Ammo"&&r.category!="Medicine")continue;
            string key="recipe."+r.id+".ingredient."+ingredient.key;
            if(!DirectRules.Recipe(key,out int min,out int max)||ingredient.count<min||ingredient.count>max)continue;
            yield return new(new Field(key,ingredient.label+" per batch",min,max,"Changes the number consumed for one batch. The recipe still requires this ingredient."),ingredient.count,ingredient.count+" "+(ingredient.optional?"(optional)":"(required)"),"items");
        }
        foreach(var skill in r.samples.SelectMany(s=>s.requirements.Keys).Distinct())
        {
            string key="recipe."+r.id+".skill."+skill;
            if(!DirectRules.Recipe(key,out int min,out int max))continue;
            var samples=r.samples.Where(s=>s.requirements.ContainsKey(skill)).ToArray();
            var basis=samples.FirstOrDefault(s=>s.quality==40)??samples[0];
            int original=basis.requirements[skill];
            if(original>max||original<min)continue;
            var examples=string.Join("; ",samples.Select(s=>(s.quality==0?"Sample components":"Frame quality "+s.quality)+": "+s.requirements[skill]));
            yield return new(new Field(key,skill+" requirement",min,max,"Sets an absolute skill requirement for this recipe when the selected ingredients normally require this skill. This replaces the quality-based requirement."),original,examples,"points");
        }
    }
}
