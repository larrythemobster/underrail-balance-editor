using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.Serialization;
using System.Text;
using HarmonyLib;
using UnderrailBalance.Plugin;

namespace WeaponModFixture
{
    internal static class FeatAssemblyProbe
    {
        private static void Check(bool yes,string message){if(!yes)throw new InvalidOperationException(message);}
        internal static void Run()
        {
            var path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"underrail.exe");
            Assembly.LoadFrom(path);
            var game=SteamBuild.Resolve(path).GetDamage.Module;
            var a=game.Assembly;
            var cooldown=game.ResolveMethod(0x0600B296);
            var reduction=game.ResolveMethod(0x0600B299);
            var description=game.ResolveMethod(0x0600AA29);
            var action=FormatterServices.GetUninitializedObject(a.GetType("cyc",true));
            var gunslinger=FormatterServices.GetUninitializedObject(a.GetType("dtc",true));
            var turn=Enum.ToObject(a.GetType("v5",true),0);
            Func<int> duration=()=>{
                var list=(IList)cooldown.Invoke(action,new object[]{null,turn});
                return (int)a.GetType("cfd",true).GetField("b").GetValue(list[0]);
            };
            Func<double> factor=()=> (double)reduction.Invoke(null,new object[]{null});
            Func<object[]> desc=()=> (object[])description.Invoke(gunslinger,null);
            int originalDuration=duration();
            Check(factor()==.3d&&originalDuration>0&&Convert.ToInt32(desc()[0])==3&&Convert.ToInt32(desc()[1])==7,"Unexpected native base");
            var cfg="schemaVersion=1\nbulletTimeReduction=45\nbulletTimeCooldown=4\ngunslingerApReduction=5\ngunslingerInitiative=12\n";
            var settings=FeatSettings.Read(new MemoryStream(Encoding.UTF8.GetBytes(cfg)));
            var harmony=new Harmony("underrailbalance.fixture.feat-mappings");
            var patched=new List<MethodInfo>();
            try{
                FeatEffects.Install(harmony,game,settings,patched);
                Check(Math.Abs(factor()-.45d)<1e-9,"Bullet Time native AP reduction");
                Check(duration()==originalDuration*4/10,"Bullet Time native cooldown");
                Check(Convert.ToInt32(desc()[0])==5&&Convert.ToInt32(desc()[1])==12,"Gunslinger description");
                Check(Harmony.GetPatchInfo(game.ResolveMethod(0x0600AA28))!=null,"Gunslinger effect consumer patched");
                Check((double)a.GetType("cyc",true).GetField("c").GetValue(null)==.3d&&
                    (int)a.GetType("dtc",true).GetField("a").GetValue(null)==3,"Native static values mutated");
            }
            finally{foreach(var method in patched)harmony.Unpatch(method,HarmonyPatchType.All,harmony.Id);}
            Check(factor()==.3d&&duration()==originalDuration&&Convert.ToInt32(desc()[0])==3,"Reset failed");
            Console.WriteLine("FeatAssemblyProbe passed");
        }
    }
}
