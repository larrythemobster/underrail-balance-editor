using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace UnderrailBalance.Testing
{
    public sealed partial class Runner
    {
        private static string ZoneTransition(string command)
        {
            if(testGameData==null)throw new InvalidOperationException("Disposable session required.");
            var campaign=M(T("cnk"),"aqu").Invoke(SuperService("cnk"),null);
            var current=M(T("cyt"),"c").Invoke(campaign,null);
            if(command=="zone-current")
            {
                var entity=M(T("au2"),"b").Invoke(LivePlayer(),null);
                var zone=M(T("cnk"),"aqw").Invoke(SuperService("cnk"),null);
                bool arrived=zone!=null&&ReferenceEquals(zone,entity.GetType().GetProperty("Zone").GetValue(entity,null));
                return Json(new{ok=true,arrived,id=M(T("c2w"),"b").Invoke(current,null),
                    level=Convert.ToInt32(M(T("eir"),"d",T("c1a")).Invoke(null,new[]{zone})),
                    combat=M(T("d02"),"ahg").Invoke(SuperService("d02"),null)});
            }
            string id,entrance;
            switch(command)
            {
                case "zone-main": id="jye1";entrance="FromSlums";break;
                case "zone-prison": id="jye2";entrance="FromUpstairs";break;
                case "zone-elevator": id="jye3";entrance="FromNorth";break;
                default:throw new InvalidOperationException(command);
            }
            var destination=Activator.CreateInstance(T("c2w"),new object[]{id,entrance});
            var kind=T("TimelapseVertigo.Common.TimelapseWorkflows");
            var args=new object[]{destination,true,null,0,null,true,true,false};
            var work=M(T("dla"),"a",kind,typeof(object[])).Invoke(null,new[]{Enum.Parse(kind,"ChangeZone"),args});
            M(T("d4m"),"avp",T("btm")).Invoke(SuperService("d4m"),new[]{work});
            return Json(new{ok=true,id,entrance});
        }
        private static string ZoneCheck()
        {
            if(testGameData==null)throw new InvalidOperationException("Disposable session required.");
            var load=Map(0x06001153,"6add8b230e3b72f90a1e26a51cb832b9ce261025c95e3f3b281705d4af49e52b","c1a","a");
            var display=Map(0x06005F3A,"235ec9eefd6e9e4e98f8787f4b8a2949e6feca2e4a2c165013a8ce8a7e41bcd0","eir","d");
            var faction=Map(0x06005F3D,"144c6f96d91c8a2496ac8d7622384ca64d310f7ef182328131d6b1c02c44fd0c","eir","a");
            var results=new List<object>();
            var root=(string)M(T("d5x"),"q").Invoke(null,null);
            var properties=T("c1a").GetProperty("CustomProperties");
            var get=properties.PropertyType.GetMethods().Single(m=>m.Name=="GetClassPropertyValue"&&m.GetParameters().Length==1).MakeGenericMethod(T("ck1"));
            foreach(string id in new[]{"jye1","jye2","jye3","jy1","StationAlpha-Level2","jye1"})
            {
                var zone=load.Invoke(null,new object[]{Path.Combine(root,id+".uz")});
                var settings=get.Invoke(properties.GetValue(zone,null),new object[]{"ZoneSecuritySettings"});
                var entries=settings==null?null:(IList)M(T("ck1"),"a").Invoke(settings,null);
                int Raw()=>entries==null?0:entries.Cast<object>().Select(e=>Convert.ToInt32(T("esz").GetProperty("ControlLevel").GetValue(e,null))).DefaultIfEmpty().Max();
                int Query(string name)=>Convert.ToInt32(faction.Invoke(null,new[]{zone,name}));
                var owner=entries!=null&&entries.Count!=0?(string)T("esz").GetProperty("FactionId").GetValue(entries[0],null):"protectorate_junkyard_prison";
                int before=Raw(),effective=Convert.ToInt32(display.Invoke(null,new[]{zone})),level=Query(owner),other=Query("unrelated");
                if(before!=Raw())throw new InvalidOperationException("Zone records changed: "+id);
                results.Add(new{id,before,effective,owner,level,other});
            }
            return Json(new{ok=true,results});
        }
    }
}
