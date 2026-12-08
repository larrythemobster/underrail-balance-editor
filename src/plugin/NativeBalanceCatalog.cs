using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Web.Script.Serialization;

namespace UnderrailBalance.Plugin
{
    // Detached reference generation only. No test runner or remote command interface.
    internal sealed class NativeBalanceCatalog
    {
        private readonly Module game;
        private readonly string executable;
        internal NativeBalanceCatalog(Module module,string path){game=module;executable=path;}
        private MethodInfo Map(int token,string hash,string type,string name)
        {
            var m=SteamBuild.Verify(game,token,hash) as MethodInfo;
            if(m==null||m.DeclaringType.FullName!=type||m.Name!=name)throw new InvalidDataException("Unexpected catalog mapping.");
            return m;
        }
        private Type T(string name)=>game.Assembly.GetType(name,true);
        private MethodInfo M(Type t,string name,params Type[] args)
        {
            var method=t.GetMethod(name,BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static|BindingFlags.Instance,null,args,null);
            if(method==null)throw new MissingMethodException(t.FullName,name);
            return method;
        }
        private static string Json(object value)=>new JavaScriptSerializer{MaxJsonLength=1048576}.Serialize(value);
        private object MakeWeapon(string recipe, string frameName, string caliber, bool scope, int quality = 40)
        {
            var load = Map(0x06002f06, "f52076103604d3449ee9a0063df407c930b7d00594ebd01c32ed349ebeb593b4", "zp", "a");
            var frame = load.Invoke(null, new object[] { "Weapons\\" + frameName });
            var barrel = load.Invoke(null, new object[] { "Weapons\\Barrel" + caliber });
            if (frame == null || barrel == null) throw new InvalidOperationException("Assets not ready or missing.");
            T("fv").GetProperty("QualityLevel").SetValue(frame, quality, null);
            var components = (IDictionary)Activator.CreateInstance(typeof(Dictionary<,>).MakeGenericType(typeof(string), T("coh")));
            components.Add("frame", frame); components.Add("barrel", barrel);
            components.Add("enhancement1", null); components.Add("enhancement2", null);
            if (scope) components.Add("scope", load.Invoke(null, new object[] { "Weapons\\Scope" }));
            var output = Map(0x060097d2, "0232b5bdb256d2366484995aa3803ceb4452f85a26c0813065a98b2e588d6164", "cwp", "a")
                .Invoke(Activator.CreateInstance(T(recipe)), new object[] { null, components });
            var weapon = Map(0x060097b1, "16704c78fb7936cc54949e05af1117efd9abd8f3ac69b1cae646186478f197da", "cfe", "a").Invoke(output, null);
            if (weapon == null) throw new InvalidOperationException("Recipe did not create weapon.");
            return weapon;
        }

