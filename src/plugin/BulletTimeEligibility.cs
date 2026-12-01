using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace UnderrailBalance.Plugin
{
    internal static class BulletTimeEligibility
    {
        private static MethodInfo category,subtype,conventional;
        private static readonly bool[] Selected=new bool[6];
        internal static readonly string[] Keys={"bulletTimePistols","bulletTimeSmgs","bulletTimeRifles","bulletTimeSnipers","bulletTimeShotguns","bulletTimeCrossbows"};
        internal static void Install(Harmony harmony,Module module,FeatSettings settings,List<MethodInfo> patched)
        {
            if(!Keys.Any(settings.Has))return;
            for(int i=0;i<Keys.Length;i++)Selected[i]=settings.Get(Keys[i],i==0?1:0)==1;
            var m=SteamBuild.Verify(module,0x06008D8B,"c29c9045a61bc29d1e21f5ef57bbc7564f3858c8434bebf93d0dc151ac5fbff0") as MethodInfo;
            var a=module.Assembly;
            var def=a.GetType("bke",true);
            var kind=a.GetType("TimelapseVertigo.Rules.Combat.WeaponSubtype",true);
            category=def.GetMethod("e",Type.EmptyTypes);
            subtype=a.GetType("euf",true).GetMethod("d",new[]{def});
            conventional=a.GetType("euf",true).GetMethod("g",new[]{kind});
            if(m==null||m.DeclaringType.FullName!="ejr"||m.Name!="in"||m.IsStatic||m.ReturnType!=typeof(void)||m.GetParameters().Length!=1||m.GetParameters()[0].ParameterType.FullName!="ll"||
                category==null||category.ReturnType.FullName!="btz"||subtype==null||Nullable.GetUnderlyingType(subtype.ReturnType)!=kind||conventional==null||conventional.ReturnType!=typeof(bool))
                throw new InvalidDataException("Unexpected Bullet Time eligibility mapping.");
            patched.Add(m);
            harmony.Patch(m,transpiler:new HarmonyMethod(typeof(BulletTimeEligibility).GetMethod(nameof(Rewrite),BindingFlags.NonPublic|BindingFlags.Static)));
        }
        internal static bool Eligible(object def)
        {
            if(def==null)return false;
            int k=Convert.ToInt32(category.Invoke(def,null));
            if(k<0||k>=Selected.Length||!Selected[k])return false;
            if(k!=0)return true;
            var s=subtype.Invoke(null,new[]{def});
            return s!=null&&(bool)conventional.Invoke(null,new[]{s});
        }
        private static IEnumerable<CodeInstruction> Rewrite(IEnumerable<CodeInstruction> instructions)
        {
            var code=instructions.ToList();
            int start=code.FindIndex(i=>i.opcode==OpCodes.Callvirt&&Equals(i.operand,category));
            int end=code.FindIndex(i=>i.opcode==OpCodes.Call&&Equals(i.operand,conventional));
            if(start<0||end<=start+2||end+1>=code.Count||code[start+1].opcode!=OpCodes.Brtrue||code[end+1].opcode!=OpCodes.Brfalse||
                !code.Last().labels.Contains((Label)code[start+1].operand)||!code.Last().labels.Contains((Label)code[end+1].operand)||code.Last().opcode!=OpCodes.Ret||!code.Skip(start+2).Take(end-start-1).Any(i=>Equals(i.operand,subtype))||
                code.Skip(start+2).Take(end-start).Any(i=>i.labels.Count!=0||i.blocks.Count!=0))
                throw new InvalidDataException("Unexpected Bullet Time gate shape.");
            code[start].opcode=OpCodes.Call;
            code[start].operand=typeof(BulletTimeEligibility).GetMethod(nameof(Eligible),BindingFlags.Static|BindingFlags.NonPublic);
            code[start+1].opcode=OpCodes.Brfalse;
            code.RemoveRange(start+2,end-start);
            return code;
        }
    }
}
