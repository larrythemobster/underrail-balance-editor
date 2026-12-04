using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;

namespace UnderrailBalance.Testing
{
    public sealed partial class Runner
    {
        private static object SuperService(string type)
        {
            return T("bpo").GetMethods(BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static)
                .Single(m=>m.Name=="GetServiceOrThrow"&&m.IsGenericMethodDefinition&&m.GetParameters().Length==0)
                .MakeGenericMethod(T(type)).Invoke(null,null);
        }
        private static string SuperCampaignWorkflow(string command)
        {
            if(testGameData==null)throw new InvalidOperationException("Disposable session required.");
            var service=SuperService("cnk");
            string name=command=="super-campaign-load-seed"?"super-seed":"super-string-campaign";
            object[] args;
            string workflow;
            if(command=="super-campaign-save"){
                if(!(bool)M(T("cnk"),"arh").Invoke(service,null))throw new InvalidOperationException("Native save unavailable.");
                M(T("d6f"),"arg",typeof(string),typeof(bool),typeof(bool)).Invoke(service,new object[]{name,false,true});
                return Json(new{ok=true,workflow="NativeSaveGame",name});
            }else{
                var available=(IEnumerable)M(T("cnk"),"arm").Invoke(service,null);
                var info=available.Cast<object>().Single(x=>(string)M(T("a3r"),"c").Invoke(x,null)==name);
                args=new[]{info};
                workflow="LoadGameFromMainMenu";
            }
            var kind=T("TimelapseVertigo.Common.TimelapseWorkflows");
            var work=M(T("dla"),"a",kind,typeof(object[])).Invoke(null,new[]{Enum.Parse(kind,workflow),args});
            M(T("d4m"),"avp",T("btm")).Invoke(SuperService("d4m"),new[]{work});
            return Json(new{ok=true,workflow,name});
        }
        private static string SuperCampaignInventory(bool seed)
        {
            var player=LivePlayer();
            var inventory=M(T("efk"),"m").Invoke(player,null);
            var definition=T("coh").GetProperty("Definition");
            var tip=Map(0x0600bef2,"be029b6012a5dd66323e7d15c8a04001554976be4cbf4089e09c6890138abc01","cq4","g");
            var list=(IList)M(T("dcw"),"z2").Invoke(inventory,null);
            var dir=Path.Combine(testGameData,"Saves","super-string-items");
            var serializer=T("eoq");
            var reload=serializer.GetMethod("DeserializeFromBinary").MakeGenericMethod(T("coh"));
            var idsFile=Path.Combine(testGameData,"super-campaign-ids.txt");
            if(seed){
                var ids=new List<string>();
                foreach(string path in Directory.GetFiles(dir,"1-*.bin").OrderBy(x=>x)){
                    object item;
                    using(var file=File.OpenRead(path))item=reload.Invoke(null,new object[]{file,null,true,true});
                    ids.Add(M(T("coh"),"qe").Invoke(item,null).ToString());
                    M(T("dcw"),"z3",T("coh"),typeof(bool)).Invoke(inventory,new[]{item,(object)false});
                }
                if(ids.Count!=20)throw new InvalidOperationException("Expected 20 campaign test crossbows.");
                File.WriteAllLines(idsFile,ids.ToArray());
            }
            var wanted=new HashSet<string>(File.ReadAllLines(idsFile));
            var rows=new List<object>();
            foreach(var item in list.Cast<object>()){
                var id=M(T("coh"),"qe").Invoke(item,null).ToString();
                if(!wanted.Contains(id))continue;
                var def=definition.GetValue(item,null);
                var body=Activator.CreateInstance(T("ecs"));
                tip.Invoke(null,new[]{body,item,null});
                var s=(string)M(T("ecs"),"a").Invoke(body,null);
                var match=Regex.Match(s,@"Damage:\s*(\d+)-(\d+)\s*\(Mechanical\)");
                if(!match.Success)throw new InvalidOperationException("Missing damage tooltip.");
                var props=M(T("bk3"),"a7").Invoke(def,null);
                var components=props.GetType().GetProperty("Item").GetValue(props,new object[]{"Components"}) as IList;
                rows.Add(new {id,name=M(T("bk3"),"az").Invoke(def,null),visual=M(T("bk3"),"a3").Invoke(def,null),stored=((IList)game.ResolveMethod(0x06008973).Invoke(def,null))[0].ToString(),tooltip=match.Groups[1].Value+"-"+match.Groups[2].Value,components=components==null?null:components.Cast<object>().Select(c=>M(T("bk3"),"az").Invoke(definition.GetValue(c,null),null)).ToArray()});
            }
            if(rows.Count!=wanted.Count)throw new InvalidOperationException("Missing test weapon(s): "+rows.Count);
            return Json(new{ok=true,seed,results=rows});
        }
    }
}
