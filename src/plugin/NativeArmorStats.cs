using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.IO;
using System.Linq;
namespace UnderrailBalance.Plugin
{
    internal sealed class NativeArmorStats
    {
        internal readonly Type Armor,Range;
        internal readonly MethodInfo Resistances,Penalty,DamageType,Threshold,Resistance;
        internal readonly ConstructorInfo Constructor;
        internal NativeArmorStats(Module module)
        {
            Armor=module.Assembly.GetType("eya",true);Range=module.Assembly.GetType("du2",true);
            Resistances=SteamBuild.Verify(module,0x0600892E,"a4aa6475f8abc303c85a2b156de6f011f00e8fb79cb2c802614b25deadc241e7") as MethodInfo;
            Penalty=SteamBuild.Verify(module,0x0600892F,"42af23de113505e0cfddc41825ea05477100fe98d8f4c7eecdb9deab19818f22") as MethodInfo;
            DamageType=Range.GetMethod("b",Type.EmptyTypes);
            Threshold=Range.GetMethod("a",Type.EmptyTypes);
            Resistance=Range.GetMethod("c",Type.EmptyTypes);
            Constructor=Range.GetConstructor(new[]{DamageType.ReturnType,typeof(int),typeof(double)});
            if(Resistances.DeclaringType!=Armor||Resistances.ReturnType!=typeof(List<>).MakeGenericType(Range)||Penalty.DeclaringType!=Armor||Penalty.ReturnType!=typeof(double)||Threshold.ReturnType!=typeof(int)||Resistance.ReturnType!=typeof(double)||!DamageType.ReturnType.IsEnum||Constructor==null)
                throw new InvalidDataException("Unexpected armor stat mapping.");
        }
        internal object Catalog(object definition)
        {
            if(!Armor.IsInstanceOfType(definition))return null;
            return new {
                penalty=(double)Penalty.Invoke(definition,null),
                resistances=((IList)Resistances.Invoke(definition,null)).Cast<object>().Select(x=>new {
                    type=DamageType.Invoke(x,null).ToString(),threshold=(int)Threshold.Invoke(x,null),resistance=(double)Resistance.Invoke(x,null)
                }).ToArray()
            };
        }
    }

}