        private IEnumerable<Tuple<string,string[],string[],int>> AdditionalRecipes()
        {
            for(int i=1;i<=5;i++)yield return Tuple.Create("bg",new[]{"basicParts"},new[]{"Weapons\\CrossbowParts"+i},1);
            foreach(string frame in new[]{"ShotgunFrame","CombatShotgunFrame"})
                for(int i=1;i<=3;i++)foreach(string barrel in new[]{"ShortShotgunBarrel","LongShotgunBarrel"})
                    yield return Tuple.Create("dmq",new[]{"frame","barrel"},new[]{"Weapons\\xpbl\\"+frame+i,"Weapons\\xpbl\\"+barrel},1);
            foreach(string emitter in new[]{"LaserEmitter","PlasmaDischarger","ElectroshockGenerator"})
                yield return Tuple.Create("cfm",new[]{"frame","projector","energyCore"},new[]{"Weapons\\EnergyPistolFrame","Weapons\\"+emitter,"EnergyCores\\PlasmaCore"},1);
            foreach(string collector in new[]{"AcidCollector","CryogenicCollector","IncendiaryCollector"})
                yield return Tuple.Create("dgl",new[]{"frame","dispenser","collector"},new[]{"Weapons\\ChemicalPistolFrame","Weapons\\BlobDispenser","Weapons\\"+collector},1);
            for(int i=1;i<=4;i++)foreach(string caliber in new[]{"9","44"})foreach(string mag in new[]{"LMGBeltMagazine50","LMGBoxMagazine45"})
                yield return Tuple.Create("y",new[]{"frame","barrel","magazine"},new[]{"Weapons\\xphw\\LMGFrame"+i,"Weapons\\Barrel"+caliber,"Weapons\\xphw\\"+mag},1);
            for(int i=1;i<=4;i++)foreach(string caliber in new[]{"44","127"})
                yield return Tuple.Create("bew",new[]{"frame","motor","barrel","magazine"},new[]{"Weapons\\xphw\\MinigunFrame"+i,"Weapons\\xphw\\MinigunMotorJumpstarter1","Weapons\\Barrel"+caliber,"Weapons\\xphw\\LMGBeltMagazine50"},6);
            for(int i=1;i<=4;i++)foreach(string barrel in new[]{"GrenadeLauncherBarrel25","GrenadeLauncherBarrel40","GrenadeLauncherBarrel25L","GrenadeLauncherBarrel40L"})
                foreach(string mag in new[]{"GrenadeLauncherBoxMagazine6","GrenadeLauncherRevolverCylinder4"})
                    yield return Tuple.Create("eg3",new[]{"frame","barrel","magazine"},new[]{"Weapons\\xphw\\GrenadeLauncherFrame"+i,"Weapons\\xphw\\"+barrel,"Weapons\\xphw\\"+mag},1);
            for(int i=1;i<=5;i++)for(int mechanism=1;mechanism<=3;mechanism++)
                yield return Tuple.Create("a6q",new[]{"launchTubeAssembly","firingMechanism"},new[]{"Weapons\\xphw\\RocketLauncherFrame"+i,"Weapons\\xphw\\RocketLauncherFiringMechanism"+mechanism},1);
            foreach(string metal in new[]{"Steel","TungstenSteel","SuperSteel","Tichrome"})
                foreach(string mold in new[]{"KnifeMold","DaggerMold","SerratedKnifeMold"})
                {
                    var parts=new[]{"MetalPlates\\"+metal,"Weapons\\"+mold,"Weapons\\KnifeHandle"};
                    yield return Tuple.Create("dqx",new[]{"metal","mold","handle"},parts,1);
                    foreach(string module in new[]{"Weapons\\ElectroshockGenerator","Weapons\\xpbl\\EnergyEdgeEmitter"})
                        yield return Tuple.Create("dqx",new[]{"metal","mold","handle","module","core"},parts.Concat(new[]{module,"EnergyCores\\PlasmaCore"}).ToArray(),1);
                }
            yield return Tuple.Create("bib",new[]{"metal","handle"},new[]{"MetalPlates\\Steel","Weapons\\SledgehammerHandle"},1);
        }
        private object MakeAdditional(Tuple<string,string[],string[],int> spec,int quality)
        {
            var load=Map(0x06002f06,"f52076103604d3449ee9a0063df407c930b7d00594ebd01c32ed349ebeb593b4","zp","a");
            var recipe=Activator.CreateInstance(T(spec.Item1));
            var slots=(IDictionary)T("cwp").GetProperty("Slots").GetValue(recipe,null);
            var components=(IDictionary)Activator.CreateInstance(typeof(Dictionary<,>).MakeGenericType(typeof(string),T("coh")));
            foreach(string key in slots.Keys)components.Add(key,null);
            for(int i=0;i<spec.Item2.Length;i++)
            {
                var part=load.Invoke(null,new object[]{spec.Item3[i]});
                if(part==null)throw new InvalidOperationException("Missing component "+spec.Item3[i]);
                T("fv").GetProperty("QualityLevel").SetValue(part,quality,null);
                if(spec.Item4==6 && spec.Item2[i]=="barrel")T("coh").GetProperty("Stacks").SetValue(part,6,null);
                components[spec.Item2[i]]=part;
            }
            var output=Map(0x060097d2,"0232b5bdb256d2366484995aa3803ceb4452f85a26c0813065a98b2e588d6164","cwp","a").Invoke(recipe,new object[]{null,components});
            return M(T("cfe"),"a").Invoke(output,null);
        }

