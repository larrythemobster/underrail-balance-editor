using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;

namespace UnderrailBalance.Testing
{
    public sealed partial class Runner
    {
        private static string LevelCap()
        {
            if(testGameData==null)throw new InvalidOperationException("Disposable session required.");
            var cap=Map(0x0600AAAF,"ddf35915ef52e03d820c074165e4ecb794ee80b7be4cb32a9c3489e992055a37","c2h","a");
            var eligible=Map(0x0600AAAE,"ff7514b878b8a96d6c1b879d1e3acce05110164cbf46b55b66b00d2f36755fe0","c2h","a");
            var required=Map(0x0600AAAD,"7690b4970c1a8c55ac5d0ae3aa60e6bf5e705bb499243f2a1efb660445817f0d","c2h","a");
            var advance=Map(0x06002A71,"c2fb55774d2bb99ad2aeda64a0bcf4cd4ac81a448c4784c4c4e2d181b207785e","e3q","k");
            var player=T("e3q");var actorType=T("efk");var level=actorType.GetProperty("Level");
            var modeType=required.GetParameters()[1].ParameterType;
            var getters=new[]{"g","h","j","f"}.Select(n=>M(player,n)).ToArray();
            var setters=new[]{"b","d","f","a"}.Select(n=>M(player,n,typeof(int))).ToArray();
            var difficulty=Map(0x06009D04,"bcf39f876ed06084029f4a0f6124800fe145a194ba4228d236fbc3dab2ec1913","euf","b");
            var preset=difficulty.Invoke(null,null);var explicitCap=difficulty.ReturnType.GetField("MaxLevel");
            var other=new Dictionary<string,object>();
            foreach(var field in difficulty.ReturnType.GetFields(BindingFlags.Public|BindingFlags.Instance))
                other[field.Name]=field.GetValue(preset);
            int actual=(int)cap.Invoke(null,null);
            var rows=new List<object>();
            foreach(string mode in new[]{"Classic","Oddity"})
            {
                var actor=Activator.CreateInstance(player);
                actorType.GetProperty("Name").SetValue(actor,"Level cap regression",null);
                level.SetValue(actor,29,null);
                M(player,"a",modeType).Invoke(actor,new[]{Enum.Parse(modeType,mode)});
                var abilities=actorType.GetProperty("BaseAbilities").GetValue(actor,null);
                SetNativeStat(M(T("bn2"),"a",typeof(Type)).Invoke(abilities,new object[]{T("av8")}),5);
                // Grant XP through the native method, then use native eligibility and level-up.
                for(int next=30;next<=(actual==int.MaxValue?250:actual+1);next++)
                {
                    foreach(var setter in setters)setter.Invoke(actor,new object[]{0});
                    M(player,"e",typeof(int)).Invoke(actor,new object[]{0});
                    int cost=(int)required.Invoke(null,new object[]{next,Enum.Parse(modeType,mode),5});
                    if(cost<=0)throw new InvalidOperationException("Invalid XP cost "+next);
                    if((bool)eligible.Invoke(null,new[]{actor}))throw new InvalidOperationException("Level up permitted without XP");
                    int granted=(int)M(player,"c",typeof(int)).Invoke(actor,new object[]{cost});
                    // Classic XP grant uses native Intelligence multiplier.
                    if(granted<cost) M(player,"c",typeof(int)).Invoke(actor,new object[]{cost-granted+10});
                    bool can=(bool)eligible.Invoke(null,new[]{actor});
                    if(can!=(next<=actual))throw new InvalidOperationException("Unexpected eligibility "+mode+" "+next);
                    if(!can){rows.Add(new{mode,next,cost,can});break;}
                    advance.Invoke(actor,null);
                    if((int)level.GetValue(actor,null)!=next)throw new InvalidOperationException("Native level did not advance");
                    var points=getters.Select(m=>(int)m.Invoke(actor,null)).ToArray();
                    CheckProgressionReload(player,actor,level,getters,points,next);
                    rows.Add(new{mode,next,cost,can,points,xp=(int)M(player,"i").Invoke(actor,null)});
                }
            }
            if(actual==int.MaxValue)
            {
                int extreme=(int)required.Invoke(null,new object[]{1000000,Enum.Parse(modeType,"Classic"),5});
                if(extreme!=int.MaxValue)throw new InvalidOperationException("Classic XP overflow was not prevented");
                int oddityExtreme=(int)required.Invoke(null,new object[]{int.MaxValue,Enum.Parse(modeType,"Oddity"),5});
                if(oddityExtreme!=70)throw new InvalidOperationException("Oddity XP overflow was not prevented");
            }
            // Verify an explicitly configured custom cap still wins.
            explicitCap.SetValue(preset,42);
            try{if((int)cap.Invoke(null,null)!=42)throw new InvalidOperationException("Explicit cap was overwritten");}
            finally{explicitCap.SetValue(preset,other["MaxLevel"]);}
            foreach(var entry in other)
                if(!Equals(difficulty.ReturnType.GetField(entry.Key).GetValue(preset),entry.Value))throw new InvalidOperationException("Preset changed "+entry.Key);
            return Json(new{ok=true,suite="level-cap",actual,rows});
        }
    }
}
