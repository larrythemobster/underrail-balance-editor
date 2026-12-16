using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.IO;
using System.Web.Script.Serialization;
using BepInEx;

namespace UnderrailBalance.Testing
{
    public sealed partial class Runner
    {
        private static string ItemValue()
        {
            var context=T("bpo").GetMethods(BindingFlags.Public|BindingFlags.Static).Single(m=>m.Name=="GetServiceOrThrow"&&m.IsGenericMethodDefinition&&m.GetParameters().Length==0).MakeGenericMethod(T("cnk")).Invoke(null,null);
            var settings=T("d6f").GetField("g",BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.DeclaredOnly);
            var prior=settings.GetValue(context);
            if(prior==null)settings.SetValue(context,Activator.CreateInstance(settings.FieldType));
            try{return MeasureItemValue();}
            finally{settings.SetValue(context,prior);}
        }
        private static string MeasureItemValue()
        {
            var create=Map(0x06008903,"2230a9bcf0a95e8c3a1240312e5e019e83a57463edc021f1adc7995493823f6b","ez2","a");
            var tip=Map(0x0600BEF9,"d12d14d47ebe8851499aace406bcb4dc8f94d8e723e884ce3ec81924e704e61a","cq4","a");
            var basket=Map(0x06008890,"1bafd1b1ee20eb0558821346fc6a22c1bd0c00fed9019e77eb5a719bea148d57","e7a","a");
            var itemType=T("coh");var stacks=itemType.GetProperty("Stacks");var stored=itemType.GetProperty("ItemValue");var definition=itemType.GetProperty("Definition");
            var rows=new List<object>();
            foreach(var spec in new[]{
                new {name="ammo",path="Ammo\\Caliber_5_Std",count=20,damaged=false},
                new {name="hypo",path="Consumables\\Medicine\\HealthHypo",count=3,damaged=false},
                new {name="knife",path="Weapons\\Jackknife",count=1,damaged=false},
                new {name="damagedKnife",path="Weapons\\Jackknife",count=1,damaged=true},
                new {name="crowbar",path="Weapons\\SteelCrowbar",count=1,damaged=true},
                new {name="fixed",path="Consumables\\Food\\JonSSpecial",count=1,damaged=false},
                new {name="control",path="Ammo\\Caliber_762_Std",count=8,damaged=false},
                new {name="currency",path="Currency\\StygianCoin",count=37,damaged=false},
                new {name="rapid",path="Components\\Weapons\\RapidReloader",count=2,damaged=false},
                new {name="pneumatic",path="Components\\Weapons\\PneumaticReloader",count=1,damaged=false},
                new {name="frame0",path="Components\\Weapons\\PistolFrame1",count=1,damaged=false},
                new {name="frame40",path="Components\\Weapons\\PistolFrame1",count=1,damaged=false},
                new {name="frame100",path="Components\\Weapons\\PistolFrame1",count=1,damaged=false},
                new {name="calculated",path="Weapons\\XAL-001",count=1,damaged=false},
                new {name="zeroBase",path="Grenades\\PsimorphicBiocideGrenade",count=1,damaged=false},
                new {name="crafted",path="",count=1,damaged=false}})
            {
                var item=spec.path.Length==0?MakeWeapon("ezh","PistolFrame1","5",false,40):create.Invoke(null,new object[]{spec.path});
                if(item==null)throw new InvalidOperationException("Missing test item "+spec.name);
                if(spec.name.StartsWith("frame",StringComparison.Ordinal))
                    T("fv").GetProperty("QualityLevel").SetValue(item,int.Parse(spec.name.Substring(5)),null);
                stacks.SetValue(item,spec.count,null);
                if(spec.damaged)itemType.GetProperty("Durability").SetValue(item,(double)(int)itemType.GetProperty("MaxDurability").GetValue(item,null)/2,null);
                var def=definition.GetValue(item,null);
                var id=(string)M(T("bk3"),"a5").Invoke(def,null);
                var body=Activator.CreateInstance(T("ecs"));
                tip.Invoke(null,new[]{body,item,(object)true,null,null});
                var lines=((string)M(T("ecs"),"a").Invoke(body,null)).Split('\r','\n');
                var typed=Array.CreateInstance(itemType,1);typed.SetValue(item,0);
                var accepted=new HashSet<string>{"currency.sc"};
                int Quote(float factor,HashSet<string> ids)=>(int)basket.Invoke(null,new object[]{typed,ids,factor});
                var basePrice=M(T("bk3"),"bf").Invoke(def,null);
                rows.Add(new {name=spec.name,raw=stored.GetValue(item,null),baseValue=basePrice,condition=itemType.GetProperty("Durability").GetValue(item,null),count=spec.count,
                    buy=Quote(1.25f,accepted),sell=Quote(.5f,accepted),accepted=Quote(1.25f,new HashSet<string>{id}),tooltip=Array.Find(lines,l=>l.Contains("Value:"))});
            }
            return Json(new {ok=true,suite="item-value",results=rows});
        }
    }
}