        internal string BalanceCatalog()
        {
            var feats=new List<object>();var recipes=new List<object>();var errors=new List<string>();
            var featType=T("ai8");var blueprint=T("cwp");object actor=null;
            foreach(var feat in ((IEnumerable)M(T("ck"),"b").Invoke(null,null)).Cast<object>())
            {
                try
                {
                    var t=feat.GetType();
                    if(!(bool)featType.GetProperty("Visible").GetValue(feat,null))continue;
                    var list=(IList)M(featType,"j0").Invoke(feat,null);
                    var requirements=new List<object>();
                    if(list!=null)for(int j=0;j<list.Count;j++)
                    {
                        var r=list[j];var rt=r.GetType();string kind=rt.FullName=="awr"?"ability":rt.FullName=="bap"?"skill":null;
                        int? value=kind==null?(int?)null:(int)M(rt.BaseType,"c").Invoke(r,null);
                        requirements.Add(new {index=j,text=r.ToString(),kind=kind,value=value});
                    }
                    feats.Add(new {id=t.Name,name=featType.GetProperty("LocalizedName").GetValue(feat,null),
                        editable=t.GetMethod("j0",BindingFlags.Instance|BindingFlags.Public|BindingFlags.DeclaredOnly,null,Type.EmptyTypes,null)!=null,purchasable=featType.GetProperty("Purchasable").GetValue(feat,null),enabled=featType.GetProperty("Enabled").GetValue(feat,null),
                        veteran=featType.GetProperty("Veteran").GetValue(feat,null),dlc=featType.GetProperty("DLC").GetValue(feat,null),
                        level=featType.GetProperty("MinimalLevel").GetValue(feat,null),requirements=requirements,description=M(T("qv"),"a",typeof(string),typeof(object[])).Invoke(null,new object[]{"Feats/"+M(featType,"wn").Invoke(feat,null),M(featType,"at").Invoke(feat,null)}),
                        parameters=((object[])M(featType,"at").Invoke(feat,null)).Select(v=>v==null?"":Convert.ToString(v,CultureInfo.InvariantCulture)).ToArray()});
                }
                catch(Exception e){errors.Add("feat "+feat.GetType().Name+": "+e.GetBaseException().Message);}
            }
            var slot=T("cgo");
            var pool=new List<Tuple<string,object>>();
            var itemRoot=Path.Combine(Path.GetDirectoryName(executable),"data","rules","items");
            var loadComponent=Map(0x06002f06,"f52076103604d3449ee9a0063df407c930b7d00594ebd01c32ed349ebeb593b4","zp","a");
            var loadItem=Map(0x06008903,"2230a9bcf0a95e8c3a1240312e5e019e83a57463edc021f1adc7995493823f6b","ez2","a");
            foreach(var category in new[]{"components","ammo","expendables","consumables","weapons","armor","devices","grenades","traps"})
            {
                var root=Path.Combine(itemRoot,category);
                foreach(var file in Directory.GetFiles(root,"*.item",SearchOption.AllDirectories).OrderBy(x=>x))
                {
                    string path=file.Substring(root.Length+1);path=path.Substring(0,path.Length-5);
                    try
                    {
                        var item=category=="components"?loadComponent.Invoke(null,new object[]{path}):loadItem.Invoke(null,new object[]{category+"\\"+path});
                        if(item!=null)pool.Add(Tuple.Create(category+"\\"+path,item));
                    }catch{}
                }
            }
            try
            {
                var weapon=MakeWeapon("ezh","PistolFrame1","5",false,40);
                if(weapon!=null)pool.Add(Tuple.Create("Crafted Q40 Hawker",weapon));
            }catch{}
            foreach(var t in game.Assembly.GetTypes().Where(t=>blueprint.IsAssignableFrom(t)&&!t.IsAbstract&&t.GetConstructor(Type.EmptyTypes)!=null))
            {
                try
                {
                    var recipe=Activator.CreateInstance(t);
                    var ingredients=new List<object>();var skillSamples=new List<object>();
                    foreach(DictionaryEntry entry in (IDictionary)blueprint.GetProperty("Slots").GetValue(recipe,null))
                        ingredients.Add(new {key=entry.Key,label=slot.GetField("c").GetValue(entry.Value),count=slot.GetField("d").GetValue(entry.Value),optional=slot.GetField("b").GetValue(entry.Value)});
                    // Verified representative component sets, sampled at three qualities.
                    string[] keys=null,paths=null;
                    if(t.Name=="drk"){keys=new[]{"blood","electrolyte","taurine","syringe"};paths=new[]{"Chemicals\\Blood","Chemicals\\OrganicGelElectrolyte","Chemicals\\Taurine","Medical\\Syringe"};}
                    if(t.Name=="c8n"){keys=new[]{"chem","bondingAgent","vial"};paths=new[]{"Chemicals\\Acid","Chemicals\\BondingAgent","Medical\\Vial"};}
                    if(new[]{"ezh","d81","dp","coo"}.Contains(t.Name))
                    {
                        var frame=t.Name=="ezh"?"PistolFrame1":t.Name=="d81"?"SmgFrame1":t.Name=="dp"?"AssaultRifleFrame1":"SniperFrame3";
                        keys=t.Name=="coo"?new[]{"frame","barrel","scope"}:new[]{"frame","barrel"};
                        paths=t.Name=="coo"?new[]{"Weapons\\"+frame,"Weapons\\Barrel762","Weapons\\Scope"}:new[]{"Weapons\\"+frame,t.Name=="dp"?"Weapons\\Barrel762":"Weapons\\Barrel5"};
                    }
                    if(keys!=null)
                    {
                        var load=Map(0x06002f06,"f52076103604d3449ee9a0063df407c930b7d00594ebd01c32ed349ebeb593b4","zp","a");
                        var craft=Map(0x060097d2,"0232b5bdb256d2366484995aa3803ceb4452f85a26c0813065a98b2e588d6164","cwp","a");
                        foreach(int q in keys[0]=="frame"?new[]{20,40,60}:new[]{0})
                        {
                            var parts=(IDictionary)Activator.CreateInstance(typeof(Dictionary<,>).MakeGenericType(typeof(string),T("coh")));
                            foreach(DictionaryEntry slotEntry in (IDictionary)blueprint.GetProperty("Slots").GetValue(recipe,null))parts.Add(slotEntry.Key,null);
                            for(int n=0;n<keys.Length;n++)
                            {
                                var part=load.Invoke(null,new object[]{paths[n]});
                                if(keys[n]=="frame")T("fv").GetProperty("QualityLevel").SetValue(part,q,null);
                                T("coh").GetProperty("Stacks").SetValue(part,keys[n]=="vial"?10:keys[n]=="blood"?3:1,null);
                                parts[keys[n]]=part;
                            }
                            var result=craft.Invoke(recipe,new object[]{actor,parts});
                            var output=M(T("cfe"),"a").Invoke(result,null);
                            if(output!=null && (bool)T("cfe").GetField("d").GetValue(result))
                                skillSamples.Add(new {quality=q,requirements=T("cfe").GetField("b").GetValue(result),output=T("coh").GetProperty("Stacks").GetValue(output,null),outputs=((IList)T("cfe").GetField("a").GetValue(result)).Cast<object>().Select(o=>new {name=M(T("bk3"),"az").Invoke(T("coh").GetProperty("Definition").GetValue(o,null),null),count=T("coh").GetProperty("Stacks").GetValue(o,null)}).ToArray(),components=keys.Select(k=>(string)M(T("bk3"),"az").Invoke(T("coh").GetProperty("Definition").GetValue(parts[k],null),null)).ToArray()});
                        }
                    }
                    if(skillSamples.Count==0)skillSamples.AddRange(SampleRecipe(recipe,pool,actor));
                    recipes.Add(new {samples=skillSamples,id=t.Name,name=blueprint.GetProperty("LocalizedName").GetValue(recipe,null),category=blueprint.GetProperty("Category").GetValue(recipe,null).ToString(),
                        batch=blueprint.GetProperty("BatchSize").GetValue(recipe,null),maxBatches=blueprint.GetProperty("MaxStack").GetValue(recipe,null),
                        disassemble=blueprint.GetProperty("CanDisassemble").GetValue(recipe,null),description=M(blueprint,"xi").Invoke(recipe,null),ingredients=ingredients});
                }
                catch(Exception e){errors.Add("recipe "+t.Name+": "+e.GetBaseException().Message);}
            }
            return Json(new {ok=true,suite="balance-catalog",build="c76248ff1082ce852fbcec25349cd2e15a80696bcee3f1b7e1d74bb19daa8a7c",feats=feats,recipes=recipes,errors=errors});
        }

