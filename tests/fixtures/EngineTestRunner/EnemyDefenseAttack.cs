using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace UnderrailBalance.Testing
{
    public sealed partial class Runner
    {
        private static string EnemyDefenseAttack()
        {
            if(testGameData==null)throw new InvalidOperationException("Disposable session required.");
            bool enabled=Environment.GetEnvironmentVariable("UBE_SIGHT_POWER_MODE")=="enabled";
            var p=LivePlayer();
            var flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
            var attack=Map(0x06009C59,"c1f2968e599977019ec88f2331f1c4ad588a1a9f73a2a13c0dff13e027bfafc8","nw","a");
            var ctx=Map(0x06009BED,"06cf362b8b3f71bbed747873e535d6065d1040440dfddc82b3bdd408b9837a29","bgg","b");
            var mechanical=Enum.Parse(T("TimelapseVertigo.Rules.Combat.DamageType"),"Mechanical");
            var electricity=Enum.Parse(T("TimelapseVertigo.Rules.Combat.DamageType"),"Electricity");
            var ammoType=T("TimelapseVertigo.Rules.Items.AmmoType");
            var def=T("efk").GetProperty("Defense");
            var rows=new List<object>();
            var npc=Activator.CreateInstance(T("efk"));
            int Amount(IList entries)=>entries==null?0:entries.Cast<object>().Sum(x=>(int)x.GetType().GetProperty("Amount").GetValue(x,null));
            foreach(var spec in new[]{
                new{label="player-attack",source=p,kind=mechanical,ammo="Caliber_86_Std",threshold=126,resistance=0.8},
                new{label="unmodified-caliber",source=p,kind=mechanical,ammo="Caliber_5_Std",threshold=126,resistance=0.8},
                new{label="threshold-only",source=p,kind=mechanical,ammo="Caliber_86_Std",threshold=126,resistance=0.0},
                new{label="resistance-only",source=p,kind=mechanical,ammo="Caliber_86_Std",threshold=0,resistance=0.8},
                new{label="npc-attack",source=npc,kind=mechanical,ammo="Caliber_86_Std",threshold=126,resistance=0.8},
                new{label="non-mechanical",source=p,kind=electricity,ammo="Caliber_86_Std",threshold=126,resistance=0.8},
                new{label="immune",source=p,kind=mechanical,ammo="Caliber_86_Std",threshold=0,resistance=1.0}})
            {
                var target=Activator.CreateInstance(T("efk"));
                var defense=def.GetValue(target,null);
                var stats=(IDictionary)T("nw").GetField("h",flags).GetValue(defense);
                stats.Clear();
                stats[spec.kind]=Activator.CreateInstance(T("du2"),new[]{spec.kind,(object)spec.threshold,spec.resistance});
                var healthField=T("nw").GetField("m",flags);
                var health=healthField.GetValue(defense);
                healthField.FieldType.GetMethod("zn").Invoke(health,new object[]{1410f});
                healthField.FieldType.GetMethod("zp").Invoke(health,new object[]{1410f});
                float before=(float)healthField.FieldType.GetMethod("zo").Invoke(health,null);
                if(before!=1410f)throw new InvalidOperationException("Health setup failed: "+before);
                var hit=Activator.CreateInstance(T("cwt"));
                void Set(string field,object value)=>T("cwt").GetField(field,flags).SetValue(hit,value);
                Set("b",true);Set("c",(bool?)true);Set("w",true);Set("l",true);Set("ah",true);
                Set("i",Activator.CreateInstance(T("ap9"),new[]{spec.source}));
                Set("x",Enum.Parse(ammoType,spec.ammo));
                ((IList)T("cwt").GetField("f",flags).GetValue(hit)).Add(Activator.CreateInstance(T("csk"),new[]{spec.kind,(object)157}));
                var result=attack.Invoke(defense,new[]{hit});
                var native=ctx.Invoke(null,new[]{Enum.Parse(ammoType,spec.ammo)});
                double dt=(double)((IDictionary)T("cn5").GetField("c",flags).GetValue(native))[spec.kind];
                double dr=(double)((IDictionary)T("cn5").GetField("d",flags).GetValue(native))[spec.kind];
                double factor=enabled&&ReferenceEquals(spec.source,p)&&Equals(spec.kind,mechanical)?0.5*(spec.ammo=="Caliber_86_Std"?0.75:1):1;
                int expected=157-Math.Min(157,Math.Max(Convert.ToInt32(spec.threshold*dt*factor),spec.resistance>=1?157:Convert.ToInt32(157*Math.Min(.95,spec.resistance*dr*factor))));
                float after=(float)healthField.FieldType.GetMethod("zo").Invoke(health,null);
                int dealt=Amount((IList)T("cru").GetField("a",flags).GetValue(result));
                if(before-after!=expected||dealt!=expected)throw new InvalidOperationException("Full native attack mismatch "+spec.label+" expected "+expected+" actual HP "+(before-after)+" reported "+dealt);
                rows.Add(new{spec.label,spec.ammo,before,after,dealt,expected});
            }
            var botRows=new List<object>();
            var load=M(T("hu"),"a",typeof(string));
            foreach(string ammoName in new[]{"Caliber_86_Std","Caliber_5_Std","Caliber_86_W2C"})
            {
                var character=load.Invoke(null,new object[]{@"machines\threadbot"});
                var aspect=M(T("esl"),"d").Invoke(character,null);
                var target=M(T("amc"),"aa").Invoke(aspect,null);
                var name=(string)T("efk").GetProperty("Name").GetValue(target,null);
                if(name!="Industrial Bot")throw new InvalidOperationException("Wrong bot "+name);
                M(T("efk"),"bl").Invoke(target,null);
                var defense=def.GetValue(target,null);
                var stats=(IDictionary)T("nw").GetField("h",flags).GetValue(defense);
                if(!stats.Contains(mechanical))throw new InvalidOperationException("Industrial Bot has no calculated mechanical defenses");
                var protection=stats[mechanical];
                int nativeThreshold=(int)M(T("du2"),"a").Invoke(protection,null);
                double nativeResistance=(double)M(T("du2"),"c").Invoke(protection,null);
                var hpField=T("nw").GetField("m",flags);
                var hp=hpField.GetValue(defense);
                float maximum=(float)hpField.FieldType.GetMethod("zm").Invoke(hp,null);
                hpField.FieldType.GetMethod("zp").Invoke(hp,new object[]{maximum});
                float before=(float)hpField.FieldType.GetMethod("zo").Invoke(hp,null);
                if(before<=157)throw new InvalidOperationException("Uninitialized bot health "+before);
                var hit=Activator.CreateInstance(T("cwt"));
                void Set(string field,object value)=>T("cwt").GetField(field,flags).SetValue(hit,value);
                Set("b",true);Set("c",(bool?)true);Set("w",true);Set("l",true);Set("ah",true);
                Set("i",Activator.CreateInstance(T("ap9"),new[]{p}));
                var ammo=Enum.Parse(ammoType,ammoName);Set("x",ammo);
                ((IList)T("cwt").GetField("f",flags).GetValue(hit)).Add(Activator.CreateInstance(T("csk"),new[]{mechanical,(object)157}));
                var native=ctx.Invoke(null,new[]{ammo});
                double dt=(double)((IDictionary)T("cn5").GetField("c",flags).GetValue(native))[mechanical];
                double dr=(double)((IDictionary)T("cn5").GetField("d",flags).GetValue(native))[mechanical];
                bool bypassImmunity=(bool)((IDictionary)T("cn5").GetField("f",flags).GetValue(native))[mechanical];
                double factor=enabled?0.5*(ammoName.StartsWith("Caliber_86_",StringComparison.Ordinal)?0.75:1):1;
                int expected=157-Math.Min(157,Math.Max(Convert.ToInt32(nativeThreshold*dt*factor),nativeResistance>=1&&!bypassImmunity?157:Convert.ToInt32(157*Math.Min(.95,nativeResistance*dr*factor))));
                var result=attack.Invoke(defense,new[]{hit});
                float after=(float)hpField.FieldType.GetMethod("zo").Invoke(hp,null);
                int dealt=Amount((IList)T("cru").GetField("a",flags).GetValue(result));
                if(before-after!=expected||dealt!=expected)throw new InvalidOperationException("Industrial Bot attack mismatch: "+ammoName+" HP "+before+" to "+after+" DR "+nativeResistance+" DT "+nativeThreshold+" expected "+expected+" actual "+dealt);
                botRows.Add(new{name,ammoName,nativeThreshold,nativeResistance,maximum,before,after,dealt,expected,blocked=157-dealt});
            }
            return Json(new{ok=true,suite="enemy-defense-attack",enabled,results=rows,bots=botRows});
        }
    }
}
