using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using BepInEx;
using HarmonyLib;
using UnderrailBalance.Plugin;

namespace WeaponModFixture
{
    internal static class ArmorAssemblyProbe
    {
        private static void Check(bool ok,string message){if(!ok)throw new InvalidOperationException(message);}
        internal static void Run()
        {
            string path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"underrail.exe");
            Assembly.LoadFrom(path);
            Paths.SetExecutablePath(path);
            var module=SteamBuild.Resolve(path).GetDamage.Module;
            Type T(string n)=>module.Assembly.GetType(n,true);
            var native=new NativeArmorStats(module);
            var flags=BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.DeclaredOnly;
            var setVisual=SteamBuild.Verify(module,0x060089DE,"f2c628b39c5cbf77aac3565ff7a6980da3f8bf421b1b1fbb49bcd7c91ecee85f").DeclaringType.GetMethod("f",new[]{typeof(string)});
            var mech=Enum.Parse(native.DamageType.ReturnType,"Mechanical");
            var heat=Enum.Parse(native.DamageType.ReturnType,"Heat");
            var profilePath=Path.Combine(Paths.ConfigPath,ItemSettings.FileName);
            var previous=File.Exists(profilePath)?File.ReadAllBytes(profilePath):null;
            var plugin=new ArmorPlugin();
            try
            {
                File.WriteAllText(profilePath,"schemaVersion=1\ngeneratedArmor.all.resistancePercent=125\ngeneratedArmor.body.resistancePercent=150\ngeneratedArmor.leather.resistancePercent=200\ngeneratedArmor.leather.thresholdPercent=200\ngeneratedArmor.metal.resistancePercent=100\ngeneratedArmor.head.thresholdPercent=300\ngeneratedArmor.boots.penaltyPercent=50\n");
                plugin.Load();
                foreach(var token in new[]{0x06009C6A,0x0600BEE8,0x0600BEE9,0x06009717,0x06009734,0x0600978C,0x06009798})
                    Check(Harmony.GetPatchInfo(module.ResolveMethod(token))?.Owners.Contains(plugin.HarmonyInstance.Id)==true,"Missing native armor read hook "+token.ToString("x8"));
                var read=typeof(ArmorPlugin).GetMethod("ReadResistance",BindingFlags.Static|BindingFlags.NonPublic).MakeGenericMethod(native.Resistances.ReturnType);
                var penalty=typeof(ArmorPlugin).GetMethod("ReadPenalty",BindingFlags.Static|BindingFlags.NonPublic);
                foreach(var row in new[]{
                    new {type="c43",visual="Armor.Leather.Rathound",rp=200,tp=200,pp=100,quest=false},
                    new {type="c43",visual="Armor.Metal.Steel",rp=100,tp=100,pp=100,quest=false},
                    new {type="c43",visual="Armor.Vest.Sturdy",rp=150,tp=100,pp=100,quest=false},
                    new {type="c43",visual="riotGearVest.4",rp=150,tp=100,pp=100,quest=false},
                    new {type="bqu",visual="Helmet.Metal.Steel",rp=125,tp=300,pp=100,quest=false},
                    new {type="c5s",visual="Boots.Leather.Rathound",rp=125,tp=100,pp=50,quest=false},
                    new {type="c5s",visual="Greaves.Metal.Steel",rp=125,tp=100,pp=100,quest=false},
                    new {type="c5s",visual="Armors.210",rp=125,tp=100,pp=100,quest=false},
                    new {type="bqu",visual="Armor.Leather.Rathound",rp=125,tp=300,pp=100,quest=false},
                    new {type="c43",visual="Armor.Leather.Rathound",rp=100,tp=100,pp=100,quest=true}})
                foreach(int raw in new[]{4,8,12})
                {
                    var type=T(row.type);
                    var def=FormatterServices.GetUninitializedObject(type);
                    var nativeList=(IList)Activator.CreateInstance(native.Resistances.ReturnType);
                    nativeList.Add(native.Constructor.Invoke(new[]{mech,(object)raw,raw*.02}));
                    nativeList.Add(native.Constructor.Invoke(new[]{heat,(object)0,0d}));
                    native.Armor.GetField("a",flags).SetValue(def,nativeList);
                    native.Armor.GetField("b",flags).SetValue(def,.4d);
                    T("bk3").GetField("v").SetValue(def,row.quest);
                    setVisual.Invoke(def,new object[]{row.visual});
                    var providerType=T("TimelapseVertigo.Rules.Items.IndependentItemDefinitionProvider`1").MakeGenericType(type);
                    var provider=FormatterServices.GetUninitializedObject(providerType);
                    providerType.GetField("b",flags).SetValue(provider,def);
                    var item=FormatterServices.GetUninitializedObject(T(row.type=="c43"?"c8d":row.type=="bqu"?"k7":"a12"));
                    T("coh").GetField("e",flags).SetValue(item,provider);
                    var changed=(IList)read.Invoke(null,new[]{def,item});
                    Check((int)native.Threshold.Invoke(changed[0],null)==(int)Math.Round(raw*row.tp/100d,MidpointRounding.AwayFromZero),"Threshold mismatch "+row.visual);
                    Check(Math.Abs((double)native.Resistance.Invoke(changed[0],null)-raw*.02*row.rp/100d)<.00001,"Resistance mismatch "+row.visual);
                    Check(Math.Abs((double)penalty.Invoke(null,new[]{def,item})-.4*row.pp/100d)<.00001,"Penalty mismatch "+row.visual);
                    Check((int)native.Threshold.Invoke(changed[1],null)==0&&(double)native.Resistance.Invoke(changed[1],null)==0,"Native zero damage type changed");
                    Check(ReferenceEquals(native.Resistances.Invoke(def,null),nativeList)&&(int)native.Threshold.Invoke(nativeList[0],null)==raw&&(double)native.Penalty.Invoke(def,null)==.4,"Stored armor changed");
                }
            }
            finally
            {
                foreach(var method in Harmony.GetAllPatchedMethods().ToArray())
                    plugin.HarmonyInstance.Unpatch(method,HarmonyPatchType.All,plugin.HarmonyInstance.Id);
                if(previous==null){if(File.Exists(profilePath))File.Delete(profilePath);}else File.WriteAllBytes(profilePath,previous);
            }
            Console.WriteLine("ArmorAssemblyProbe passed: 30 native read cases and seven verified hooks.");
        }
    }
}
