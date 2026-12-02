using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using HarmonyLib;

namespace UnderrailBalance.Testing
{
    public sealed partial class Runner
    {
        private static string ClientFeedback()
        {
            var rows=new List<object>();
            var create=Map(0x06008903,"2230a9bcf0a95e8c3a1240312e5e019e83a57463edc021f1adc7995493823f6b","ez2","a");
            var tip=Map(0x0600BEF2,"be029b6012a5dd66323e7d15c8a04001554976be4cbf4089e09c6890138abc01","cq4","g");
            var ap=Map(0x06009CB1,"eba0a4450e4fc07dd013c97560170509b89da1bde7ff52674f3045577686149d","dcu","av");
            var flags=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static;
            var plugin=AppDomain.CurrentDomain.GetAssemblies().Single(a=>a.GetName().Name=="UnderrailBalance.Plugin");
            foreach(int dex in new[]{5,10,15})
            {
                var actor=Activator.CreateInstance(T("efk"));
                var abilities=T("efk").GetProperty("BaseAbilities").GetValue(actor,null);
                SetNativeStat(M(T("bn2"),"a",typeof(Type)).Invoke(abilities,new object[]{T("cwu")}),dex);
                var weapon=create.Invoke(null,new object[]{"Weapons\\beretta99"});
                var other=create.Invoke(null,new object[]{"Weapons\\beretta99"});
                var defaults=(IDictionary)T("efk").GetProperty("DefaultWeapons").GetValue(actor,null);
                foreach(var key in Enum.GetValues(defaults.GetType().GetGenericArguments()[0]))defaults[key]=weapon;
                var offense=T("efk").GetProperty("Offense").GetValue(actor,null);
                M(T("dcu"),"o").Invoke(offense,null);
                Func<object,object,string> tooltip=(item,owner)=>{
                    try { M(T("cq4"),"c").Invoke(null,null); } catch { return null; }
                    var body=Activator.CreateInstance(T("ecs"));
                    tip.Invoke(null,new[]{body,item,owner});
                    return (string)M(T("ecs"),"a").Invoke(body,null);
                };
                var calc=plugin.GetType("UnderrailBalance.Plugin.EffectiveApPlugin",true).GetMethod("Effective",flags);
                rows.Add(new {dex,actual=ap.Invoke(offense,null),effective=calc.Invoke(null,new[]{weapon,actor}),otherEffective=calc.Invoke(null,new[]{other,actor}),noActorEffective=calc.Invoke(null,new[]{weapon,null}),selected=tooltip(weapon,actor),other=tooltip(other,actor),noActor=tooltip(weapon,null)});
            }
            var tactic=Activator.CreateInstance(T("ezf"));
            var valid=Map(0x0600B5D5,"900b3d27300f2e54ccefd929f3a03d99f01c0a87676de59cf3f1f39bcdef24b7","ezf","hm");
            var candidate=Activator.CreateInstance(T("efk"));
            var context=Activator.CreateInstance(T("eoj"),new[]{candidate,null,null});
            var combat=T("efk").GetField("ao",flags);
            combat.SetValue(candidate,0d);
            var outside=valid.Invoke(tactic,new[]{context});
            combat.SetValue(candidate,1d);
            var inside=valid.Invoke(tactic,new[]{context});
            var cooldown=M(T("ezf"),"bq",T("cnm"),T("v5")).Invoke(tactic,new[]{null,Enum.ToObject(T("v5"),0)}) as IList;
            var respawnTarget=Map(0x060054B6,"5a586c2af2e16ed6ac8243bc44e2e873bd62e02df6acae60a12721fce4d19e40","bl1","a");
            bool patched=Harmony.GetPatchInfo(respawnTarget)?.Owners.Any(x=>x.Contains("respawn"))==true;
            var respawn=new List<object>();
            if(patched)
            {
                var due=plugin.GetType("UnderrailBalance.Plugin.RespawnPlugin",true).GetMethod("Due",flags);
                var template=T("c4k").GetField("a");
                var actorId=T("efk").GetField("b",flags);
                foreach(var id in new[]{"rathound_test","g_protected_test",null})
                {
                    var entity=Activator.CreateInstance(T("c5x"));
                    if(id!=null)
                    {
                        var aspect=Activator.CreateInstance(T("amc"),new[]{entity});
                        var actor=M(T("amc"),"aa").Invoke(aspect,null);
                        actorId.SetValue(actor,id);
                        var setter=T("b0b").GetMethods(flags).Single(m=>m.Name=="SetAspect"&&m.IsGenericMethodDefinition&&m.GetGenericArguments().Length==1&&m.GetParameters().Length==1).MakeGenericMethod(T("amc"));
                        setter.Invoke(entity,new[]{aspect});
                    }
                    var timer=FormatterServices.GetUninitializedObject(T("c4k"));
                    template.SetValue(timer,entity);
                    respawn.Add(new {id,notDue=due.Invoke(null,new[]{(object)false,timer}),due=due.Invoke(null,new[]{(object)true,timer})});
                }
            }
            return Json(new {ok=true,suite="client-feedback",rows,outside,inside,cooldown=T("cfd").GetField("b").GetValue(cooldown[0]),respawnPatched=patched,respawn});
        }
    }
}
