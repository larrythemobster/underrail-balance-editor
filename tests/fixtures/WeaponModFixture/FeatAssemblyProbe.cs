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
            var sprintMovement=game.ResolveMethod(0x0600B63A);
            Check((int)sprintMovement.Invoke(null,new object[]{null})==30,"Original Sprint movement");
            var cfg="schemaVersion=1\nsprintMovement=55\nsprintDuration=12\nsprintCooldown=4\npackRathoundCapacity=90\nnimblePenaltyReduction=25\nnimbleDefenseBonus=40\nbulletTimeReduction=45\nbulletTimeCooldown=4\nbulletTimePistols=0\nbulletTimeRifles=1\nfastMetabolismHealing=40\nblitzAp=30\nblitzCooldown=6\ngunslingerApReduction=5\ngunslingerInitiative=12\ngunslingerPistols=0\ngunslingerRifles=1\nsnipeDamagePercent=300\nsnipeStealthPercent=2\nsnipeCooldown=5\nversatilityPercent=80\ncriticalPowerStep=2\ncriticalPowerThreshold=80\ncriticalPowerBonus=3\nsuppressiveAccuracy=20\nsuppressiveAp=8\nsuppressiveMovement=15\nsuppressiveDuration=2\nspecOpsBurstReduction=125\nspecOpsGrenadeReduction=2\n";
            var settings=FeatSettings.Read(new MemoryStream(Encoding.UTF8.GetBytes(cfg)));
            var harmony=new Harmony("underrailbalance.fixture.feat-mappings");
            var patched=new List<MethodInfo>();
            try{
                FeatEffects.Install(harmony,game,settings,patched);
                Check((int)sprintMovement.Invoke(null,new object[]{null})==55,"Sprint native movement");
                Check(Harmony.GetPatchInfo(game.ResolveMethod(0x06008D8B))!=null,"Bullet Time native effect consumer patched");
                Check((int)game.ResolveMethod(0x0600B4A2).Invoke(null,new object[]{null})==30,"Blitz AP cap");
                var blitz=(IList)game.ResolveMethod(0x0600B49E).Invoke(FormatterServices.GetUninitializedObject(a.GetType("cn3",true)),new object[]{null,turn});
                Check((int)a.GetType("cfd",true).GetField("b").GetValue(blitz[0])==30000,"Blitz cooldown");
                Check(Harmony.GetPatchInfo(game.ResolveMethod(0x0600A017))!=null,"Fast Metabolism consumer patched");
                Check(Math.Abs(factor()-.45d)<1e-9,"Bullet Time native AP reduction");
                Check(duration()==originalDuration*4/10,"Bullet Time native cooldown");
                Check(Convert.ToInt32(desc()[0])==5&&Convert.ToInt32(desc()[1])==12,"Gunslinger description");
                Check(Harmony.GetPatchInfo(game.ResolveMethod(0x0600AA28))!=null,"Gunslinger effect consumer patched");
                object[] Description(int token)
                {
                    var m=game.ResolveMethod(token);
                    return (object[])m.Invoke(FormatterServices.GetUninitializedObject(m.DeclaringType),null);
                }
                Check(Convert.ToInt32(Description(0x0600A076)[0])==90,"Pack Rathound description");
                Check(Convert.ToInt32(Description(0x0600A016)[0])==40,"Fast Metabolism description");
                var nimble=Description(0x0600A28C);
                Check(Convert.ToInt32(nimble[0])==25&&Convert.ToInt32(nimble[1])==40,"Nimble description");
                Check(Convert.ToInt32(Description(0x0600A110)[0])==80,"Versatility description");
                var critical=Description(0x0600A03F);
                Check(Convert.ToInt32(critical[0])==2&&Convert.ToInt32(critical[1])==80&&Convert.ToInt32(critical[2])==3,"Critical Power description");
                var suppression=Description(0x0600A0A8);
                Check(Convert.ToInt32(suppression[0])==20&&Convert.ToInt32(suppression[1])==8&&Convert.ToInt32(suppression[2])==15,"Suppressive Fire description");
                var snipe=Description(0x0600A9E3);
                Check(Convert.ToInt32(snipe[0])==300&&Convert.ToDouble(snipe[1])==2,"Snipe description");
                var spec=Description(0x0600A0AD);
                Check(Convert.ToInt32(spec[1])==175,"Spec Ops description");
                foreach(var token in new[]{0x0600B279,0x0600B277,0x06008ED4,0x06008FF1,0x06007A8C,0x06008CC7,0x0600B203,0x0600BC56,0x0600BCA7})
                    Check(Harmony.GetPatchInfo(game.ResolveMethod(token))!=null,"Effect consumer unpatched: "+token.ToString("x8"));

                Check((double)a.GetType("cyc",true).GetField("c").GetValue(null)==.3d&&
                    (int)a.GetType("dtc",true).GetField("a").GetValue(null)==3,"Native static values mutated");
            }
            finally{foreach(var method in patched)harmony.Unpatch(method,HarmonyPatchType.All,harmony.Id);}
            Check((int)sprintMovement.Invoke(null,new object[]{null})==30,"Sprint reset");
            Check(factor()==.3d&&duration()==originalDuration&&Convert.ToInt32(desc()[0])==3,"Reset failed");
            Console.WriteLine("FeatAssemblyProbe passed");
        }
    }
}
