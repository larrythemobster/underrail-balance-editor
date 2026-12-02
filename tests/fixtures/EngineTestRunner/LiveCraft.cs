using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace UnderrailBalance.Testing
{
    public sealed partial class Runner
    {
        private static object LivePlayer()
        {
            if(testGameData==null)throw new InvalidOperationException("Disposable session required");
            var service=T("bpo").GetMethods(BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic).Single(m=>m.Name=="GetService"&&m.IsGenericMethodDefinition&&m.GetParameters().Length==0).MakeGenericMethod(T("cnk")).Invoke(null,null);
            var world=M(T("cnk"),"aqu").Invoke(service,null);
            if(world==null)throw new InvalidOperationException("Load disposable campaign first");
            var player=M(T("cyt"),"v").Invoke(world,null);
            if(player==null)throw new InvalidOperationException("No live player");
            return player;
        }
        private static string LiveCraft(bool seed)
        {
            var player=LivePlayer();
            var inventory=M(T("efk"),"m").Invoke(player,null);
            var list=(IList)M(T("dcw"),"z2").Invoke(inventory,null);
            if(seed)
            {
                M(T("e3q"),"b",typeof(Type)).Invoke(player,new object[]{T("ezh")});
                var skills=T("efk").GetProperty("Skills").GetValue(player,null);
                foreach(var name in new[]{"Mechanics","Electronics"})
                {
                    var skill=M(T("ech"),"a",typeof(string)).Invoke(skills,new object[]{name});
                    SetNativeStat(skill,100);
                    Map(0x0600AB54,"dd25a576738010e3f244f8593a3293a9b502fa8838669ec7f40e30ea62ad4a92","csn","a").Invoke(skill,new object[]{player,(int?)100});
                }
                var load=Map(0x06002f06,"f52076103604d3449ee9a0063df407c930b7d00594ebd01c32ed349ebeb593b4","zp","a");
                foreach(var name in new[]{"PistolFrame1","Barrel5","LaserSight","ExtendedPistolMagazine","RapidReloader","SmartModule","Silencer"})
                {
                    var item=load.Invoke(null,new object[]{"Weapons\\"+name});
                    if(name=="PistolFrame1")T("fv").GetProperty("QualityLevel").SetValue(item,40,null);
                    M(T("dcw"),"z3",T("coh"),typeof(bool)).Invoke(inventory,new[]{item,(object)false});
                }
            }
            var definition=T("coh").GetProperty("Definition");
            var rows=list.Cast<object>().Select(item=>{
                var def=definition.GetValue(item,null);
                var properties=M(T("bk3"),"a7").Invoke(def,null);
                var parts=properties.GetType().GetProperty("Item").GetValue(properties,new object[]{"Components"}) as IList;
                return new {name=M(T("bk3"),"az").Invoke(def,null),id=M(T("coh"),"qe").Invoke(item,null).ToString(),model=M(T("bk3"),"a3").Invoke(def,null),components=parts==null?null:parts.Cast<object>().Select(c=>M(T("bk3"),"az").Invoke(definition.GetValue(c,null),null)).ToArray()};
            }).ToArray();
            return Json(new {ok=true,seed,rows});
        }
    }
}