using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Linq;

namespace UnderrailBalance.Testing
{
    public sealed partial class Runner
    {
        private static string StealthFeats()
        {
            if(testGameData==null)throw new InvalidOperationException("Disposable session required.");
            var actorType=T("efk");
            var playerType=T("e3q");
            var accuracy=Map(0x06009d28,"5d717be9650693a53cb13181a9dd04fe34e09b24963cd974eefe9d9a3dc812b8","euf","a");
            var penalty=Map(0x0600B5E4,"ca506321ec732279207cce77cab20654efe0a77a65ea9d2a6ba02cb052c569dd","e5b","b");
            var retained=Map(0x0600B5E5,"d0ba04ff0a92b96a5c3695f90a6c54b8670be8c1f484999f9203311d7741330e","e5b","a");
            var apply=M(T("d3e"),"a",T("ll"));
            var load=Map(0x06002f06,"f52076103604d3449ee9a0063df407c930b7d00594ebd01c32ed349ebeb593b4","zp","a");
            var craft=Map(0x060097d2,"0232b5bdb256d2366484995aa3803ceb4452f85a26c0813065a98b2e588d6164","cwp","a");
            void Grant(object actor,string feat)
            {
                var feats=actorType.GetProperty("Feats").GetValue(actor,null);
                if(!(bool)M(T("an2"),"d",typeof(Type)).Invoke(feats,new object[]{T(feat)}))
                    throw new InvalidOperationException("Feat grant failed "+feat);
            }
            var detection=new List<object>();
            foreach(int perception in new[]{5,10,15})
            foreach(int level in new[]{1,15,30})
            foreach(bool has in new[]{false,true})
            {
                var actor=Activator.CreateInstance(playerType);
                actorType.GetProperty("Level").SetValue(actor,level,null);
                var abilities=actorType.GetProperty("BaseAbilities").GetValue(actor,null);
                // Native base ability type selected by enum rather than guessed names.
                var stat= M(T("bn2"),"b",typeof(string)).Invoke(abilities,new object[]{"Perception"});
                SetNativeStat(stat,perception);
                if(has)Grant(actor,"d52");
                M(actorType,"bl").Invoke(actor,null);
                int value=(int)actorType.GetProperty("Detection").GetValue(actor,null);
                M(actorType,"bl").Invoke(actor,null);
                if((int)actorType.GetProperty("Detection").GetValue(actor,null)!=value)
                    throw new InvalidOperationException("Detection accumulates on recalculation");
                detection.Add(new{perception,level,has,value});
            }
            var movement=new List<object>();
            foreach(bool has in new[]{false,true})
            foreach(float speed in new[]{1f,2f})
            {
                var actor=Activator.CreateInstance(playerType);
                if(has)Grant(actor,"c4y");
                actorType.GetProperty("MovementSpeed").SetValue(actor,speed,null);
                var context=Activator.CreateInstance(T("ll"),new[]{actor});
                apply.Invoke(Activator.CreateInstance(T("dfy")),new[]{context});
                movement.Add(new{has,speed,after=actorType.GetProperty("MovementSpeed").GetValue(actor,null),penalty=penalty.Invoke(null,new[]{actor}),retained=retained.Invoke(null,new[]{actor})});
            }
            var rows=new List<object>();
            foreach(int model in new[]{1,2,3,4,5})
            foreach(int quality in new[]{20,40,60})
            foreach(bool reflex in new[]{false,true})
            {
                var recipe=Activator.CreateInstance(T("bg"));
                var slots=(IDictionary)T("cwp").GetProperty("Slots").GetValue(recipe,null);
                var input=(IDictionary)Activator.CreateInstance(typeof(Dictionary<,>).MakeGenericType(typeof(string),T("coh")));
                foreach(string key in slots.Keys)input.Add(key,null);
                input["basicParts"]=load.Invoke(null,new object[]{"Weapons\\CrossbowParts"+model});
                T("fv").GetProperty("QualityLevel").SetValue(input["basicParts"],quality,null);
                if(reflex)input["enhancement1"]=load.Invoke(null,new object[]{"Weapons\\ReflexSight"});
                var result=craft.Invoke(recipe,new[]{null,input});
                if(!(bool)T("cfe").GetField("d").GetValue(result))throw new InvalidOperationException("Crossbow recipe failed");
                var weapon=M(T("cfe"),"a").Invoke(result,null);
                foreach(bool has in new[]{false,true})
                foreach(bool moved in new[]{false,true})
                {
                    var actor=Activator.CreateInstance(actorType);
                    var target=Activator.CreateInstance(actorType);
                    if(has)Grant(actor,"cbz");
                    var defaults=(IDictionary)actorType.GetProperty("DefaultWeapons").GetValue(actor,null);
                    foreach(var key in Enum.GetValues(defaults.GetType().GetGenericArguments()[0]))defaults[key]=weapon;
                    var offense=actorType.GetProperty("Offense").GetValue(actor,null);
                    M(T("dcu"),"o").Invoke(offense,null);
                    M(T("dcu"),moved?"ae":"aq").Invoke(offense,null);
                    var ammo=Enum.Parse(T("TimelapseVertigo.Rules.Items.AmmoType"),"Bolts");
                    var hit=accuracy.Invoke(null,new object[]{actor,target,7.0,1.0,false,ammo,false,0.65,Activator.CreateInstance(T("cmn")),weapon,30});
                    object Value(string key)=>hit.GetType().GetField(key,BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance).GetValue(hit);
                    rows.Add(new{model,quality,reflex,has,moved,chance=Value("a"),movePenalty=Value("c"),precision=Value("j")});
                }
            }
            return Json(new{ok=true,suite="stealth-feats",detection,movement,rows});
        }
    }
}
