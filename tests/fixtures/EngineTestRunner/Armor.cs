using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Linq;

namespace UnderrailBalance.Testing
{
    public sealed partial class Runner
    {
        private static string Armor(bool generated=false,bool includeTooltip=true)
        {
            var create=Map(0x06008903,"2230a9bcf0a95e8c3a1240312e5e019e83a57463edc021f1adc7995493823f6b","ez2","a");
            var aggregate=Map(0x06009C6A,"fc560d7d33d1ff1fc070639575abe074a6787dfb3a9f7f81f8c7433cf19d4cc1","nw","a");
            var tip=Map(0x0600BEE8,"e4978b0f126258d2d904b4245293fa90b47048541f8fb925417400cd52ad2ac0","cq4","e");
            var penaltyTip=Map(0x0600BEE9,"17981c57b1c4ce90e3b77344bafdc97a8ff4386783016bb887f0ab4bbd2467c8","cq4","l");
            var rows=new List<object>();
            Func<IEnumerable,object> ranges=values=>values.Cast<object>().Select(x=>new {type=M(T("du2"),"b").Invoke(x,null).ToString(),threshold=M(T("du2"),"a").Invoke(x,null),resistance=M(T("du2"),"c").Invoke(x,null)}).ToArray();
            var items=new List<Tuple<string,int,object>>();
            foreach(string path in new[]{"Armor\\BiohazardSuit","Armor\\BlastSuit","Armor\\IronHead","Armor\\BiohazardBoots"})
                items.Add(Tuple.Create(path,0,create.Invoke(null,new object[]{path})));
            if(generated)
            foreach(int q in new[]{20,40,60})
            foreach(var spec in new[]{
                Tuple.Create("Leather armor","d82",new[]{"leather"},new[]{"Leather\\RathoundLeather"},1),
                Tuple.Create("Metal armor","bdd",new[]{"metalPlate","carrier"},new[]{"MetalPlates\\Steel","Vest\\SturdyVest"},1),
                Tuple.Create("Tactical vest","dn8",new[]{"carrierVest","ballisticPanel"},new[]{"Vest\\SturdyVest","BallisticPanels\\LaminatedFabric"},1),
                Tuple.Create("Riot gear","cz2",new[]{"carrierVest","ballisticPanel"},new[]{"Vest\\SturdyVest","BallisticPanels\\LaminatedFabric"},1),
                Tuple.Create("Greaves","aff",new[]{"material","padding"},new[]{"MetalPlates\\Steel","Padding\\SoftFoamPadding"},1),
                Tuple.Create("Boots","aw7",new[]{"material","padding","soles"},new[]{"Leather\\RathoundLeather","Padding\\SoftFoamPadding","Armors\\RubberSole"},1),
                Tuple.Create("Metal helmet","dae",new[]{"metalPlate","padding","visor"},new[]{"MetalPlates\\Steel","Padding\\SoftFoamPadding","Armors\\Visor"},1),
                Tuple.Create("Balaclava","dhl",new[]{"fabric"},new[]{"Fabric\\BlackCloth"},1),
                Tuple.Create("Tabi boots","d46",new[]{"material","soles"},new[]{"Fabric\\BlackCloth","Armors\\RubberSole"},1)
            })
            {
                items.Add(Tuple.Create(spec.Item1,q,MakeAdditional(Tuple.Create(spec.Item2,spec.Item3,spec.Item4,spec.Item5),q)));
            }
            foreach(var spec in items)
            {
                string path=spec.Item1;var item=spec.Item3;
                if(item==null)throw new InvalidOperationException("Missing "+path);
                var def=T("coh").GetProperty("Definition").GetValue(item,null);
                var actor=Activator.CreateInstance(T("efk"));var defense=T("efk").GetProperty("Defense").GetValue(actor,null);
                var raw=ranges((IEnumerable)M(T("eya"),"i").Invoke(def,null));
                var rawPenalty=M(T("eya"),"h").Invoke(def,null);
                M(T("nw"),"f").Invoke(defense,null);
                M(T("nw"),"b",typeof(double)).Invoke(defense,new object[]{0d});
                aggregate.Invoke(defense,new[]{item});
                var dictionary=(IDictionary)M(T("nw"),"af").Invoke(defense,null);
                var applied=dictionary.Keys.Cast<object>().Select(k=>new DictionaryEntry(k,dictionary[k])).Where(x=>(int)M(T("du2"),"a").Invoke(x.Value,null)!=0||(double)M(T("du2"),"c").Invoke(x.Value,null)!=0).Select(x=>new {type=x.Key.ToString(),threshold=M(T("du2"),"a").Invoke(x.Value,null),resistance=M(T("du2"),"c").Invoke(x.Value,null)}).ToArray();
                string tooltip=null;
                if(includeTooltip)
                {
                    var body=Activator.CreateInstance(T("ecs"));
                    tip.Invoke(null,new[]{body,item});penaltyTip.Invoke(null,new[]{body,item,null});
                    tooltip=(string)M(T("ecs"),"a").Invoke(body,null);
                }
                rows.Add(new {path,quality=spec.Item2,definitionType=def.GetType().FullName,provider=T("coh").GetProperty("DefinitionProvider").GetValue(item,null).GetType().FullName,visual=M(T("bk3"),"a3").Invoke(def,null),raw,rawPenalty,applied,penalty=M(T("nw"),"aj").Invoke(defense,null),tooltip});
            }
            return Json(new {ok=true,suite=includeTooltip?(generated?"armor-scaling":"armor"):"armor-scaling-core",results=rows});
        }
    }
}
