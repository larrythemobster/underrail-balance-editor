using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace UnderrailBalance.Testing
{
    public sealed partial class Runner
    {
        private static string KnifeAndEnergyAttributes()
        {
            if(testGameData==null)throw new InvalidOperationException("Disposable session required.");
            var ap=Map(0x06009CB1,"eba0a4450e4fc07dd013c97560170509b89da1bde7ff52674f3045577686149d","dcu","av");
            var ranged=Map(0x06009d2b,"443c6e14d06abc683f8ea39fd508fc34133acb8704963688d482685c5f834029","euf","a");
            var tip=Map(0x0600bef2,"be029b6012a5dd66323e7d15c8a04001554976be4cbf4089e09c6890138abc01","cq4","g");
            var rng=T("euf").GetFields(BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.DeclaredOnly).Single(f=>f.FieldType==typeof(Random));
            var old=rng.GetValue(null);
            var knives=new List<object>();var energy=new List<object>();
            object Actor(object weapon,string attribute,int value,bool feat=false,object existing=null)
            {
                var actor=existing??Activator.CreateInstance(T("efk"));
                var abilities=T("efk").GetProperty("BaseAbilities").GetValue(actor,null);
                SetNativeStat(M(T("bn2"),"b",typeof(string)).Invoke(abilities,new object[]{attribute}),value);
                if(feat)
                {
                    var feats=T("efk").GetProperty("Feats").GetValue(actor,null);
                    if(!(bool)M(T("an2"),"d",typeof(Type)).Invoke(feats,new object[]{T("n4")}))throw new InvalidOperationException("High-Technicalities grant failed.");
                }
                var defaults=(IDictionary)T("efk").GetProperty("DefaultWeapons").GetValue(actor,null);
                foreach(var key in Enum.GetValues(defaults.GetType().GetGenericArguments()[0]))defaults[key]=weapon;
                var offense=T("efk").GetProperty("Offense").GetValue(actor,null);
                M(T("dcu"),"o").Invoke(offense,null);
                M(T("dcu"),"r").Invoke(offense,null);
                return actor;
            }
            try
            {
                foreach(var spec in AdditionalRecipes().Where(x=>x.Item1=="dqx"))
                foreach(int quality in new[]{20,40,80})
                {
                    var weapon=MakeAdditional(spec,quality);
                    var def=T("coh").GetProperty("Definition").GetValue(weapon,null);
                    var visual=(string)M(T("bk3"),"a3").Invoke(def,null);
                    var subtype=M(T("bke"),"ae").Invoke(def,null).ToString();
                    var body=Activator.CreateInstance(T("ecs"));tip.Invoke(null,new[]{body,weapon,null});
                    var tooltip=(string)M(T("ecs"),"a").Invoke(body,null);
                    foreach(int dex in new[]{5,13})
                    {
                        var actor=Actor(weapon,"Dexterity",dex);
                        var offense=T("efk").GetProperty("Offense").GetValue(actor,null);
                        var category=M(T("bke"),"e").Invoke(def,null);
                        var crit=(double)M(T("euf"),"a",T("efk"),category.GetType()).Invoke(null,new[]{actor,category});
                        if(Math.Abs(crit-(dex-5)*0.01)>0.00001)throw new InvalidOperationException("Unexpected native melee Dexterity critical modifier.");
                        double cached=(double)M(T("dcu"),"a0").Invoke(offense,null);
                        double baseChance=(double)M(T("bke"),"ai").Invoke(def,null);
                        if(Math.Abs(cached-baseChance-crit)>0.00001)throw new InvalidOperationException("Native cached critical chance mismatch.");
                        var selectedBody=Activator.CreateInstance(T("ecs"));tip.Invoke(null,new[]{selectedBody,weapon,actor});
                        var selectedTip=(string)M(T("ecs"),"a").Invoke(selectedBody,null);
                        if(!selectedTip.Contains("Effective critical chance"))throw new InvalidOperationException("Selected knife critical tooltip missing.");
                        knives.Add(new{visual,subtype,quality,dex,critBonus=crit,baseCrit=baseChance,cached,effectiveAp=ap.Invoke(offense,null),tooltip,selectedTip});
                    }
                }
                foreach(var spec in AdditionalRecipes().Where(x=>x.Item1=="cfm"))
                foreach(int intelligence in new[]{5,13})
                foreach(bool feat in new[]{false,true})
                {
                    var weapon=MakeAdditional(spec,40);
                    var entity=Activator.CreateInstance(T("c5x"));
                    var aspect=Activator.CreateInstance(T("amc"),new[]{entity});
                    var actor=Actor(weapon,"Intelligence",intelligence,feat,M(T("amc"),"aa").Invoke(aspect,null));
                    var target=Activator.CreateInstance(T("efk"));
                    var modifiers=Map(0x0600741c,"316694b5ffc8fefe44f7d737958c01ccc8d11a1e9798fdde890a9c98b9fb774b","awq","a").Invoke(null,new[]{aspect,null,weapon,null});
                    double bonus=(double)T("cmn").GetField("b").GetValue(modifiers);
                    if(Math.Abs(bonus-(feat?(intelligence-5)*0.08:0.0))>0.00001)throw new InvalidOperationException("Native energy attack modifier mismatch: "+bonus);
                    var selectedBody=Activator.CreateInstance(T("ecs"));tip.Invoke(null,new[]{selectedBody,weapon,actor});
                    var selectedTip=(string)M(T("ecs"),"a").Invoke(selectedBody,null);
                    if(selectedTip.Contains("High-Technicalities damage bonus")!=feat)throw new InvalidOperationException("High-Technicalities tooltip mismatch.");
                    rng.SetValue(null,new Random(333));
                    var result=ranged.Invoke(null,new object[]{actor,target,3.0,modifiers,-10.0,1.0,false,Enum.Parse(T("TimelapseVertigo.Rules.Items.AmmoType"),"Energy"),false,1.0,true,weapon,null,false,0.5});
                    if(!(bool)T("cwt").GetField("b").GetValue(result)||(bool)T("cwt").GetField("e").GetValue(result))throw new InvalidOperationException("Expected noncritical hit.");
                    var damage=((IEnumerable)T("cwt").GetField("f").GetValue(result)).Cast<object>().Select(x=>new{type=x.GetType().GetProperty("DamageType").GetValue(x,null).ToString(),amount=x.GetType().GetProperty("Amount").GetValue(x,null)}).ToArray();
                    energy.Add(new{emitter=spec.Item3[1],intelligence,feat,nativeAttackBonus=bonus,damage,selectedTip});
                }
            }
            finally{rng.SetValue(null,old);}
            return Json(new{ok=true,suite="knife-energy-attributes",knives,energy});
        }
    }
}
