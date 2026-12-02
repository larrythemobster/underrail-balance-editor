using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace UnderrailBalance.Testing
{
    public sealed partial class Runner
    {
        private static object RoundtripEnhancements(object item)
        {
            var serializer=T("eoq");
            var itemType=T("coh");
            var save=serializer.GetMethod("SerializeToBinary").MakeGenericMethod(itemType);
            var load=serializer.GetMethod("DeserializeFromBinary").MakeGenericMethod(itemType);
            long version=(long)T("eh9").GetField("c").GetValue(null);
            object restored;
            using(var data=(System.IO.Stream)save.Invoke(null,new[]{item,null,null,(object)version,true,true}))
                restored=load.Invoke(null,new object[]{data,null,true,true});
            var definition=T("coh").GetProperty("Definition");
            var def=definition.GetValue(restored,null);
            var props=M(T("bk3"),"a7").Invoke(def,null);
            var components=props.GetType().GetProperty("Item").GetValue(props,new object[]{"Components"}) as IList;
            var input=(IDictionary)Activator.CreateInstance(typeof(Dictionary<,>).MakeGenericType(typeof(string),itemType));
            input.Add("primaryTarget",restored);
            var disassemble=T("gt").GetMethod("gj",BindingFlags.NonPublic|BindingFlags.Instance);
            var args=new object[]{null,input,null};
            var returned=(IList)disassemble.Invoke(Activator.CreateInstance(T("gt")),args);
            return new {name=M(T("bk3"),"az").Invoke(def,null),components=components?.Count,returned=returned?.Count,error=args[2]};
        }
        private static object CraftingInputs(object result, IDictionary inputs)
        {
            var requirements=(IDictionary)T("cfe").GetField("b").GetValue(result);
            var selected=(IDictionary)T("cfe").GetField("c").GetValue(result);
            return new {provided=inputs.Keys.Cast<string>().Where(key=>inputs[key]!=null).OrderBy(key=>key).ToArray(),
                skills=requirements.Keys.Cast<string>().ToDictionary(key=>key,key=>(int)requirements[key]),
                selected=selected==null?null:selected.Keys.Cast<string>().OrderBy(key=>key).ToArray()};
        }
        private static object CraftingControls(object recipe)
        {
            const BindingFlags flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
            var type=T("ahu");
            var panel=Activator.CreateInstance(type,new object[]{null});

            M(type,"a",T("cwp")).Invoke(panel,new[]{recipe});
            var required=(IList)type.GetField("c",flags).GetValue(panel);
            var optional=(IList)type.GetField("d",flags).GetValue(panel);
            var key=M(T("emy"),"d");
            var children=((IEnumerable)M(T("euz"),"al").Invoke(panel,null)).Cast<object>().ToArray();
            var all=required.Cast<object>().Concat(optional.Cast<object>()).ToArray();
            if(all.Any(x=>!children.Contains(x)))throw new InvalidOperationException("Crafting layout omitted a slot.");
            var position=M(T("euz"),"ah");
            if(all.Select(x=>position.Invoke(x,null).ToString()).Distinct().Count()!=all.Length)
                throw new InvalidOperationException("Crafting layout overlaps slot positions.");
            return new {visibleControls=all.Length,required=required.Cast<object>().Select(x=>(string)key.Invoke(x,null)).ToArray(),
                optional=optional.Cast<object>().Select(x=>(string)key.Invoke(x,null)).ToArray()};
        }
        private static string AttributeEnhancements()
        {
            var rows=new List<object>(); var skillRows=new List<object>();
            var create=Map(0x06008903,"2230a9bcf0a95e8c3a1240312e5e019e83a57463edc021f1adc7995493823f6b","ez2","a");
            var ap=Map(0x06009CB1,"eba0a4450e4fc07dd013c97560170509b89da1bde7ff52674f3045577686149d","dcu","av");
            var carry=Map(0x06002B71,"2692b53ab29702e3a3278ce24c770e71788d88418b91689e9df75689c0da5dca","efk","k");
            var movement=Map(0x06009CE3,"894bbf9fb1c8d702c6fb456cc1afa6c2df292112face0b0f34be8f9581663dd6","dcu","d");
            var dexPreview=Map(0x06009D71,"bab8ed43a71b5a14cf84bec7e22b1d6ff571237a6177db592feeccbd64973c28","euf","a");
            foreach(int n in new[]{3,5,6,10,15})
            {
                var actor=Activator.CreateInstance(T("efk"));
                var abilities=T("efk").GetProperty("BaseAbilities").GetValue(actor,null);
                foreach(string name in new[]{"Strength","Dexterity","Agility"})
                    SetNativeStat(M(T("bn2"),"b",typeof(string)).Invoke(abilities,new object[]{name}),n);
                var skillList=(IList)T("ech").GetField("b",BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic).GetValue(T("efk").GetProperty("Skills").GetValue(actor,null));
                foreach(string name in new[]{"Constitution","Perception","Will","Intelligence"})
                    SetNativeStat(M(T("bn2"),"b",typeof(string)).Invoke(abilities,new object[]{name}),n);
                var recalc=Map(0x0600AB54,"dd25a576738010e3f244f8593a3293a9b502fa8838669ec7f40e30ea62ad4a92","csn","a");
                var links=M(T("csn"),"c");
                var skillName=M(T("csn"),"fh");
                foreach(var skill in skillList)
                {
                    var map=(IDictionary)links.Invoke(skill,null);
                    if(map.Count==0)continue;
                    SetNativeStat(skill,100);
                    recalc.Invoke(skill,new object[]{actor,(int?)100});
                    var stat=T("TimelapseVertigo.Rules.Characters.Stat`1").MakeGenericType(typeof(int));
                    skillRows.Add(new {attribute=n,name=skillName.Invoke(skill,null),effective=M(stat,"g").Invoke(skill,null),links=map.Keys.Cast<Type>().Select(t=>t.Name).ToArray()});
                }
                var weapon=create.Invoke(null,new object[]{"Weapons\\beretta99"});
                var defaults=(IDictionary)T("efk").GetProperty("DefaultWeapons").GetValue(actor,null);
                foreach(var key in Enum.GetValues(defaults.GetType().GetGenericArguments()[0]))defaults[key]=weapon;
                var offense=T("efk").GetProperty("Offense").GetValue(actor,null);
                M(T("dcu"),"o").Invoke(offense,null);
                M(T("dcu"),"a",typeof(int)).Invoke(offense,new object[]{30});
                movement.Invoke(offense,null);
                carry.Invoke(actor,null);
                                var defense=T("efk").GetProperty("Defense").GetValue(actor,null);
                Map(0x06009C64,"3cd24c6ba9dfc37a209ff02e56e90517232d2af6a58402f82790070fe512ad60","nw","h").Invoke(defense,null);
                var hp=T("nw").GetField("m",BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance);
                var maximumHealth=hp.FieldType.GetMethod("zm").Invoke(hp.GetValue(defense),null);
                var psiSlots=Map(0x0600AABE,"32d02885f64b4ed14a950fc168afdbe5e4dfa05aeb568d13810ff44ae5c4f3ef","c2h","b").Invoke(null,new object[]{n});
                rows.Add(new {stat=n,maximumHealth,psiSlots,fortitude=Map(0x0600AAC0,"fcc6c69ec00c70357f6174064c2615c0ca2f556ba5a21b715b05f2ca3ff281b0","c2h","a").Invoke(null,new[]{actor}),ap=ap.Invoke(offense,null),dexPreview=dexPreview.Invoke(null,new[]{actor}),movement=M(T("dcu"),"m").Invoke(offense,null),carry=T("efk").GetField("a6",BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic).GetValue(actor)});
            }
            var recipe=Activator.CreateInstance(T("ezh"));
            var slots=(IDictionary)T("cwp").GetProperty("Slots").GetValue(recipe,null);
            var load=Map(0x06002f06,"f52076103604d3449ee9a0063df407c930b7d00594ebd01c32ed349ebeb593b4","zp","a");
            var craft=Map(0x060097d2,"0232b5bdb256d2366484995aa3803ceb4452f85a26c0813065a98b2e588d6164","cwp","a");
            var definition=T("coh").GetProperty("Definition");
            var cases=new List<object>();
            foreach(var spec in new[]{
                new{label="none",parts=new string[0]},
                new{label="two",parts=new[]{"LaserSight","ExtendedPistolMagazine"}},
                new{label="three",parts=new[]{"LaserSight","ExtendedPistolMagazine","RapidReloader"}},
                new{label="four",parts=new[]{"LaserSight","ExtendedPistolMagazine","RapidReloader","SmartModule"}},
                new{label="five",parts=new[]{"LaserSight","ExtendedPistolMagazine","RapidReloader","SmartModule","Silencer"}},
                new{label="duplicate",parts=new[]{"LaserSight","ExtendedPistolMagazine","LaserSight"}},
                new{label="gap",parts=new[]{null,null,"ExtendedPistolMagazine"}}
            })
            {
                if(spec.parts.Length>slots.Count-2)continue;
                var inputs=(IDictionary)Activator.CreateInstance(typeof(Dictionary<,>).MakeGenericType(typeof(string),T("coh")));
                foreach(string key in slots.Keys)inputs.Add(key,null);
                inputs["frame"]=load.Invoke(null,new object[]{"Weapons\\PistolFrame1"});
                T("fv").GetProperty("QualityLevel").SetValue(inputs["frame"],40,null);
                inputs["barrel"]=load.Invoke(null,new object[]{"Weapons\\Barrel5"});
                for(int i=0;i<spec.parts.Length;i++)if(spec.parts[i]!=null)
                {
                    var part=load.Invoke(null,new object[]{"Weapons\\"+spec.parts[i]});
                    if(part==null)throw new InvalidOperationException("Component not loaded: "+spec.parts[i]);
                    inputs["enhancement"+(i+1)]=part;
                }
                var result=craft.Invoke(recipe,new object[]{null,inputs});
                var item=M(T("cfe"),"a").Invoke(result,null);
                var valid=(bool)T("cfe").GetField("d").GetValue(result);
                object details=null;
                if(item!=null)
                {
                    var def=definition.GetValue(item,null);
                    var props=M(T("bk3"),"a7").Invoke(def,null);
                    var components=props.GetType().GetProperty("Item").GetValue(props,new object[]{"Components"}) as IList;
                    details=new {name=M(T("bk3"),"az").Invoke(def,null),model=M(T("bk3"),"a3").Invoke(def,null),damage=M(T("bke"),"v").Invoke(def,null),components=components?.Count,roundtrip=RoundtripEnhancements(item),componentNames=components?.Cast<object>().Select(c=>M(T("bk3"),"az").Invoke(definition.GetValue(c,null),null)).ToArray()};
                }
                cases.Add(new {spec.label,valid,inputs=CraftingInputs(result,inputs),error=T("cfe").GetField("e").GetValue(result),details});
            }
            var controls=new List<object>{new {type="ezh",slots=CraftingControls(recipe)}};
            var otherRecipes=new List<object>();
            var slotType=T("cgo");
            var filter=slotType.GetFields(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic).Single(f=>f.FieldType.FullName=="cb6");
            var match=M(T("cb6"),"ahb",T("coh"));
            foreach(var type in new[]{"d81","dp","coo","bdd"})
            {
                var r=Activator.CreateInstance(T(type));
                var table=(IDictionary)T("cwp").GetProperty("Slots").GetValue(r,null);
                controls.Add(new {type,slots=CraftingControls(r)});
                bool armor=type=="bdd";
                var candidatePaths=armor?new[]{"MetalPlates\\Steel"}:new[]{"Weapons\\LaserSight","Weapons\\ExtendedPistolMagazine","Weapons\\ExtendedRifleMagazine","Weapons\\RapidReloader","Weapons\\SmartModule","Weapons\\BarrelCompensator","Weapons\\ReflexSight","Weapons\\Silencer","Weapons\\Bipod","Weapons\\RifleBarrelRetractor","Weapons\\AnatomicallyAwareScope"};
                var candidates=candidatePaths.Select(p=>load.Invoke(null,new object[]{p})).Where(p=>p!=null&&(bool)match.Invoke(filter.GetValue(table["enhancement1"]),new[]{p})).ToArray();
                var compatible=new List<object>();var kinds=new HashSet<object>();
                foreach(var part in candidates)
                {
                    var def=definition.GetValue(part,null);
                    if(armor||kinds.Add(M(T("a1k"),"i").Invoke(def,null)))compatible.Add(part);
                }
                int capacity=table.Keys.Cast<string>().Count(k=>k.StartsWith("enhancement"));
                foreach(int count in new[]{0,armor?3:2,capacity}.Distinct())
                {
                    if(count>capacity||(!armor&&count>compatible.Count))continue;
                    var input=(IDictionary)Activator.CreateInstance(typeof(Dictionary<,>).MakeGenericType(typeof(string),T("coh")));
                    foreach(string key in table.Keys)input.Add(key,null);
                    if(armor)
                    {
                        input["metalPlate"]=load.Invoke(null,new object[]{"MetalPlates\\Steel"});
                        input["carrier"]=load.Invoke(null,new object[]{"Vest\\SturdyVest"});
                    }
                    else
                    {
                        string frame=type=="d81"?"SmgFrame1":type=="dp"?"AssaultRifleFrame1":"SniperFrame1";
                        input["frame"]=load.Invoke(null,new object[]{"Weapons\\"+frame});
                        input["barrel"]=load.Invoke(null,new object[]{"Weapons\\Barrel"+(type=="d81"?"5":"762")});
                        if(type=="coo")input["scope"]=load.Invoke(null,new object[]{"Weapons\\Scope"});
                    }
                    foreach(string key in table.Keys)if(input[key]!=null&&T("fv").IsInstanceOfType(input[key]))T("fv").GetProperty("QualityLevel").SetValue(input[key],40,null);
                    for(int i=0;i<count;i++)
                    {
                        var part=armor?load.Invoke(null,new object[]{"MetalPlates\\Steel"}):compatible[i];
                        if(armor)T("fv").GetProperty("QualityLevel").SetValue(part,40,null);
                        input["enhancement"+(i+1)]=part;
                    }
                    var result=craft.Invoke(r,new object[]{null,input});
                    var item=M(T("cfe"),"a").Invoke(result,null);
                    var valid=(bool)T("cfe").GetField("d").GetValue(result);
                    object stats=null;
                    if(item!=null)
                    {
                        var def=definition.GetValue(item,null);
                        var props=M(T("bk3"),"a7").Invoke(def,null);
                        var records=props.GetType().GetProperty("Item").GetValue(props,new object[]{"Components"}) as IList;
                        stats=new {name=M(T("bk3"),"az").Invoke(def,null),components=records?.Count,roundtrip=RoundtripEnhancements(item),weight=M(T("bk3"),"a4").Invoke(def,null),
                            defense=armor?((IEnumerable)M(T("eya"),"i").Invoke(def,null)).Cast<object>().Select(x=>new {type=M(T("du2"),"b").Invoke(x,null).ToString(),threshold=M(T("du2"),"a").Invoke(x,null),resistance=M(T("du2"),"c").Invoke(x,null)}).ToArray():null};
                    }
                    otherRecipes.Add(new {type,capacity,count,compatible=compatible.Count,valid,inputs=CraftingInputs(result,input),error=T("cfe").GetField("e").GetValue(result),stats});
                }
            }
            return Json(new {ok=true,suite="attribute-enhancements",rows,skillRows,slots=slots.Keys.Cast<string>().ToArray(),cases,otherRecipes,controls});
        }
    }
}
