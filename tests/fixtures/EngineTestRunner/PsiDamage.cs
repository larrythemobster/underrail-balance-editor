using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Linq;
namespace UnderrailBalance.Testing
{
    public sealed partial class Runner
    {
        private static Type psiInvocation;
        private static object Invocation(object actor)
        {
            if(psiInvocation==null)
            {
                var iface=T("cnm");var actorType=T("efk");
                var asm=AppDomain.CurrentDomain.DefineDynamicAssembly(new AssemblyName("DetachedPsiInvocation"),AssemblyBuilderAccess.Run);
                var type=asm.DefineDynamicModule("Fixture").DefineType("DetachedInvocation",TypeAttributes.Public);
                type.AddInterfaceImplementation(iface);
                var field=type.DefineField("Actor",actorType,FieldAttributes.Public);
                foreach(var m in iface.GetMethods())
                {
                    var method=type.DefineMethod(m.Name,MethodAttributes.Public|MethodAttributes.Virtual|MethodAttributes.Final,m.ReturnType,Type.EmptyTypes);
                    var il=method.GetILGenerator();
                    if(m.ReturnType==actorType){il.Emit(OpCodes.Ldarg_0);il.Emit(OpCodes.Ldfld,field);}
                    else il.Emit(OpCodes.Ldnull);
                    il.Emit(OpCodes.Ret);type.DefineMethodOverride(method,m);
                }
                psiInvocation=type.CreateType();
            }
            var obj=Activator.CreateInstance(psiInvocation);psiInvocation.GetField("Actor").SetValue(obj,actor);return obj;
        }
        private static string PsiDamage()
        {
            var rows=new List<object>();
            foreach(var s in new[]{
                new {Id="dzs",Name="a",Skill="dql",Token=0x0600B943,Hash="32f31ed026b62debee1cf7887461cfcd184a42b548c45a83ae229edafa5d74da"},
                new {Id="dxh",Name="b",Skill="fd",Token=0x0600B96A,Hash="4d929db224ddb8bf4f4795ec89ffd64db1644f13be786ed153dd0b74b309aa2a"},
                new {Id="h7",Name="a",Skill="rs",Token=0x0600B97E,Hash="8ae972127a75b1d8062d5ebc324128985d89ee17b2642e8b54381b4926e10cbf"},
                new {Id="c67",Name="a",Skill="rs",Token=0x0600B993,Hash="71669f97febe03721e9a057e4a917009282a2fb53d6182cac75f3a6156dd140b"},
                new {Id="c5y",Name="a",Skill="rs",Token=0x0600B8F1,Hash="9602c01b0164ccadf27b5ef2aaf6cc9d8fc3f08adc62adf9c4de7adcf0947eab"}
            })
            {
                var method=Map(s.Token,s.Hash,s.Id,s.Name);
                foreach(int n in new[]{0,20,80,140})
                {
                    var actor=Activator.CreateInstance(T("efk"));
                    var skills=T("efk").GetProperty("Skills").GetValue(actor,null);
                    var skill=M(T("ech"),"b",typeof(Type)).Invoke(skills,new object[]{T(s.Skill)});
                    if(skill==null)throw new InvalidOperationException("Missing detached skill "+s.Skill);
                    var stat=T("TimelapseVertigo.Rules.Characters.Stat`1").MakeGenericType(typeof(int));
                    M(stat,"a",typeof(int)).Invoke(skill,new object[]{n});
                    int effective=(int)M(T(s.Skill),"g").Invoke(skill,null);
                    var result=method.Invoke(null,new[]{Invocation(actor)});
                    var ranges=result is IList list?list.Cast<object>().ToArray():new[]{result};
                    rows.Add(new {id=s.Id,allocated=n,effective,damage=ranges.Select(x=>new {type=T("a1q").GetProperty("DamageType").GetValue(x,null).ToString(),min=T("a1q").GetProperty("LowerBoundary").GetValue(x,null),max=T("a1q").GetProperty("UpperBoundary").GetValue(x,null)}).ToArray()});
                }
            }
            return Json(new {ok=true,suite="psi-damage",results=rows});
        }
    }
}
