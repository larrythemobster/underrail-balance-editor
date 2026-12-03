using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace UnderrailBalance.Testing
{
    public sealed partial class Runner
    {
        private static string QualityRegression()
        {
            var load=Map(0x06002f06,"f52076103604d3449ee9a0063df407c930b7d00594ebd01c32ed349ebeb593b4","zp","a");
            var quality=T("fv").GetProperty("QualityLevel");
            var damage=game.ResolveMethod(0x06008973);
            var flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.DeclaredOnly;
            var type=T("a64");
            var gen=Activator.CreateInstance(type);
            var item=load.Invoke(null,new object[]{"Weapons\\PistolFrame1"});
            quality.SetValue(item,40,null);
            type.GetField("b",flags).SetValue(gen,item);
            type.GetField("d",flags).SetValue(gen,true);
            T("y8").GetField("a",flags).SetValue(gen,30);
            T("y8").GetField("b",flags).SetValue(gen,30);
            var generate=type.GetMethod("a2",flags);
            var generated=new List<int>();
            for(int i=0;i<12;i++)
            {
                var list=(IList)generate.Invoke(gen,null);
                if(list.Count!=1||!T("fv").IsInstanceOfType(list[0]))throw new InvalidOperationException("Native generator did not produce a component.");
                var q=(int)quality.GetValue(list[0],null);
                if(q<234||q>246)throw new InvalidOperationException("Generated component quality outside expected range: "+q);
                if((int)quality.GetValue(item,null)!=40)throw new InvalidOperationException("Original component template was mutated.");
                generated.Add(q);
            }
            var rows=new List<object>();
            foreach(var model in new[]{new{Recipe="ezh",Frame="PistolFrame1",Caliber="5"},new{Recipe="dp",Frame="AssaultRifleFrame1",Caliber="86"}})
            foreach(int q in new[]{1,40,160,200,250,300})
            {
                var weapon=MakeWeapon(model.Recipe,model.Frame,model.Caliber,false,q);
                var definition=T("coh").GetProperty("Definition").GetValue(weapon,null);
                var ranges=(IList)damage.Invoke(definition,null);
                if(ranges.Count!=1)throw new InvalidOperationException("Unexpected weapon range.");
                var text=ranges[0].ToString();
                var match=System.Text.RegularExpressions.Regex.Match(text,@"^(\d+)-(\d+) Mechanical$");
                if(!match.Success||int.Parse(match.Groups[2].Value)<int.Parse(match.Groups[1].Value))throw new InvalidOperationException("Invalid damage at Q"+q);
                rows.Add(new{model=model.Frame,quality=q,damage=text,durability=T("coh").GetProperty("MaxDurability").GetValue(weapon,null)});
            }
            return Json(new{ok=true,suite="quality-regression",generated,results=rows});
        }
    }
}