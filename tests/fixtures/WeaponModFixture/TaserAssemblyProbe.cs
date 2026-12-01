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
    internal static class TaserAssemblyProbe
    {
        private static void Check(bool ok,string message){if(!ok)throw new InvalidOperationException(message);}
        internal static void Run()
        {
            var path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"underrail.exe");
            Assembly.LoadFrom(path);
            var module=SteamBuild.Resolve(path).GetDamage.Module;
            var type=module.Assembly.GetType("esn",true);
            var device=FormatterServices.GetUninitializedObject(type);
            var mode=Enum.ToObject(module.Assembly.GetType("v5",true),0);
            var damage=module.ResolveMethod(0x0600ADE0);
            var energy=module.ResolveMethod(0x0600ADE1);
            var ap=module.ResolveMethod(0x0600ADE3);
            var cooldown=module.ResolveMethod(0x0600ADDE);
            var min=module.ResolveMethod(0x06009D95);
            var max=module.ResolveMethod(0x06009D97);
            var kind=module.ResolveMethod(0x06009D93);
            int AP()=>(int)ap.Invoke(device,new object[]{null});
            int Energy()=>(int)energy.Invoke(null,new object[]{null});
            object Damage()=>damage.Invoke(null,new object[]{null});
            int Cooldown()
            {
                var list=(IList)cooldown.Invoke(device,new object[]{null,mode});
                return (int)list[0].GetType().GetField("b").GetValue(list[0]);
            }
            var original=Damage();int lo=(int)min.Invoke(original,null),hi=(int)max.Invoke(original,null);
            Check(AP()==10&&Energy()==3&&Cooldown()==15000&&lo==1&&hi==2,"Unexpected vanilla taser");
            var rules=FishingSettings.Read(new MemoryStream(Encoding.UTF8.GetBytes("schemaVersion=1\ntaserAp=7\ntaserCooldown=2\ntaserStun=3\ntaserDamagePercent=200\ntaserEnergyPercent=200\n")));
            var harmony=new Harmony("underrailbalance.fixture.taser");
            var patched=new List<MethodInfo>();
            try
            {
                TaserPlugin.Install(harmony,module,rules,patched);
                Check(AP()==7&&Energy()==6&&Cooldown()==10000,"Taser native AP/energy/cooldown");
                var changed=Damage();
                Check((int)min.Invoke(changed,null)==2&&(int)max.Invoke(changed,null)==4&&Equals(kind.Invoke(original,null),kind.Invoke(changed,null)),"Taser native damage range/type");
                Check(Harmony.GetPatchInfo(module.ResolveMethod(0x06007660)).Owners.Contains(harmony.Id),"Native stun effect consumer missing");
                Check(Harmony.GetPatchInfo(module.ResolveMethod(0x0600ADDC)).Owners.Contains(harmony.Id),"Native description stun consumer missing");
                Check((int)type.GetField("c").GetValue(null)==1,"Original stun constant mutated");
            }
            finally{foreach(var m in patched)harmony.Unpatch(m,HarmonyPatchType.All,harmony.Id);}
            Check(AP()==10&&Energy()==3&&Cooldown()==15000&&Equals(Damage(),original),"Taser reset failed");
            Console.WriteLine("TaserAssemblyProbe passed");
        }
    }
}
