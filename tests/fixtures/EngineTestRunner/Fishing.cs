using System;
using System.Reflection;
using System.Runtime.Serialization;
using System.Linq;
namespace UnderrailBalance.Testing
{
    public sealed partial class Runner
    {
        private static string Fishing()
        {
            var type=T("ag4");
            var timer=type.GetField("i",BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.DeclaredOnly);
            if(timer==null||timer.FieldType!=typeof(double))throw new InvalidOperationException("Unexpected fishing timer.");
            var rod=FormatterServices.GetUninitializedObject(type);
            var wait=Map(0x06006C1A,"353febccb80e624cd35eb9a426105a7ec955f34aa5112275550281776c8012c8","ag4","h");
            var reel=Map(0x06006C1B,"6c4a0385f1d6a7cb12cba82677aa27045d1700cd3269ce2a379ab2fc6c2b17bf","ag4","g");
            var rows=new[]{wait,reel}.Select(method=>{
                var samples=Enumerable.Range(0,128).Select(_=>{method.Invoke(rod,null);return (double)timer.GetValue(rod);}).ToArray();
                return new {name=method.Name,count=samples.Length,min=samples.Min(),max=samples.Max(),mean=samples.Average()};
            }).ToArray();
            return Json(new {ok=true,suite="fishing",results=rows});
        }
    }
}
