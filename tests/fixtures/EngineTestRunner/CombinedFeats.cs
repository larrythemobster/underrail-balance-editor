using System;
using System.Collections;
using System.Collections.Generic;

namespace UnderrailBalance.Testing
{
    public sealed partial class Runner
    {
        private static string CombinedFeats()
        {
            if(Environment.GetEnvironmentVariable("UBE_NAMED_MATRIX_TEST")=="1")return NamedMatrix();
            if(Environment.GetEnvironmentVariable("UBE_EXTENDED_CRAFTING_TEST")=="1")return ExtendedCrafting();
            if(Environment.GetEnvironmentVariable("UBE_STEALTH_FEATS_TEST")=="1")return StealthFeats();
            if(Environment.GetEnvironmentVariable("UBE_LEVEL_CAP_TEST")=="1")return LevelCap();
            if(Environment.GetEnvironmentVariable("UBE_SCOPE_PRECISION_TEST")=="1")return ScopePrecision();
            if(Environment.GetEnvironmentVariable("UBE_EXTENDED_AP_TEST")=="1")return ExtendedWeaponAp();
            var create=Map(0x06008903,"2230a9bcf0a95e8c3a1240312e5e019e83a57463edc021f1adc7995493823f6b","ez2","a");
            var aggregate=Map(0x06009C6A,"fc560d7d33d1ff1fc070639575abe074a6787dfb3a9f7f81f8c7433cf19d4cc1","nw","a");
            var ap=Map(0x06009cb1,"eba0a4450e4fc07dd013c97560170509b89da1bde7ff52674f3045577686149d","dcu","av");
            var apply=M(T("d3e"),"a",T("ll"));
            var weapons=new List<object>();
            foreach(string name in new[]{"beretta99","mp5","ak","Jackknife"})
            foreach(int dex in new[]{5,10,15})
            {
                var actor=Activator.CreateInstance(T("efk"));
                var abilities=T("efk").GetProperty("BaseAbilities").GetValue(actor,null);
                SetNativeStat(M(T("bn2"),"a",typeof(Type)).Invoke(abilities,new object[]{T("cwu")}),dex);
                var weapon=create.Invoke(null,new object[]{"Weapons\\"+name});
                var defaults=(IDictionary)T("efk").GetProperty("DefaultWeapons").GetValue(actor,null);
                foreach(var k in Enum.GetValues(defaults.GetType().GetGenericArguments()[0]))defaults[k]=weapon;
                var offense=T("efk").GetProperty("Offense").GetValue(actor,null);
                M(T("dcu"),"o").Invoke(offense,null);
                var before=ap.Invoke(offense,null);
                var effects=(IList)M(T("dtc"),"cy",T("efk")).Invoke(Activator.CreateInstance(T("dtc")),new[]{actor});
                var context=Activator.CreateInstance(T("ll"),new[]{actor});
                foreach(var effect in effects)apply.Invoke(effect,new[]{context});
                weapons.Add(new {name,dex,before,after=ap.Invoke(offense,null),effects=effects.Count});
            }
            var armor=new List<object>();
            foreach(var spec in new[]{
                Tuple.Create("Leather armor",MakeAdditional(Tuple.Create("d82",new[]{"leather"},new[]{"Leather\\RathoundLeather"},1),40)),
                Tuple.Create("Metal armor",MakeAdditional(Tuple.Create("bdd",new[]{"metalPlate","carrier"},new[]{"MetalPlates\\Steel","Vest\\SturdyVest"},1),40)),
                Tuple.Create("BlastSuit",create.Invoke(null,new object[]{"Armor\\BlastSuit"}))})
            foreach(double condition in new[]{1d,.2d,0d})
            {
                var actor=Activator.CreateInstance(T("efk"));
                var defense=T("efk").GetProperty("Defense").GetValue(actor,null);
                var item=spec.Item2;
                var it=T("coh");
                it.GetProperty("Durability").SetValue(item,(int)it.GetProperty("MaxDurability").GetValue(item,null)*condition,null);
                M(T("nw"),"f").Invoke(defense,null);
                M(T("nw"),"b",typeof(double)).Invoke(defense,new object[]{0d});
                M(T("nw"),"c",typeof(int)).Invoke(defense,new object[]{100});
                M(T("nw"),"a",typeof(int)).Invoke(defense,new object[]{100});
                aggregate.Invoke(defense,new[]{item});
                var before=M(T("nw"),"aj").Invoke(defense,null);
                var effects=(IList)M(T("enb"),"cy",T("efk")).Invoke(Activator.CreateInstance(T("enb")),new[]{actor});
                var context=Activator.CreateInstance(T("ll"),new[]{actor});
                foreach(var effect in effects)apply.Invoke(effect,new[]{context});
                armor.Add(new {name=spec.Item1,condition,before,after=M(T("nw"),"aj").Invoke(defense,null),dodge=M(T("nw"),"v").Invoke(defense,null),evasion=M(T("nw"),"z").Invoke(defense,null)});
            }
            return Json(new {ok=true,suite="combined-feats",weapons,armor});
        }
    }
}
