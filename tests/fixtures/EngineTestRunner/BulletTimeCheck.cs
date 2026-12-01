using System;
using System.Collections;
using System.Collections.Generic;

namespace UnderrailBalance.Testing
{
    public sealed partial class Runner
    {
        private static string BulletTimeCheck()
        {
            var create=Map(0x06008903,"2230a9bcf0a95e8c3a1240312e5e019e83a57463edc021f1adc7995493823f6b","ez2","a");
            var native=Map(0x06008D8B,"c29c9045a61bc29d1e21f5ef57bbc7564f3858c8434bebf93d0dc151ac5fbff0","ejr","in");
            var ap=Map(0x06009cb1,"eba0a4450e4fc07dd013c97560170509b89da1bde7ff52674f3045577686149d","dcu","av");
            var reduction=Map(0x0600B299,"7bf6ba3e1c19162096a7af0689fdcd36f3157e58d64955870da649fa22c60078","cyc","a");
            var rows=new List<object>();
            foreach(string path in new[]{"Weapons\\beretta99","Weapons\\mp5","Weapons\\ak","Weapons\\dragunov","Weapons\\xpbl\\rancor","Weapons\\needler","Weapons\\xphw\\gunslingerspistol","Weapons\\Jackknife"})
            foreach(int dex in new[]{5,10,15})
            {
                var weapon=create.Invoke(null,new object[]{path});
                if(weapon==null)throw new InvalidOperationException("Missing "+path);
                var actor=Activator.CreateInstance(T("efk"));
                var abilities=T("efk").GetProperty("BaseAbilities").GetValue(actor,null);
                SetNativeStat(M(T("bn2"),"a",typeof(Type)).Invoke(abilities,new object[]{T("cwu")}),dex);
                var defaults=(IDictionary)T("efk").GetProperty("DefaultWeapons").GetValue(actor,null);
                foreach(var k in Enum.GetValues(defaults.GetType().GetGenericArguments()[0]))defaults[k]=weapon;
                var offense=T("efk").GetProperty("Offense").GetValue(actor,null);
                M(T("dcu"),"o").Invoke(offense,null);
                int before=(int)ap.Invoke(offense,null);
                var multiplier=(double)reduction.Invoke(null,new object[]{null});
                var status=Activator.CreateInstance(T("c4x"),new object[]{multiplier});
                var effects=(IList)M(T("els"),"v").Invoke(status,null);
                if(effects.Count!=1||effects[0].GetType()!=T("ejr"))throw new InvalidOperationException("Unexpected Bullet Time effect.");
                var context=Activator.CreateInstance(T("ll"),new[]{actor});
                native.Invoke(effects[0],new[]{context});
                var def=T("coh").GetProperty("Definition").GetValue(weapon,null);
                rows.Add(new {path,dex,category=M(T("bke"),"e").Invoke(def,null).ToString(),subtype=M(T("bke"),"ae").Invoke(def,null)?.ToString(),before,after=(int)ap.Invoke(offense,null),factor=T("dcu").GetField("o").GetValue(offense)});
            }
            var cooldown=(IList)M(T("cyc"),"bq",T("cnm"),T("v5")).Invoke(Activator.CreateInstance(T("cyc")),new object[]{null,Enum.ToObject(T("v5"),0)});
            var healer=Activator.CreateInstance(T("efk"));
            var healEffects=(IList)M(T("b8s"),"cy",T("efk")).Invoke(Activator.CreateInstance(T("b8s")),new[]{healer});
            return Json(new {ok=true,suite="bullet-time",results=rows,reduction=reduction.Invoke(null,new object[]{null}),cooldown=T("cfd").GetField("b").GetValue(cooldown[0]),blitzAp=M(T("cn3"),"a",T("cnm")).Invoke(null,new object[]{null}),blitzCooldown=T("cfd").GetField("b").GetValue(((IList)M(T("cn3"),"bq",T("cnm"),T("v5")).Invoke(Activator.CreateInstance(T("cn3")),new object[]{null,Enum.ToObject(T("v5"),0)}))[0]),healing=M(T("b2g"),"a").Invoke(healEffects[0],null)});
        }
    }
}
