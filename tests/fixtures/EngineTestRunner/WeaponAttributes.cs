using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

namespace UnderrailBalance.Testing
{
    public sealed partial class Runner
    {
        private static string WeaponAttributes()
        {
            var create=Map(0x06008903,"2230a9bcf0a95e8c3a1240312e5e019e83a57463edc021f1adc7995493823f6b","ez2","a");
            var ap=Map(0x06009cb1,"eba0a4450e4fc07dd013c97560170509b89da1bde7ff52674f3045577686149d","dcu","av");
            var tip=Map(0x0600bef2,"be029b6012a5dd66323e7d15c8a04001554976be4cbf4089e09c6890138abc01","cq4","g");
            var weapons=new List<Tuple<string,int,object>>();
            foreach(int q in new[]{20,40,60})
            {
                weapons.Add(Tuple.Create("Hawker",q,MakeWeapon("ezh","PistolFrame1","5",false,q)));
                weapons.Add(Tuple.Create("Jaguar",q,MakeWeapon("d81","SmgFrame1","5",false,q)));
                weapons.Add(Tuple.Create("Marauder",q,MakeWeapon("dp","AssaultRifleFrame1","762",false,q)));
                weapons.Add(Tuple.Create("Reaper",q,MakeWeapon("coo","SniperFrame3","762",true,q)));
            }
            foreach(var name in new[]{"Jackknife","SteelCrowbar","BoxingGloves","beretta99"})
                weapons.Add(Tuple.Create(name,0,create.Invoke(null,new object[]{"Weapons\\"+name})));
            var rows=new List<object>();
            foreach(var spec in weapons)
            {
                var weapon=spec.Item3;
                var def=T("coh").GetProperty("Definition").GetValue(weapon,null);
                Func<string> stored=()=>string.Join(" | ",((IList)game.ResolveMethod(0x06008973).Invoke(def,null)).Cast<object>().Select(x=>x.ToString()));
                string raw=stored();
                int rawAp=(int)game.ResolveMethod(0x0600898f).Invoke(def,null);
                foreach(int dex in new[]{5,10,15})
                {
                    var actor=Activator.CreateInstance(T("efk"));
                    var abilities=T("efk").GetProperty("BaseAbilities").GetValue(actor,null);
                    var stat=M(T("bn2"),"a",typeof(Type)).Invoke(abilities,new object[]{T("cwu")});
                    M(T("TimelapseVertigo.Rules.Characters.Stat`1").MakeGenericType(typeof(int)),"a",typeof(int)).Invoke(stat,new object[]{dex});
                    // Detached actors lack the normal world-driven stat refresh.
                    M(T("TimelapseVertigo.Rules.Characters.Stat`1").MakeGenericType(typeof(int)),"b",typeof(int)).Invoke(stat,new object[]{dex});
                    if((int)T("bn2").GetProperty("Dexterity").GetValue(abilities,null)!=dex)throw new InvalidOperationException("Dexterity setup failed.");
                    var defaults=(IDictionary)T("efk").GetProperty("DefaultWeapons").GetValue(actor,null);
                    foreach(var key in Enum.GetValues(defaults.GetType().GetGenericArguments()[0]))defaults[key]=weapon;
                    var offense=T("efk").GetProperty("Offense").GetValue(actor,null);
                    M(T("dcu"),"o").Invoke(offense,null);
                    var body=Activator.CreateInstance(T("ecs"));
                    tip.Invoke(null,new[]{body,weapon,null});
                    string tooltip=(string)M(T("ecs"),"a").Invoke(body,null);
                    rows.Add(new {name=spec.Item1,quality=spec.Item2,dexterity=dex,storedDamage=raw,storedAp=rawAp,calculatedAp=ap.Invoke(offense,null),
                        tooltip=string.Join(" | ",tooltip.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries).Where(x=>x.Contains("Damage:")||x.Contains("Base action points:")))});
                    if(stored()!=raw||(int)game.ResolveMethod(0x0600898f).Invoke(def,null)!=rawAp)throw new InvalidOperationException("Stored weapon changed.");
                }
            }
            return Json(new {ok=true,suite="weapon-attributes",results=rows});
        }
    }
}
