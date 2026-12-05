using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;

namespace UnderrailBalance.Testing
{
    public sealed partial class Runner
    {
        private static string ScopePrecision()
        {
            if(testGameData==null)throw new InvalidOperationException("Disposable session required.");
            var load=Map(0x06002f06,"f52076103604d3449ee9a0063df407c930b7d00594ebd01c32ed349ebeb593b4","zp","a");
            var craft=Map(0x060097d2,"0232b5bdb256d2366484995aa3803ceb4452f85a26c0813065a98b2e588d6164","cwp","a");
            var accuracy=Map(0x06009d28,"5d717be9650693a53cb13181a9dd04fe34e09b24963cd974eefe9d9a3dc812b8","euf","a");
            var rows=new List<object>();
            foreach(var scope in new[]{"Scope","AnatomicallyAwareScope","HighResolutionDigitalScope"})
            foreach(int quality in new[]{20,40,60})
            {
                var recipe=Activator.CreateInstance(T("dp"));
                var slots=(IDictionary)T("cwp").GetProperty("Slots").GetValue(recipe,null);
                var input=(IDictionary)Activator.CreateInstance(typeof(Dictionary<,>).MakeGenericType(typeof(string),T("coh")));
                foreach(string key in slots.Keys)input.Add(key,null);
                input["frame"]=load.Invoke(null,new object[]{"Weapons\\AssaultRifleFrame1"});
                input["barrel"]=load.Invoke(null,new object[]{"Weapons\\Barrel762"});
                T("fv").GetProperty("QualityLevel").SetValue(input["frame"],quality,null);
                input["enhancement1"]=load.Invoke(null,new object[]{"Weapons\\"+scope});
                var result=craft.Invoke(recipe,new[]{null,input});
                if(!(bool)T("cfe").GetField("d").GetValue(result))throw new InvalidOperationException("Scope recipe failed: "+scope);
                var weapon=M(T("cfe"),"a").Invoke(result,null);
                var def=T("coh").GetProperty("Definition").GetValue(weapon,null);
                var actor=Activator.CreateInstance(T("efk"));
                var target=Activator.CreateInstance(T("efk"));
                var defaults=(IDictionary)T("efk").GetProperty("DefaultWeapons").GetValue(actor,null);
                foreach(var k in Enum.GetValues(defaults.GetType().GetGenericArguments()[0]))defaults[k]=weapon;
                var offense=T("efk").GetProperty("Offense").GetValue(actor,null);
                M(T("dcu"),"o").Invoke(offense,null);
                M(T("dcu"),"aq").Invoke(offense,null);
                if(!(bool)M(T("dcu"),"af").Invoke(offense,null))throw new InvalidOperationException("Full focus not established");
                var skills=T("efk").GetProperty("Skills").GetValue(actor,null);
                SetNativeStat(M(T("ech"),"b",typeof(Type)).Invoke(skills,new object[]{T("ct7")}),30);
                var ammo=Enum.Parse(T("TimelapseVertigo.Rules.Items.AmmoType"),"Caliber_762_Std");
                var hit=accuracy.Invoke(null,new object[]{actor,target,7.0,1.0,false,ammo,false,0.65,Activator.CreateInstance(T("cmn")),weapon,30});
                var chance=hit.GetType().GetField("a",BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance).GetValue(hit);
                rows.Add(new{scope,quality,precision=game.ResolveMethod(0x06008993).Invoke(def,null),crit=game.ResolveMethod(0x06008980).Invoke(def,null),critBonus=game.ResolveMethod(0x06008982).Invoke(def,null),chance,appliedPrecision=hit.GetType().GetField("j",BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance).GetValue(hit)});
            }
            return Json(new{ok=true,suite="scope-precision",rows});
        }
    }
}

