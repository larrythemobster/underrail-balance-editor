using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace UnderrailBalance.Testing
{
    public sealed partial class Runner
    {
        private static string ArmorInteractions()
        {
            var create=Map(0x06008903,"2230a9bcf0a95e8c3a1240312e5e019e83a57463edc021f1adc7995493823f6b","ez2","a");
            var aggregate=Map(0x06009C6A,"fc560d7d33d1ff1fc070639575abe074a6787dfb3a9f7f81f8c7433cf19d4cc1","nw","a");
            var callbacks=new[]{
                Map(0x06009717,"8c05e1c0353fcb5d101e46a9bf68fa8440fa17739a0ab5ef4a667f5941cbdb32","d8j","ah7"),
                Map(0x06009734,"be14516da76c5eacead9da321cf44e4466faa04e809b5af9b46ee7088e1e2173","ctt","ah7"),
                Map(0x0600978C,"b69118cda5945f273483675769f73b2d9e426f88ca5a1028ab7fbfd58010383a","dwb","ah7"),
                Map(0x06009798,"33811d633ecbc28c52297294ad4bc15546cb1cd3dd92101fd4d296147c6b09be","eey","ah7")};
            var dtype=T("TimelapseVertigo.Rules.Combat.DamageType");
            var mechanical=Enum.Parse(dtype,"Mechanical");
            var subtype=T("TimelapseVertigo.Rules.Combat.WeaponSubtype");
            var ammoType=T("TimelapseVertigo.Rules.Items.AmmoType");
            var bullet=Enum.Parse(ammoType,"Caliber_5_Std");
            var shotgun=Enum.ToObject(ammoType,30001);
            var ammoMatch=M(T("eub"),"f",ammoType);
            var ammo=Enum.GetValues(ammoType).Cast<object>().First(x=>(bool)ammoMatch.Invoke(null,new[]{x}));
            var impact=T("TimelapseVertigo.Rules.Combat.ImpactSpeed");
            var condition=T("coh").GetProperty("Durability");
            var maximum=T("coh").GetProperty("MaxDurability");
            var items=new[]{
                Tuple.Create("BlastSuit",create.Invoke(null,new object[]{"Armor\\BlastSuit"})),
                Tuple.Create("Leather armor",MakeAdditional(Tuple.Create("d82",new[]{"leather"},new[]{"Leather\\RathoundLeather"},1),40)),
                Tuple.Create("Tactical vest",MakeAdditional(Tuple.Create("dn8",new[]{"carrierVest","ballisticPanel"},new[]{"Vest\\SturdyVest","BallisticPanels\\LaminatedFabric"},1),40)),
                Tuple.Create("Riot gear",MakeAdditional(Tuple.Create("cz2",new[]{"carrierVest","ballisticPanel"},new[]{"Vest\\SturdyVest","BallisticPanels\\LaminatedFabric"},1),40))};
            var rows=new List<object>();
            foreach(var spec in items)
            foreach(double fraction in new[]{1d,.2d,0d})
            {
                var item=spec.Item2;
                var def=T("coh").GetProperty("Definition").GetValue(item,null);
                var max=(int)maximum.GetValue(item,null);
                if(max<=0)throw new InvalidOperationException("Expected damageable armor "+spec.Item1);
                condition.SetValue(item,max*fraction,null);
                var actor=Activator.CreateInstance(T("efk"));
                var defense=T("efk").GetProperty("Defense").GetValue(actor,null);
                M(T("nw"),"f").Invoke(defense,null);
                M(T("nw"),"b",typeof(double)).Invoke(defense,new object[]{0d});
                aggregate.Invoke(defense,new[]{item});
                var dictionary=(IDictionary)M(T("nw"),"af").Invoke(defense,null);
                Func<object,object> read=x=>new {threshold=M(T("du2"),"a").Invoke(x,null),resistance=M(T("du2"),"c").Invoke(x,null)};
                var original=dictionary[mechanical];
                var raw=((IList)M(T("eya"),"i").Invoke(def,null)).Cast<object>().Single(x=>Equals(M(T("du2"),"b").Invoke(x,null),mechanical));
                var bonuses=new List<object>();
                if(fraction==1)
                foreach(var method in callbacks)
                {
                    var effect=Activator.CreateInstance(method.DeclaringType);
                    method.DeclaringType.GetField("a",BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.DeclaredOnly).SetValue(effect,1d);
                    var hit=Activator.CreateInstance(T("cwt"));
                    var flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
                    T("cwt").GetField("ae",flags).SetValue(hit,Enum.ToObject(subtype,200));
                    T("cwt").GetField("x",flags).SetValue(hit,method.DeclaringType.Name=="dwb"?ammo:method.DeclaringType.Name=="ctt"?shotgun:bullet);
                    T("cwt").GetField("h",flags).SetValue(hit,Enum.ToObject(impact,0));
                    T("cwt").GetField("z",flags).SetValue(hit,true);
                    var copy=(IDictionary)Activator.CreateInstance(dictionary.GetType());
                    foreach(DictionaryEntry entry in dictionary)copy.Add(entry.Key,entry.Value);
                    method.Invoke(effect,new object[]{copy,hit,item,actor});
                    bonuses.Add(new {type=method.DeclaringType.Name,applied=read(copy[mechanical])});
                }
                rows.Add(new {name=spec.Item1,condition=fraction,actualCondition=condition.GetValue(item,null),max,raw=read(raw),applied=read(original),bonuses});
            }
            return Json(new {ok=true,suite="armor-interactions",results=rows});
        }
    }
}
