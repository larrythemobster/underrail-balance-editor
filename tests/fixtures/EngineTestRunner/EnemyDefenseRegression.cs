using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace UnderrailBalance.Testing
{
    public sealed partial class Runner
    {
        private static string EnemyDefenseRegression()
        {
            bool enabled=Environment.GetEnvironmentVariable("UBE_SIGHT_POWER_MODE")=="enabled";
            var p=LivePlayer();
            var flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
            var attack=Map(0x06009C59,"c1f2968e599977019ec88f2331f1c4ad588a1a9f73a2a13c0dff13e027bfafc8","nw","a");
            var baseContext=Map(0x06009BED,"06cf362b8b3f71bbed747873e535d6065d1040440dfddc82b3bdd408b9837a29","bgg","b");
            var mitigation=Map(0x06009C72,"3d5066e1c168633cbc1765bae203d3aa28ede4c2e080558c1c750afbfab458d1","nw","a");
            var patch=Harmony.GetPatchInfo(attack);
            if((patch!=null&&patch.Owners.Contains("BepInEx.Plugin.underrailbalance.enemydefense"))!=enabled)throw new InvalidOperationException("Enemy defense patch state mismatch.");
            var plugin=AppDomain.CurrentDomain.GetAssemblies().Single(a=>a.GetType("UnderrailBalance.Plugin.EnemyDefensePlugin",false)!=null);
            var effective=plugin.GetType("UnderrailBalance.Plugin.EnemyDefensePlugin",true).GetMethod("EffectiveContext",BindingFlags.NonPublic|BindingFlags.Static).MakeGenericMethod(T("cn5"));
            var mechanical=Enum.Parse(T("TimelapseVertigo.Rules.Combat.DamageType"),"Mechanical");
            var electrical=Enum.Parse(T("TimelapseVertigo.Rules.Combat.DamageType"),"Electricity");
            var id=M(T("efk"),"be");
            if((Guid)id.Invoke(p,null)==Guid.Empty)throw new InvalidOperationException("Missing disposable player id.");
            var target=Activator.CreateInstance(T("efk"));
            var npc=Activator.CreateInstance(T("efk"));
            var def=T("efk").GetProperty("Defense");
            var ammoType=T("TimelapseVertigo.Rules.Items.AmmoType");
            var rows=new List<object>();
            foreach(string ammoName in new[]{"Caliber_86_Std","Caliber_86_W2C","Caliber_5_Std","Bolts"})
            foreach(var spec in new[]{
                new{label="enemy-resistance",threshold=0,resistance=0.8,kind=mechanical,source=p,victim=target,bypass=false},
                new{label="enemy-threshold",threshold=126,resistance=0.1,kind=mechanical,source=p,victim=target,bypass=false},
                new{label="enemy-both",threshold=126,resistance=0.8,kind=mechanical,source=p,victim=target,bypass=false},
                new{label="enemy-threshold-bypass",threshold=126,resistance=0.8,kind=mechanical,source=p,victim=target,bypass=true},
                new{label="enemy-immunity",threshold=0,resistance=1.0,kind=mechanical,source=p,victim=target,bypass=false},
                new{label="other-damage",threshold=126,resistance=0.8,kind=electrical,source=p,victim=target,bypass=false},
                new{label="npc-attacker",threshold=126,resistance=0.8,kind=mechanical,source=npc,victim=target,bypass=false},
                new{label="player-victim",threshold=126,resistance=0.8,kind=mechanical,source=npc,victim=p,bypass=false},
                new{label="player-self",threshold=126,resistance=0.8,kind=mechanical,source=p,victim=p,bypass=false}})
            {
                var ammo=Enum.Parse(ammoType,ammoName);
                var context=baseContext.Invoke(null,new[]{ammo});
                var dtField=T("cn5").GetField("c",flags);var drField=T("cn5").GetField("d",flags);var immunityField=T("cn5").GetField("f",flags);
                var originalDt=(IDictionary)dtField.GetValue(context);var originalDr=(IDictionary)drField.GetValue(context);
                double nativeDt=(double)originalDt[spec.kind],nativeDr=(double)originalDr[spec.kind];
                var hit=Activator.CreateInstance(T("cwt"));
                T("cwt").GetField("i",flags).SetValue(hit,Activator.CreateInstance(T("ap9"),new[]{spec.source}));
                T("cwt").GetField("x",flags).SetValue(hit,ammo);
                var defense=def.GetValue(spec.victim,null);
                var ctx=enabled?effective.Invoke(null,new[]{context,defense,hit}):context;
                double factor=enabled&&ReferenceEquals(spec.source,p)&&!ReferenceEquals(spec.victim,p)&&Equals(spec.kind,mechanical)?0.5*(ammoName.StartsWith("Caliber_86_",StringComparison.Ordinal)?0.75:1.0):1.0;
                var effectiveDt=(double)((IDictionary)dtField.GetValue(ctx))[spec.kind];
                var effectiveDr=(double)((IDictionary)drField.GetValue(ctx))[spec.kind];
                if(Math.Abs(effectiveDt-nativeDt*factor)>1e-8||Math.Abs(effectiveDr-nativeDr*factor)>1e-8)
                    throw new InvalidOperationException("Context scaling mismatch "+ammoName+" "+spec.label);
                if((double)originalDt[spec.kind]!=nativeDt||(double)originalDr[spec.kind]!=nativeDr)throw new InvalidOperationException("Shared ammunition context changed.");
                bool bypassImmunity=(bool)((IDictionary)immunityField.GetValue(ctx))[spec.kind];
                var hits=(IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(T("csk")));
                hits.Add(Activator.CreateInstance(T("csk"),new[]{spec.kind,(object)157}));
                var dict=(IDictionary)Activator.CreateInstance(typeof(Dictionary<,>).MakeGenericType(spec.kind.GetType(),T("du2")));
                dict.Add(spec.kind,Activator.CreateInstance(T("du2"),new[]{spec.kind,(object)spec.threshold,spec.resistance}));
                var args=new object[]{hits,dict,ctx,spec.bypass,null};
                var actual=(IList)mitigation.Invoke(defense,args);
                int Amount(IList entries)=>entries==null?0:entries.Cast<object>().Sum(x=>(int)x.GetType().GetProperty("Amount").GetValue(x,null));
                int blocked=Amount((IList)args[4]);int dealt=Amount(actual);
                int wantDt=spec.bypass?0:Convert.ToInt32(spec.threshold*nativeDt*factor);
                int wantDr=spec.resistance>=1&&!bypassImmunity?157:Convert.ToInt32(157*Math.Min(0.95,spec.resistance*nativeDr*factor));
                int expected=Math.Min(157,Math.Max(wantDt,wantDr));
                if(blocked!=expected||dealt!=157-expected)throw new InvalidOperationException("Native mitigation mismatch "+ammoName+" "+spec.label+" expected "+(157-expected)+" got "+dealt);
                rows.Add(new{ammoName,spec.label,raw=157,spec.threshold,spec.resistance,nativeDt,nativeDr,effectiveDt,effectiveDr,expectedBlocked=expected,blocked,dealt,bypassImmunity});
            }
            return Json(new{ok=true,suite="enemy-defense",enabled,results=rows});
        }
    }
}