        private IEnumerable<object> SampleRecipe(object recipe,List<Tuple<string,object>> pool,object actor)
        {
            var result=new List<object>();var slot=T("cgo");var blueprint=T("cwp");
            var slots=(IDictionary)blueprint.GetProperty("Slots").GetValue(recipe,null);
            var required=new List<Tuple<string,int,List<Tuple<string,object>>>>();
            var match=M(T("cb6"),"ahb",T("coh"));
            foreach(DictionaryEntry e in slots)
            {
                if((bool)slot.GetField("b").GetValue(e.Value))continue;
                var filter=slot.GetField("a").GetValue(e.Value);
                var choices=new List<Tuple<string,object>>();
                foreach(var item in pool)
                    try{if((bool)match.Invoke(filter,new[]{item.Item2}))choices.Add(item);}catch{}
                if(choices.Count==0)return result;
                required.Add(Tuple.Create((string)e.Key,(int)slot.GetField("d").GetValue(e.Value),choices));
            }
            if(required.Count==0)return result;
            var craft=Map(0x060097d2,"0232b5bdb256d2366484995aa3803ceb4452f85a26c0813065a98b2e588d6164","cwp","a");
            var stacks=T("coh").GetProperty("Stacks");var indices=new int[required.Count];
            var clone=M(T("coh"),"fy");
            for(int attempt=0;attempt<256;attempt++)
            {
                try
                {
                    var parts=(IDictionary)Activator.CreateInstance(typeof(Dictionary<,>).MakeGenericType(typeof(string),T("coh")));
                    foreach(DictionaryEntry e in slots)parts.Add(e.Key,null);
                    var names=new List<string>();
                    for(int j=0;j<required.Count;j++)
                    {
                        var item=required[j].Item3[indices[j]];
                        var copy=clone.Invoke(item.Item2,null);
                        stacks.SetValue(copy,required[j].Item2,null);parts[required[j].Item1]=copy;
                        names.Add((string)M(T("bk3"),"az").Invoke(T("coh").GetProperty("Definition").GetValue(copy,null),null));
                    }
                    var r=craft.Invoke(recipe,new object[]{actor,parts});
                    var output=M(T("cfe"),"a").Invoke(r,null);
                    if(output!=null&&(bool)T("cfe").GetField("d").GetValue(r))
                    {
                        var outputs=((IList)T("cfe").GetField("a").GetValue(r)).Cast<object>().Select(o=>new {name=M(T("bk3"),"az").Invoke(T("coh").GetProperty("Definition").GetValue(o,null),null),count=stacks.GetValue(o,null)}).ToArray();
                        result.Add(new {quality=0,requirements=T("cfe").GetField("b").GetValue(r),output=stacks.GetValue(output,null),outputs=outputs,components=names});
                        return result;
                    }
                }catch{}
                int k=indices.Length-1;
                while(k>=0&&++indices[k]>=required[k].Item3.Count){indices[k]=0;k--;}
                if(k<0)break;
            }
            return result;
        }

