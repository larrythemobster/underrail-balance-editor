using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
namespace UnderrailBalance.Testing
{
    public sealed partial class Runner
    {
        private static string WorldFragments()
        {
            if(testGameData==null)return Error("Requires disposable game");
            var loader=Map(0x06002C63,"57943e41d4a897dce7f5481c80767eed1be5c49c5e42ddeb84cb72d504ec8125","a4i","d");
            loader.Invoke(null,null);
            var flags=BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public;
            var fragments=(IDictionary)T("a4i").GetField("b",flags).GetValue(null);
            var categories=(IDictionary)T("a4i").GetField("c",flags).GetValue(null);
            var dungeons=(IDictionary)T("a4i").GetField("d",flags).GetValue(null);
            var getService=T("bpo").GetMethods(flags).Single(m=>m.Name=="GetService"&&m.IsGenericMethodDefinition&&m.GetParameters().Length==0);
            var service=getService.MakeGenericMethod(T("cnk")).Invoke(null,null);
            var world=service==null?null:M(T("cnk"),"aqu").Invoke(service,null);
            var props=world==null?null:M(T("cyt"),"r").Invoke(world,null);
            var getFlag=props==null?null:props.GetType().GetMethods().Single(m=>m.Name=="GetPrimitivePropertyValue"&&m.IsGenericMethodDefinition&&m.GetParameters().Length==2).MakeGenericMethod(typeof(bool));
            Func<string,object> has=id=>props==null?null:getFlag.Invoke(props,new object[]{id,false});
            var rows=new List<object>();
            foreach(DictionaryEntry entry in fragments){
                var f=entry.Value;
                rows.Add(new {id=entry.Key,category=M(T("b58"),"q").Invoke(f,null),requiredDungeon=M(T("b58"),"o").Invoke(f,null),conflicts=M(T("b58"),"j").Invoke(f,null),enabled=has("frag_"+entry.Key),minDifficulty=M(T("b58"),"p").Invoke(f,null),maxDifficulty=M(T("b58"),"h").Invoke(f,null)});
            }
            var catRows=new List<object>();
            foreach(DictionaryEntry entry in categories){
                var f=entry.Value;
                var fields=f.GetType().GetFields(BindingFlags.Instance|BindingFlags.NonPublic);
                catRows.Add(new {id=entry.Key,values=fields.ToDictionary(x=>x.Name,x=>x.GetValue(f))});
            }
            var dunRows=new List<object>();
            foreach(DictionaryEntry entry in dungeons)dunRows.Add(new {id=entry.Key,enabled=has("dungeon_"+entry.Key)});
            return Json(new {ok=true,suite="world-fragments",activeWorld=world!=null,fragments=rows,categories=catRows,dungeons=dunRows});
        }
    }
}
