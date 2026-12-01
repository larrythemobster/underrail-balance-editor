using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace UnderrailBalance.Testing
{
    public sealed partial class Runner
    {
        private static string FeatEffectsCheck()
        {
            var actionCases=new List<object>();
            foreach(var spec in new[]{new {feat="avk",action="e77",key="SAt.AimedShot"},new {feat="elo",action="uw",key="SAt.RapidFire"},new {feat="cld",action="d5j",key="SAt.PointShot"}})
            {
                var feat=Activator.CreateInstance(T(spec.feat));
                var action=Activator.CreateInstance(T(spec.action));
                var list=(IList)M(T(spec.action),"bq",T("cnm"),T("v5")).Invoke(action,new object[]{null,Enum.ToObject(T("v5"),0)});
                var own=list.Cast<object>().Single(c=>(string)T("cfd").GetField("a").GetValue(c)==spec.key);
                var duration=(int)T("cfd").GetField("b").GetValue(own);
                object cost=null;
                if(spec.feat=="elo")cost=T("uw").GetMethod("cl",BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.DeclaredOnly).Invoke(action,new object[]{null});
                if(spec.feat=="cld")cost=T("d5j").GetMethod("a",BindingFlags.NonPublic|BindingFlags.Static|BindingFlags.DeclaredOnly,null,new[]{T("cnm")},null).Invoke(null,new object[]{null});
                actionCases.Add(new {feat=spec.feat,duration,cost,description=M(T(spec.feat),"at").Invoke(feat,null)});
            }
            var create=Map(0x06008903,"2230a9bcf0a95e8c3a1240312e5e019e83a57463edc021f1adc7995493823f6b","ez2","a");
            var rows=new List<object>();var gunslingerRows=new List<object>();
            foreach(var path in new[]{"Weapons\\beretta99","Weapons\\ak","Weapons\\mp5","Weapons\\dragunov","Weapons\\needler","Weapons\\xpbl\\rancor","Weapons\\xphw\\gunslingerspistol","Weapons\\Jackknife"})
            foreach(bool focused in new[]{false,true})
            {
                var weapon=create.Invoke(null,new object[]{path});if(weapon==null)throw new InvalidOperationException("Missing "+path);
                var actor=Activator.CreateInstance(T("efk"));var offense=T("efk").GetProperty("Offense").GetValue(actor,null);
                var defaults=(IDictionary)T("efk").GetProperty("DefaultWeapons").GetValue(actor,null);
                foreach(var k in Enum.GetValues(defaults.GetType().GetGenericArguments()[0]))defaults[k]=weapon;
                M(T("dcu"),"o").Invoke(offense,null);
                T("dcu").GetField("f",BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.DeclaredOnly).SetValue(offense,focused?1d:0d);
                var feat=Activator.CreateInstance(T("b03"));
                var effects=(IList)M(T("b03"),"cy",T("efk")).Invoke(feat,new[]{actor});
                var bonus=effects.Count==0?0f:(float)M(T("dh6"),"c").Invoke(effects[0],null);
                var def=T("coh").GetProperty("Definition").GetValue(weapon,null);
                var category=M(T("bke"),"e").Invoke(def,null).ToString();
                var subtype=M(T("bke"),"ae").Invoke(def,null)?.ToString();
                rows.Add(new {path,focused,bonus,category,subtype});
                if(!focused)
                {
                    var ap=M(T("dcu"),"av");var initiative=M(T("dcu"),"ay");
                    int beforeAp=(int)ap.Invoke(offense,null),beforeInitiative=(int)initiative.Invoke(offense,null);
                    var gunslinger=Activator.CreateInstance(T("dtc"));
                    var bonuses=(IList)M(T("dtc"),"cy",T("efk")).Invoke(gunslinger,new[]{actor});
                    var context=Activator.CreateInstance(T("ll"),new[]{actor});
                    foreach(var effect in bonuses)M(effect.GetType(),"in",T("ll")).Invoke(effect,new[]{context});
                    var appliedCategories=bonuses.Cast<object>().Where(e=>e.GetType()==T("bjo"))
                        .SelectMany(e=>((IEnumerable)M(T("bjo"),"a").Invoke(e,null)).Cast<object>()).Select(x=>x.ToString()).ToArray();
                    gunslingerRows.Add(new {path,category,subtype,beforeAp,afterAp=(int)ap.Invoke(offense,null),
                        beforeInitiative,afterInitiative=(int)initiative.Invoke(offense,null),effectCount=bonuses.Count,apCategories=appliedCategories});
                }
            }
            var reck=Activator.CreateInstance(T("dfb"));var actor2=Activator.CreateInstance(T("efk"));
            var mods=(IList)M(T("dfb"),"cy",T("efk")).Invoke(reck,new[]{actor2});
            var sprint=T("bbc");var sprintAction=Activator.CreateInstance(sprint);
            var sprintEffect=M(sprint,"a",T("cnm")).Invoke(null,new object[]{null});
            var sprintCooldown=(IList)M(sprint,"bq",T("cnm"),T("v5")).Invoke(sprintAction,new object[]{null,Enum.ToObject(T("v5"),0)});
            var sprintReport=new {movement=M(sprint,"b",T("cnm")).Invoke(null,new object[]{null}),duration=M(T("els"),"q").Invoke(sprintEffect,null),cooldown=(int)T("cfd").GetField("b").GetValue(sprintCooldown[0]),description=M(T("alw"),"at").Invoke(Activator.CreateInstance(T("alw")),null)};
            var pack=Activator.CreateInstance(T("bnj"));var packEffects=(IList)M(T("bnj"),"cy",T("efk")).Invoke(pack,new[]{actor2});
            var packReport=new {capacity=M(T("dts"),"c").Invoke(packEffects[0],null),description=M(T("bnj"),"at").Invoke(pack,null)};
            var nimble=Activator.CreateInstance(T("enb"));var nimbleEffects=(IList)M(T("enb"),"cy",T("efk")).Invoke(nimble,new[]{actor2});
            var nimbleReport=new {penalty=M(T("d91"),"b").Invoke(nimbleEffects[0],null),dodge=M(T("dh6"),"c").Invoke(nimbleEffects[1],null),evasion=M(T("dh6"),"c").Invoke(nimbleEffects[2],null),description=M(T("enb"),"at").Invoke(nimble,null)};
            return Json(new {ok=true,suite="feat-effects",sprint=sprintReport,packRathound=packReport,nimble=nimbleReport,actions=actionCases,gunslinger=gunslingerRows,sharpshooter=rows,sharpshooterDescription=M(T("b03"),"at").Invoke(Activator.CreateInstance(T("b03")),null),recklessnessDescription=M(T("dfb"),"at").Invoke(reck,null),recklessnessEffects=mods.Cast<object>().Select(x=>M(x.GetType(),"b2").Invoke(x,null)).ToArray(),originalSharpshooter=T("b03").GetField("a",BindingFlags.Public|BindingFlags.Static|BindingFlags.DeclaredOnly).GetValue(null)});
        }
    }
}
