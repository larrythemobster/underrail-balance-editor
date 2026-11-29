using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace UnderrailBalance.Plugin
{
    internal static class FeatRequirements
    {
        private static readonly Dictionary<Type,Dictionary<int,Tuple<string,int>>> Rules=new Dictionary<Type,Dictionary<int,Tuple<string,int>>>();
        private static FieldInfo amount;
        private static readonly MethodInfo Clone=typeof(object).GetMethod("MemberwiseClone",BindingFlags.Instance|BindingFlags.NonPublic);
        internal static void Install(Harmony harmony,Module module,FeatSettings settings,List<MethodInfo> patched)
        {
            var a=module.Assembly;var feat=a.GetType("ai8",true);
            var requirement=a.GetType("awr",true).BaseType;
            if(requirement!=a.GetType("bap",true).BaseType)throw new InvalidDataException("Unexpected requirement base.");
            amount=requirement.GetFields(BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.DeclaredOnly).Single(f=>f.FieldType==typeof(int));
            var list=typeof(List<>).MakeGenericType(a.GetType("brl",true));
            foreach(var p in settings.Values.Where(p=>p.Key.StartsWith("feat.",StringComparison.Ordinal)))
            {
                var parts=p.Key.Split('.');
                var t=a.GetType(parts[1],true);
                if(t.IsAbstract||!feat.IsAssignableFrom(t)||t.GetConstructor(Type.EmptyTypes)==null)throw new InvalidDataException("Unknown feat type.");
                if(!Rules.TryGetValue(t,out var entries)){entries=new Dictionary<int,Tuple<string,int>>();Rules.Add(t,entries);}
                int index=int.Parse(parts[3],System.Globalization.CultureInfo.InvariantCulture);
                if(entries.ContainsKey(index))throw new InvalidDataException("Duplicate feat requirement index.");
                entries.Add(index,Tuple.Create(parts[2]=="ability"?"awr":"bap",p.Value));
            }
            foreach(var t in Rules.Keys)
            {
                var method=t.GetMethod("j0",BindingFlags.Instance|BindingFlags.Public|BindingFlags.DeclaredOnly,null,Type.EmptyTypes,null);
                if(method==null||method.ReturnType!=list||method.GetBaseDefinition().DeclaringType!=feat)throw new InvalidDataException("Unsupported feat requirement method: "+t.Name);
                patched.Add(method);
                harmony.Patch(method,postfix:new HarmonyMethod(typeof(FeatRequirements).GetMethod("Result",BindingFlags.Static|BindingFlags.NonPublic).MakeGenericMethod(list)){priority=Priority.Last});
            }
        }
        private static void Result<T>(object __instance,ref T __result) where T:class
        {
            if(!Rules.TryGetValue(__instance.GetType(),out var entries)||!(__result is IList list))return;
            var result=(IList)Activator.CreateInstance(list.GetType());foreach(var item in list)result.Add(item);
            foreach(var p in entries)
            {
                // Never change a nonnumeric prerequisite or a different requirement kind.
                if(p.Key>=list.Count||list[p.Key]==null||list[p.Key].GetType().FullName!=p.Value.Item1)continue;
                var clone=Clone.Invoke(list[p.Key],null);
                amount.SetValue(clone,p.Value.Item2);
                result[p.Key]=clone;
            }
            __result=(T)result;
        }
    }
}
