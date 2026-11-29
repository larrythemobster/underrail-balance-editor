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
            var rows=new List<object>();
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
                rows.Add(new {path,focused,bonus,category=M(T("bke"),"e").Invoke(def,null).ToString(),subtype=M(T("bke"),"ae").Invoke(def,null)?.ToString()});
            }
            var reck=Activator.CreateInstance(T("dfb"));var actor2=Activator.CreateInstance(T("efk"));
            var mods=(IList)M(T("dfb"),"cy",T("efk")).Invoke(reck,new[]{actor2});
            return Json(new {ok=true,suite="feat-effects",actions=actionCases,sharpshooter=rows,sharpshooterDescription=M(T("b03"),"at").Invoke(Activator.CreateInstance(T("b03")),null),recklessnessDescription=M(T("dfb"),"at").Invoke(reck,null),recklessnessEffects=mods.Cast<object>().Select(x=>M(x.GetType(),"b2").Invoke(x,null)).ToArray(),originalSharpshooter=T("b03").GetField("a",BindingFlags.Public|BindingFlags.Static|BindingFlags.DeclaredOnly).GetValue(null)});
        }
    }
}
