using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

namespace UnderrailBalance.Testing
{
    public sealed partial class Runner
    {
        private static string ExtendedWeaponAp()
        {
            if(testGameData==null)throw new InvalidOperationException("Disposable session required.");
            var create=Map(0x06008903,"2230a9bcf0a95e8c3a1240312e5e019e83a57463edc021f1adc7995493823f6b","ez2","a");
            var ap=Map(0x06009CB1,"eba0a4450e4fc07dd013c97560170509b89da1bde7ff52674f3045577686149d","dcu","av");
            var apply=M(T("d3e"),"a",T("ll"));
            var weapons=new Dictionary<string,object>();
            foreach(string name in new[]{"beretta99","mp5","ak","dragunov","xpbl\\rancor","needler","Jackknife"})
                weapons.Add(name,create.Invoke(null,new object[]{"Weapons\\"+name}));
            foreach(var spec in AdditionalRecipes().Where(s=>s.Item1=="cfm"||s.Item1=="dgl"))
                weapons.Add(string.Join("/",spec.Item3)+" "+spec.Item1,MakeAdditional(spec,40));
            foreach(var family in new[]{"bg","dmq","y","eg3"})
            {
                var item=AdditionalRecipes().Where(s=>s.Item1==family).Select(s=>MakeAdditional(s,40)).FirstOrDefault(w=>w!=null);
                weapons.Add("crafted "+family,item);
            }
            var load=Map(0x06002f06,"f52076103604d3449ee9a0063df407c930b7d00594ebd01c32ed349ebeb593b4","zp","a");
            var craft=Map(0x060097d2,"0232b5bdb256d2366484995aa3803ceb4452f85a26c0813065a98b2e588d6164","cwp","a");
            foreach(var model in new[]{1,2,3,4,5})
            foreach(var quality in new[]{20,40,60})
            foreach(var part in new[]{"plain","PneumaticReloader"})
            {
                var recipe=Activator.CreateInstance(T("bg"));
                var slots=(IDictionary)T("cwp").GetProperty("Slots").GetValue(recipe,null);
                var input=(IDictionary)Activator.CreateInstance(typeof(Dictionary<,>).MakeGenericType(typeof(string),T("coh")));
                foreach(string key in slots.Keys)input.Add(key,null);
                input["basicParts"]=load.Invoke(null,new object[]{"Weapons\\CrossbowParts"+model});
                T("fv").GetProperty("QualityLevel").SetValue(input["basicParts"],quality,null);
                if(part!="plain")input["enhancement1"]=load.Invoke(null,new object[]{"Weapons\\"+part});
                var result=craft.Invoke(recipe,new[]{null,input});
                if(!(bool)T("cfe").GetField("d").GetValue(result))throw new InvalidOperationException("Crossbow recipe failed");
                weapons.Add("crossbow "+model+" Q"+quality+" "+part,M(T("cfe"),"a").Invoke(result,null));
            }
            var rows=new List<object>();
            foreach(var pair in weapons)
            foreach(int dex in new[]{5,10,15})
            {
                var weapon=pair.Value;
                if(weapon==null)throw new InvalidOperationException("Missing "+pair.Key);
                var actor=Activator.CreateInstance(T("efk"));
                var abilities=T("efk").GetProperty("BaseAbilities").GetValue(actor,null);
                SetNativeStat(M(T("bn2"),"a",typeof(Type)).Invoke(abilities,new object[]{T("cwu")}),dex);
                var defaults=(IDictionary)T("efk").GetProperty("DefaultWeapons").GetValue(actor,null);
                foreach(var key in Enum.GetValues(defaults.GetType().GetGenericArguments()[0]))defaults[key]=weapon;
                var offense=T("efk").GetProperty("Offense").GetValue(actor,null);
                M(T("dcu"),"o").Invoke(offense,null);
                var def=T("coh").GetProperty("Definition").GetValue(weapon,null);
                int stored=(int)game.ResolveMethod(0x0600898f).Invoke(def,null);
                int before=(int)ap.Invoke(offense,null);
                var effects=(IList)M(T("dtc"),"cy",T("efk")).Invoke(Activator.CreateInstance(T("dtc")),new[]{actor});
                var context=Activator.CreateInstance(T("ll"),new[]{actor});
                foreach(var effect in effects)apply.Invoke(effect,new[]{context});
                rows.Add(new{name=pair.Key,dex,subtype=M(T("bke"),"ae").Invoke(def,null)?.ToString(),stored,before,after=(int)ap.Invoke(offense,null),effects=effects.Count});
            }
            return Json(new{ok=true,suite="extended-weapon-ap",rows});
        }
    }
}