        // Migration reads only raw definition statistics of detached Q40 recipes.
        // No patched tooltip, value/weight getters, actor crafting bonuses or saved items.
        internal object[] KnifeRows()
        {
            var rows=new List<object>();
            foreach(var recipe in AdditionalRecipes().Where(r=>r.Item1=="dqx"))
            {
                var weapon=MakeAdditional(recipe,40);
                if(weapon==null)throw new InvalidDataException("Knife reference recipe failed.");
                var def=T("coh").GetProperty("Definition").GetValue(weapon,null);
                var raw=(IList)game.ResolveMethod(0x06008973).Invoke(def,null);
                rows.Add(new {name=game.ResolveMethod(0x060089da).Invoke(def,null),id=game.ResolveMethod(0x060089e2).Invoke(def,null),
                    visual=game.ResolveMethod(0x060089de).Invoke(def,null),model="additional",subtype=game.ResolveMethod(0x06008963).Invoke(def,null).ToString(),
                    damage=string.Join(" | ",raw.Cast<object>().Select(x=>x.ToString())),ap=game.ResolveMethod(0x0600898f).Invoke(def,null),
                    crit=game.ResolveMethod(0x06008980).Invoke(def,null),critBonus=game.ResolveMethod(0x06008982).Invoke(def,null),
                    precision=game.ResolveMethod(0x06008993).Invoke(def,null),range=game.ResolveMethod(0x0600897a).Invoke(def,null),
                    maxRange=game.ResolveMethod(0x06008978).Invoke(def,null),burst=game.ResolveMethod(0x06008995).Invoke(def,null),
                    rounds=game.ResolveMethod(0x06008997).Invoke(def,null),reload=game.ResolveMethod(0x06008991).Invoke(def,null)});
            }
            return rows.ToArray();
        }
        internal string WeaponCatalog()
        {
            var create=Map(0x06008903,"2230a9bcf0a95e8c3a1240312e5e019e83a57463edc021f1adc7995493823f6b","ez2","a");
            var name=Map(0x060089da,"9cd3828324098c56dde2cbe6b6e18e99304a065b3ad09a6f8d1f455eb6cf080a","bk3","az");
            var id=Map(0x060089e2,"fd07f583ce562732939acc7ca4bf71fde94f54d60d69ef0d5fa732243df7c8be","bk3","a5");
            var visual=Map(0x060089de,"f2c628b39c5cbf77aac3565ff7a6980da3f8bf421b1b1fbb49bcd7c91ecee85f","bk3","a3");
            var tip=Map(0x0600bef2,"be029b6012a5dd66323e7d15c8a04001554976be4cbf4089e09c6890138abc01","cq4","g");
            var rows=new List<object>();var skipped=new List<string>();
            Action<object,string,string> add=(weapon,path,model)=>{
                if(weapon==null){skipped.Add(path);return;}
                var def=T("coh").GetProperty("Definition").GetValue(weapon,null);
                if(!T("bke").IsInstanceOfType(def)){skipped.Add(path);return;}
                var subtype=game.ResolveMethod(0x06008963).Invoke(def,null);
                if(subtype==null){skipped.Add(path);return;}
                var raw=(IList)game.ResolveMethod(0x06008973).Invoke(def,null);
                var body=Activator.CreateInstance(T("ecs"));tip.Invoke(null,new[]{body,weapon,null});
                rows.Add(new {tooltip=M(T("ecs"),"a").Invoke(body,null),value=T("coh").GetProperty("SingleItemValue").GetValue(weapon,null),weight=T("coh").GetProperty("SingleItemWeight").GetValue(weapon,null),durability=T("coh").GetProperty("MaxDurability").GetValue(weapon,null),battery=T("coh").GetProperty("MaxBattery").GetValue(weapon,null),name=name.Invoke(def,null),id=id.Invoke(def,null),visual=visual.Invoke(def,null),path=path,model=model,subtype=subtype.ToString(),
                    damage=string.Join(" | ",raw.Cast<object>().Select(x=>x.ToString())),ap=game.ResolveMethod(0x0600898f).Invoke(def,null),
                    crit=game.ResolveMethod(0x06008980).Invoke(def,null),critBonus=game.ResolveMethod(0x06008982).Invoke(def,null),
                    precision=game.ResolveMethod(0x06008993).Invoke(def,null),range=game.ResolveMethod(0x0600897a).Invoke(def,null),
                    maxRange=game.ResolveMethod(0x06008978).Invoke(def,null),burst=game.ResolveMethod(0x06008995).Invoke(def,null),
                    rounds=game.ResolveMethod(0x06008997).Invoke(def,null),reload=game.ResolveMethod(0x06008991).Invoke(def,null)});
            };
            var root=Path.Combine(Path.GetDirectoryName(executable),"data","rules","items");
            foreach(var file in Directory.GetFiles(Path.Combine(root,"weapons"),"*.item",SearchOption.AllDirectories).OrderBy(x=>x))
            {
                var path=file.Substring(root.Length+1);path=path.Substring(0,path.Length-5);
                try{add(create.Invoke(null,new object[]{path}),path,null);}
                catch(Exception e){skipped.Add(path+": "+e.GetBaseException().Message);}
            }
            foreach(var family in new[]{
                new {Recipe="ezh",Frame="PistolFrame",Scope=false,Names=new[]{"Hawker","Hammerer","Neo Luger","Falchion"},Calibers=new[]{"5 762","762 9 44","5 9","762 9"}},
                new {Recipe="d81",Frame="SmgFrame",Scope=false,Names=new[]{"Jaguar","Steel Cat","Jackrabbit","Impala"},Calibers=new[]{"5 762","762 86","5","5 762"}},
                new {Recipe="dp",Frame="AssaultRifleFrame",Scope=false,Names=new[]{"Marauder","Huszar","Hornet","Chimera"},Calibers=new[]{"762 86","86 9","762 86 9","86 9"}},
                new {Recipe="coo",Frame="SniperFrame",Scope=true,Names=new[]{"Corsair","Harbinger","Reaper","Spearhead"},Calibers=new[]{"762 86 127","86 127","762 86","762"}}})
                for(int i=0;i<4;i++)foreach(var caliber in family.Calibers[i].Split(' '))
                    add(MakeWeapon(family.Recipe,family.Frame+(i+1),caliber,family.Scope,40),null,family.Names[i]);
            rows.AddRange(KnifeRows());
            foreach(var recipe in AdditionalRecipes().Where(r=>r.Item1!="dqx"))
            {
                try
                {
                    var weapon=MakeAdditional(recipe,40);
                    if(weapon!=null)add(weapon,null,"additional");
                }
                catch(Exception e){skipped.Add("craft "+recipe.Item1+": "+e.GetBaseException().Message);}
            }
            return Json(new {ok=true,suite="catalog",build="c76248ff1082ce852fbcec25349cd2e15a80696bcee3f1b7e1d74bb19daa8a7c",results=rows,skipped=skipped});
        }
    }
}
