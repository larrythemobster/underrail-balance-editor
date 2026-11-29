using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
namespace UnderrailBalance.Plugin
{
    internal static class PsiDamagePatch
    {
        private static readonly Dictionary<MethodBase,Dictionary<double,double>> Replacements=new Dictionary<MethodBase,Dictionary<double,double>>();
        internal static void Install(Harmony harmony,Module module,Dictionary<string,int> rules,List<MethodInfo> patched)
        {
            var arg=module.Assembly.GetType("cnm",true);
            var range=module.Assembly.GetType("a1q",true);
            var mappings=new[]{
                new {Id="dzs",Name="a",Token=0x0600B943,Hash="32f31ed026b62debee1cf7887461cfcd184a42b548c45a83ae229edafa5d74da"},
                new {Id="dxh",Name="b",Token=0x0600B96A,Hash="4d929db224ddb8bf4f4795ec89ffd64db1644f13be786ed153dd0b74b309aa2a"},
                new {Id="h7",Name="a",Token=0x0600B97E,Hash="8ae972127a75b1d8062d5ebc324128985d89ee17b2642e8b54381b4926e10cbf"},
                new {Id="c67",Name="a",Token=0x0600B993,Hash="71669f97febe03721e9a057e4a917009282a2fb53d6182cac75f3a6156dd140b"},
                new {Id="c5y",Name="a",Token=0x0600B8F1,Hash="9602c01b0164ccadf27b5ef2aaf6cc9d8fc3f08adc62adf9c4de7adcf0947eab"}
            };
            foreach(var mapping in mappings)
            {
                var values=new Dictionary<double,double>();
                foreach(var r in PsiRules.DamageRanges.Where(r=>r.Id==mapping.Id))
                {
                    int low=PsiRules.Value(rules,r,false),high=PsiRules.Value(rules,r,true);
                    if(low!=r.Low)values.Add(r.Low,low);
                    if(high!=r.High)values.Add(r.High,high);
                }
                if(values.Count==0)continue;
                var m=SteamBuild.Verify(module,mapping.Token,mapping.Hash) as MethodInfo;
                if(m==null||!m.IsStatic||m.Name!=mapping.Name||m.DeclaringType.FullName!=mapping.Id||m.ReturnType!=(mapping.Id=="h7"?typeof(List<>).MakeGenericType(range):range)||m.GetParameters().Length!=1||m.GetParameters()[0].ParameterType!=arg)
                    throw new InvalidDataException("Unexpected psi damage method.");
                Replacements.Add(m,values);
                patched.Add(m);
                harmony.Patch(m,transpiler:new HarmonyMethod(typeof(PsiDamagePatch).GetMethod("Rewrite",BindingFlags.NonPublic|BindingFlags.Static)));
            }
        }
        private static IEnumerable<CodeInstruction> Rewrite(IEnumerable<CodeInstruction> instructions,MethodBase __originalMethod)
        {
            var values=Replacements[__originalMethod];var seen=values.Keys.ToDictionary(x=>x,x=>0);
            var result=instructions.ToList();
            foreach(var i in result)
                if(i.opcode==OpCodes.Ldc_R8&&i.operand is double d&&values.TryGetValue(d,out double replacement))
                {seen[d]++;i.operand=replacement;}
            if(seen.Any(p=>p.Value!=1))throw new InvalidDataException("Unexpected number of psi base damage constants.");
            return result;
        }
    }
}
