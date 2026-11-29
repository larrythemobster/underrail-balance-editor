using System;
using System.Collections.Generic;
using System.Reflection;
using System.Linq;
using System.Web.Script.Serialization;
namespace UnderrailBalance.Testing
{
    public sealed partial class Runner
    {
        private static string MerchantDirect()
        {
            var serializer=new JavaScriptSerializer();
            var load=Map(0x060029dc,"8ae6cee5278f8b43fa731f3d4fba9c913781cce02249b1a8061f71805b6b0b28","c8j","a");
            var getter=Map(0x060029ca,"64401ea56b49b4e354c5d758c19bf39115d0049ac2e8de86442f67539b621c55","p9","c");
            var field=T("p9").GetFields(BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.DeclaredOnly).Single(f=>f.FieldType==typeof(int?));
            var rows=new List<object>();
            foreach(var id in new[]{"bigbret","blaine","cc_derica","xpbl\\marcus","xpbl\\travelingmerchants\\electronics"})
            {
                var store=load.Invoke(null,new object[]{id});
                if(store==null)throw new InvalidOperationException("Missing store "+id);
                rows.Add(new {id,original=field.GetValue(store),restock=getter.Invoke(store,null),economy=serializer.DeserializeObject(Economy(id)),stock=serializer.DeserializeObject(Stock(id))});
            }
            return Json(new {ok=true,suite="merchant-direct",results=rows});
        }
    }
}
