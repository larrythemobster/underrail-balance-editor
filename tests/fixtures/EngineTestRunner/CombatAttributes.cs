using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace UnderrailBalance.Testing
{
    public sealed partial class Runner
    {
        private static void SetNativeStat(object stat,int value)
        {
            var type=T("TimelapseVertigo.Rules.Characters.Stat`1").MakeGenericType(typeof(int));
            M(type,"a",typeof(int)).Invoke(stat,new object[]{value});
            M(type,"b",typeof(int)).Invoke(stat,new object[]{value});
            if((int)M(type,"f").Invoke(stat,null)!=value||(int)M(type,"g").Invoke(stat,null)!=value)
                throw new InvalidOperationException("Native stat setup failed.");
        }
        private static string CombatAttributes()
        {
            var create=Map(0x06008903,"2230a9bcf0a95e8c3a1240312e5e019e83a57463edc021f1adc7995493823f6b","ez2","a");
            var melee=Map(0x06009d27,"512e991ba69c5480b4db40da4df4c250de58abb740730e9bea782c271fd19f68","euf","a");
            var ranged=Map(0x06009d2b,"443c6e14d06abc683f8ea39fd508fc34133acb8704963688d482685c5f834029","euf","a");
            var accuracy=Map(0x06009d28,"5d717be9650693a53cb13181a9dd04fe34e09b24963cd974eefe9d9a3dc812b8","euf","a");
            var rng=T("euf").GetFields(BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.DeclaredOnly).Single(f=>f.FieldType==typeof(Random));
            var previous=rng.GetValue(null);
            var weapons=new[]{
                Tuple.Create("Jackknife","",create.Invoke(null,new object[]{"Weapons\\Jackknife"})),
                Tuple.Create("SteelCrowbar","",create.Invoke(null,new object[]{"Weapons\\SteelCrowbar"})),
                Tuple.Create("BoxingGloves","",create.Invoke(null,new object[]{"Weapons\\BoxingGloves"})),
                Tuple.Create("Hawker","5",MakeWeapon("ezh","PistolFrame1","5",false,40)),
                Tuple.Create("Marauder","762",MakeWeapon("dp","AssaultRifleFrame1","762",false,40))};
            var rows=new List<object>();
            try
            {
                foreach(var spec in weapons)
                foreach(int strength in new[]{5,10,15})
                foreach(int skill in new[]{0,50,100})
                {
                    var actor=Activator.CreateInstance(T("efk"));
                    var target=Activator.CreateInstance(T("efk"));
                    var abilities=T("efk").GetProperty("BaseAbilities").GetValue(actor,null);
                    SetNativeStat(M(T("bn2"),"a",typeof(Type)).Invoke(abilities,new object[]{T("d3m")}),strength);
                    var skills=T("efk").GetProperty("Skills").GetValue(actor,null);
                    SetNativeStat(M(T("ech"),"b",typeof(Type)).Invoke(skills,new object[]{T(spec.Item2==""?"jk":"ct7")}),skill);
                    var weapon=spec.Item3;
                    var defaults=(IDictionary)T("efk").GetProperty("DefaultWeapons").GetValue(actor,null);
                    foreach(var key in Enum.GetValues(defaults.GetType().GetGenericArguments()[0]))defaults[key]=weapon;
                    var offense=T("efk").GetProperty("Offense").GetValue(actor,null);
                    M(T("dcu"),"o").Invoke(offense,null);
                    var def=T("coh").GetProperty("Definition").GetValue(weapon,null);
                    string raw=string.Join(" | ",((IList)game.ResolveMethod(0x06008973).Invoke(def,null)).Cast<object>().Select(x=>x.ToString()));
                    object result;object hitChance=null;object skillPenalty=null;
                    rng.SetValue(null,new Random(22));
                    if(spec.Item2=="")
                        result=melee.Invoke(null,new object[]{actor,target,Activator.CreateInstance(T("cmn")),-10.0,true,1.0,weapon,false});
                    else
                    {
                        var ammo=Enum.Parse(T("TimelapseVertigo.Rules.Items.AmmoType"),"Caliber_"+spec.Item2+"_Std");
                        result=ranged.Invoke(null,new object[]{actor,target,3.0,Activator.CreateInstance(T("cmn")),-10.0,1.0,false,ammo,false,1.0,true,weapon,null,false,0.5});
                        var hit=accuracy.Invoke(null,new object[]{actor,target,3.0,1.0,false,ammo,false,1.0,Activator.CreateInstance(T("cmn")),weapon,skill});
                        hitChance=hit.GetType().GetField("a",BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance).GetValue(hit);
                        skillPenalty=hit.GetType().GetField("d",BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance).GetValue(hit);
                    }
                    if(!(bool)T("cwt").GetField("b").GetValue(result)||(bool)T("cwt").GetField("e").GetValue(result))
                        throw new InvalidOperationException("Expected noncritical forced hit.");
                    var damage=((IEnumerable)T("cwt").GetField("f").GetValue(result)).Cast<object>().Select(x=>new {type=x.GetType().GetProperty("DamageType").GetValue(x,null).ToString(),amount=x.GetType().GetProperty("Amount").GetValue(x,null)}).ToArray();
                    rows.Add(new {name=spec.Item1,strength,skill,raw,damage,hitChance,skillPenalty});
                }
            }
            finally{rng.SetValue(null,previous);}
            return Json(new {ok=true,suite="combat-attributes",results=rows});
        }
    }
}
