using System;
using System.Collections;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace UnderrailBalance.Plugin
{
    // Read-time energy weapon adjustments. Stored definitions, charges and saves stay native.
    internal static class EnergyWeaponPower
    {
        private sealed class Cost { internal double Stored, Adjusted; }
        private sealed class Core { internal bool Present; }
        private static readonly ConditionalWeakTable<object,Cost> costs=new ConditionalWeakTable<object,Cost>();
        private static readonly ConditionalWeakTable<object,Core> cores=new ConditionalWeakTable<object,Core>();
        [ThreadStatic] private static bool nativeRead;
        private static MethodInfo definition,properties,visual,technical,quality,ammo,maxBattery;
        private static PropertyInfo property;
        private static Type weaponType,componentType;
        private static object energyAmmo;
        internal static int SmartPercent=100,AmplifierPercent=100,PolarizerPercent=100,ConverterPercent=100;
        internal static bool AttachmentsCustomized=>SmartPercent!=100||AmplifierPercent!=100||PolarizerPercent!=100||ConverterPercent!=100;

        // Catalogs record original values while capacity postfixes are installed.
        internal static T Native<T>(Func<T> read)
        {
            bool previous=nativeRead;nativeRead=true;
            try{return read();}finally{nativeRead=previous;}
        }

        internal static MethodInfo Bind(Module module)
        {
            if(maxBattery!=null)return maxBattery;
            MethodInfo Map(int token,string hash,string type,string name)
            {
                var m=SteamBuild.Verify(module,token,hash) as MethodInfo;
                if(m==null||m.DeclaringType.FullName!=type||m.Name!=name)throw new InvalidDataException("Unexpected energy weapon mapping: "+token.ToString("x8"));
                return m;
            }
            var getDefinition=Map(0x060000C1,"dd3ababdf74ace049b9e2b06bd132d02565c26cc9f4e54d36b6fac7d818b048a","coh","agj");
            var getProperties=Map(0x060089F2,"68a19ec308da7fd0a97c5f56084f13b7bef52665ea277a62b0e54ead5eadec14","bk3","a7");
            var getVisual=Map(0x060089DE,"f2c628b39c5cbf77aac3565ff7a6980da3f8bf421b1b1fbb49bcd7c91ecee85f","bk3","a3");
            var getTechnical=Map(0x060089E2,"fd07f583ce562732939acc7ca4bf71fde94f54d60d69ef0d5fa732243df7c8be","bk3","a5");
            var getQuality=Map(0x06008AF9,"250e84e88f4185e4ebdf401c6b78c0be0fee12d07aad7f176338345f1d7b9076","fv","fv");
            var getAmmo=Map(0x06008987,"b09dd7943fcd61549386f2747922087c533cb96f6414e9cf98767dd72da10c27","bke","ak");
            var getMax=Map(0x060000CD,"deb66bc7f9812bc8ef54072d5163ab3831d314cf4f2351011dba2a1f0e0e0b7e","coh","agm");
            var indexer=getProperties.ReturnType.GetProperty("Item",new[]{typeof(string)});
            if(getMax.ReturnType!=typeof(int)||getQuality.ReturnType!=typeof(int)||getVisual.ReturnType!=typeof(string)||getTechnical.ReturnType!=typeof(string)||
                !getAmmo.ReturnType.IsEnum||getAmmo.ReturnType.FullName!="TimelapseVertigo.Rules.Items.AmmoType"||indexer==null||indexer.PropertyType!=typeof(object)||
                !getVisual.DeclaringType.IsAssignableFrom(getAmmo.DeclaringType)||getDefinition.ReturnType!=getVisual.DeclaringType)
                throw new InvalidDataException("Unexpected energy weapon signatures.");
            definition=getDefinition;properties=getProperties;visual=getVisual;technical=getTechnical;quality=getQuality;ammo=getAmmo;property=indexer;
            weaponType=getAmmo.DeclaringType;componentType=getQuality.DeclaringType;energyAmmo=Enum.Parse(getAmmo.ReturnType,"Energy");
            return maxBattery=getMax;
        }

        // Energy weapon definition of an item instance, or null.
        internal static object EnergyDefinition(object item)
        {
            if(nativeRead||item==null)return null;
            var def=definition.Invoke(item,null);
            return def!=null&&weaponType.IsInstanceOfType(def)&&Equals(ammo.Invoke(def,null),energyAmmo)?def:null;
        }

        internal static bool HasCore(object weapon)
        {
            if(!cores.TryGetValue(weapon,out var known))
            {
                known=new Core();
                foreach(var part in Components(weapon))
                    if(Read(part,"PowerSourcePrefix") is string){known.Present=true;break;}
                cores.Add(weapon,known);
            }
            return known.Present;
        }

        // Replays the crafting attachment formula on the stored components. Retains the
        // stored value when the replay does not reproduce it (named, migrated or unknown items).
        internal static double AttachmentCost(object weapon,double stored)
        {
            if(!AttachmentsCustomized)return stored;
            if(costs.TryGetValue(weapon,out var cached)&&cached.Stored==stored)return cached.Adjusted;
            double adjusted=Adjust(weapon,stored);
            if(cached==null)costs.Add(weapon,cached=new Cost());
            cached.Stored=stored;cached.Adjusted=adjusted;
            return adjusted;
        }

        private static double Adjust(object weapon,double stored)
        {
            var key=(string)visual.Invoke(weapon,null);
            if(key==null||!key.StartsWith("energyPistol.",StringComparison.Ordinal))return stored;
            object emitter=null;int converter=-1;
            foreach(var part in Components(weapon))
            {
                if(Read(part,"EnergyWeaponType") is string)emitter=part;
                else if((string)technical.Invoke(definition.Invoke(part,null),null)=="component.highEfficiencyEnergyConverter")converter=(int)quality.Invoke(part,null);
            }
            if(emitter==null)return stored;
            double baseCost=Number(emitter,"BaseEnergyUsage",1.0)+Number(emitter,"EnergyUsagePerQuality",0.1)*(double)(int)quality.Invoke(emitter,null);
            var parts=key.Split('.');
            var ops=new string[Math.Max(0,parts.Length-4)];
            Array.Copy(parts,4,ops,0,ops.Length);
            return TryAdjust(stored,baseCost,ops,converter,out double result)?result:stored;
        }

        // The native setter stores Math.Round(value,1) after every step; tuned costs follow the same steps.
        internal static bool TryAdjust(double stored,double baseCost,string[] ops,int converterQuality,out double adjusted)
        {
            double native=Math.Round(baseCost,1),tuned=native;
            foreach(var op in ops)
            {
                int percent=op=="smart"?SmartPercent:op=="amp"?AmplifierPercent:op=="polarizer"?PolarizerPercent:op=="converter"?ConverterPercent:-1;
                if(percent<0)continue;
                if(op=="converter"&&converterQuality<0){adjusted=stored;return false;}
                native=Math.Round(Apply(op,native,converterQuality),1);
                tuned=Math.Round(Math.Max(0,tuned+(Apply(op,tuned,converterQuality)-tuned)*percent/100.0),1);
            }
            if(native==stored){adjusted=tuned;return true;}
            // The 1.0.3.5 laser migration multiplied existing energy usage by 0.8.
            if(Math.Round(native*0.8,1)==stored){adjusted=Math.Round(tuned*0.8,1);return true;}
            adjusted=stored;return false;
        }

        // Same expressions and order as the native energy pistol attachment method.
        private static double Apply(string op,double energy,int converterQuality)
        {
            switch(op)
            {
                case "smart": case "amp": return energy+(1.0+energy*0.1);
                case "converter": return energy*Math.Max(0.2,0.9-0.4*((double)converterQuality/100.0));
                default: return energy*1.2;
            }
        }

        private static IEnumerable Components(object weapon)
        {
            var list=property.GetValue(properties.Invoke(weapon,null),new object[]{"Components"}) as IList;
            if(list==null)yield break;
            foreach(var part in list)if(part!=null&&componentType.IsInstanceOfType(part)&&definition.Invoke(part,null)!=null)yield return part;
        }
        private static object Read(object part,string name)=>property.GetValue(properties.Invoke(definition.Invoke(part,null),null),new object[]{name});
        private static double Number(object part,string name,double fallback)=>Read(part,name) is double value?value:fallback;
    }
}
