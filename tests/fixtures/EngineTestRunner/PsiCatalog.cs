using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Linq;

namespace UnderrailBalance.Testing
{
    public sealed partial class Runner
    {
        private static string PsiCatalog()
        {
            var baseType=T("c3n");var active=T("ce5");var aura=T("aoc");var arg=T("cnm");
            var rows=new List<object>();var errors=new List<string>();
            foreach(var ability in ((IEnumerable)M(T("dgk"),"b").Invoke(null,null)).Cast<object>())
            {
                var t=ability.GetType();if(!active.IsAssignableFrom(t)&&!aura.IsAssignableFrom(t))continue;
                try
                {
                    var name=baseType.GetProperty("LocalizedName").GetValue(ability,null);
                    var school=active.IsAssignableFrom(t)?active.GetProperty("School").GetValue(ability,null):M(aura,"ch").Invoke(ability,null);
                    var hi=t.GetMethod("hi",BindingFlags.Instance|BindingFlags.NonPublic,null,new[]{arg},null);
                    var cj=t.GetMethod("cj",BindingFlags.Instance|BindingFlags.NonPublic,null,new[]{arg},null);
                    var cd=M(t,"bq",arg,T("v5"));var codes=((IEnumerable)baseType.GetProperty("CooldownCodes").GetValue(ability,null)).Cast<string>().ToArray();
                    int? ap=null,finalAp=null;float? psi=null,finalPsi=null;object cooldown=null;
                    try{ap=(int)hi.Invoke(ability,new object[]{null});finalAp=(int)M(t,"afh",arg).Invoke(ability,new object[]{null});}catch{}
                    if(cj!=null)try{psi=(float)cj.Invoke(ability,new object[]{null});finalPsi=(float)M(active,"e",arg).Invoke(ability,new object[]{null});}catch{}
                    try{cooldown=((IEnumerable)cd.Invoke(ability,new object[]{null,Enum.ToObject(T("v5"),0)})).Cast<object>().Select(c=>new {key=T("cfd").GetField("a").GetValue(c),ms=T("cfd").GetField("b").GetValue(c)}).ToArray();}catch{}
                    rows.Add(new {id=t.Name,name,school=school.ToString(),ap,finalAp,psi,finalPsi,cd=cooldown,codes,hi=hi?.DeclaringType.Name,cj=cj?.DeclaringType.Name,afh=M(t,"afh",arg).DeclaringType.Name,bq=cd.DeclaringType.Name,aura=aura.IsAssignableFrom(t)});
                }catch(Exception e){errors.Add(t.Name+": "+e.GetBaseException().Message);}
            }
            return Json(new {ok=true,suite="psi-catalog",build="c76248ff1082ce852fbcec25349cd2e15a80696bcee3f1b7e1d74bb19daa8a7c",results=rows,errors});
        }
    }
}
