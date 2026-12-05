using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using BepInEx;
using BepInEx.NET.Common;
using HarmonyLib;

namespace UnderrailBalance.Plugin
{
    // Uses native independent definitions and the existing inventory radial menu.
    // No custom serialized types, no global library mutation, no replacement weapon.
    [BepInPlugin("underrailbalance.retrofit","Underrail Balance: Weapon retrofitting","0.1.0")]
    public sealed class WeaponRetrofitPlugin:BasePlugin
    {
        private const BindingFlags Flags=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static;
        private static Assembly game;
        private static WeaponRetrofitPlugin instance;
        private static MethodInfo craft,slots,qualifies,swap,remove,notify,combat,openMenu,closeMenu,assignIcon,tooltipLine,loadComponent;
        private static MethodInfo getPlayer,getWorld,getInventory,items,definition,technical,props,kind,match,visual,visualSet;
        private static PropertyInfo stack,provider,durability,maxDurability;
        private static FieldInfo filter,optional,slotCount,valid,menuOwner,menuWeapon,menuAssign,inventoryActor,inventoryGrid,tipRows;
        private static Type firearm,component,independent,slotType,iconType,pointType;
        private static readonly Dictionary<string,MethodInfo> apply=new Dictionary<string,MethodInfo>();
        private static readonly ConditionalWeakTable<object,Choice> icons=new ConditionalWeakTable<object,Choice>();
        private sealed class Choice { internal object Player,Weapon,Part,Menu; internal int NextPage=-1; }
        private sealed class Page { internal int Number; }
        private static readonly ConditionalWeakTable<object,Page> pages=new ConditionalWeakTable<object,Page>();
        private sealed class Plan {internal object Recipe,Frame;internal IDictionary Inputs;internal string Family; internal bool Predefined; }
        private static Type T(string n)=>game.GetType(n,true);
        private static MethodInfo M(string t,string n,params Type[] args)=>T(t).GetMethod(n,Flags,null,args,null)??throw new MissingMethodException(t,n);
        private static FieldInfo F(string t,string n)=>T(t).GetField(n,Flags)??throw new MissingFieldException(t,n);
        private static object Call(MethodInfo m,object target,params object[] a)=>m.Invoke(target,a);
        private static MethodInfo Service(string type)=>T("bpo").GetMethods(Flags).Single(m=>m.Name=="GetService"&&m.IsGenericMethodDefinition&&m.GetParameters().Length==0).MakeGenericMethod(T(type));
        public override void Load()
        {
            var installed=new List<MethodBase>();
            try
            {
                var path=Path.Combine(Paths.ConfigPath,FishingSettings.FileName);
                if(!File.Exists(path))return;
                Dictionary<string,int> config;
                using(var file=File.OpenRead(path))config=FishingSettings.ReadFor(file,"weaponRetrofit");
                if(!config.TryGetValue("weaponRetrofitEnabled",out int enabled)||enabled!=1)return;
                var module=SteamBuild.Resolve(Paths.ExecutablePath).GetDamage.Module;game=module.Assembly;
                MethodInfo V(int token,string hash)=>(MethodInfo)SteamBuild.Verify(module,token,hash);
                var click=V(0x0600250F,"84e722abd3b695804d142d283d9ed24322b956def50bf7be4fa3cab0d46dbf1b");
                var menu=V(0x0600C443,"e57980d2098f891ace134ff6370b3dc2b13f557766ef64735504ab0c66a7ec7b");
                var tip=V(0x0600012F,"e2960288b968c1705a6b82c1407886ff5dcbc8f962f42fef82b95b0e3bb7aaf4");
                var inventoryTip=V(0x0600C246,"20f7a6ad2e1a2aada027fc42cbd65d90dd236d0e9b51e5d935ddbb254d1be2d7");
                openMenu=V(0x0600BF1F,"0858db041086e4a2ed936b3719e42d8a80d05400c1a4e6f9d87cd45f411da218");
                SteamBuild.Verify(module,0x0600C144,"aa5227a9ac6183f65a5d6621a2df08086da0adde564643e0ba7aae37958e98dc");
                assignIcon=V(0x0600C149,"118be5a683b98f9a3abf4ec1343515922688466d8106b5f87c19c30107cd7806");
                closeMenu=V(0x0600C414,"a10e733b40e6b004f15de026282ea5d4ab77bd041a8c4071c27fb52949ca2554");
                loadComponent=V(0x06002F06,"f52076103604d3449ee9a0063df407c930b7d00594ebd01c32ed349ebeb593b4");
                craft=V(0x060097D2,"0232b5bdb256d2366484995aa3803ceb4452f85a26c0813065a98b2e588d6164");
                slots=V(0x060097CD,"80cc699cbd95dc7eb167bb15668509a273427b339251207abef324e356f78c50");
                qualifies=V(0x060097B2,"adf2f3916221af205848f1689d4a02dbcb468ecb8256c435c05ba16d3827e54a");
                swap=V(0x060000C3,"750701cbc8afdda07ace6af8bd257fc275216c30f410755a6625ada851e6bbb3");
                remove=V(0x06008A38,"55cbffbd19d2d5e5254c4db073d3d8a39d335aa10c36f6274ed04abf0ac9a889");
                notify=V(0x06008A3D,"e1113b6daee995b790ee2a16cb7f7e0294e8463bd139f5967f825072560ca4b8");
                combat=V(0x060060BE,"20fef39a5f103d1527ea2744317c3dcbe4914ff2dfcc0099c1e1ddd2ddb4049a");
                apply.Add("ezh",V(0x06009BA0,"f07bf9d4915b695ebe4e7361e87f67011e63764179da36c678aa79afcf29813f"));
                apply.Add("d81",V(0x06009B71,"6b64299b10615641d30f77eab3f3a2c1a0e174c6acbca242dbef7b0b98f1d028"));
                apply.Add("dp",V(0x06009B10,"c918fc7a6a827a5389ce0756548bade314d21faeb282283eb8a1c3d0bc9bb42a"));
                apply.Add("coo",V(0x06009B91,"44ac6be12b5fca0d8de2b27bd8ef95756c509bd8b6d8612ec9572391a25af78b"));
                apply.Add("dmq",V(0x06009983,"d4af06d7ec23cdbc82af4a65e63e7a5089b53c75c6dc5e3900649fce26e025d8"));
                apply.Add("bg",V(0x06009BAD,"513fad8e898710c85ab52a5537aefd97e297e8918e32de280b4ecbf70bdef85d"));
                apply.Add("cfm",V(0x06009B58,"bf39f91aad3ef7191c8bba558edb6e12c2844196e2037e58049a8558ddc4e625"));
                firearm=T("cd1");component=T("fv");slotType=T("dkk");iconType=T("dkh");
                independent=T("TimelapseVertigo.Rules.Items.IndependentItemDefinitionProvider`1").MakeGenericType(T("bke"));
                definition=M("coh","agj");technical=M("bk3","a5");props=M("bk3","a7");kind=M("a1k","i");match=M("cb6","ahb",T("coh"));visual=M("bk3","a3");visualSet=M("bk3","f",typeof(string));
                getWorld=M("cnk","aqu");getPlayer=M("cyt","v");getInventory=M("efk","m");items=M("dcw","z2");
                stack=T("coh").GetProperty("Stacks");provider=T("coh").GetProperty("DefinitionProvider");durability=T("coh").GetProperty("Durability");maxDurability=T("coh").GetProperty("MaxDurability");
                filter=F("cgo","a");optional=F("cgo","b");slotCount=F("cgo","d");valid=F("cfe","d");
                menuOwner=F("ao4","k");menuWeapon=F("bys","a");menuAssign=F("bys","b");inventoryActor=F("evh","k");inventoryGrid=F("evh","a");
                pointType=openMenu.GetParameters()[3].ParameterType;
                tipRows=F("ecs","a");tooltipLine=M("ecs","a",typeof(string),T("euz").GetMethod("bo",Flags,null,Type.EmptyTypes,null).ReturnType,typeof(string));
                instance=this;
                void Patch(MethodInfo method,string name,bool prefix){installed.Add(method);var hook=new HarmonyMethod(typeof(WeaponRetrofitPlugin).GetMethod(name,Flags));HarmonyInstance.Patch(method,prefix:prefix?hook:null,postfix:prefix?null:hook);}
                Patch(click,nameof(InventoryClick),true);
                var generic=typeof(WeaponRetrofitPlugin).GetMethod(nameof(MenuChoices),Flags).MakeGenericMethod(menu.ReturnType);
                installed.Add(menu);HarmonyInstance.Patch(menu,postfix:new HarmonyMethod(generic));
                var tooltip=typeof(WeaponRetrofitPlugin).GetMethod(nameof(Tooltip),Flags).MakeGenericMethod(tip.ReturnType);
                installed.Add(tip);HarmonyInstance.Patch(tip,postfix:new HarmonyMethod(tooltip));
                installed.Add(inventoryTip);HarmonyInstance.Patch(inventoryTip,postfix:new HarmonyMethod(tooltip));
                Log.LogInfo("Weapon retrofitting enabled (compatible firearms, outside combat).");
            }
            catch(Exception e){foreach(var m in installed)HarmonyInstance.Unpatch(m,HarmonyPatchType.All,HarmonyInstance.Id);apply.Clear();instance=null;Log.LogError("Weapon retrofitting disabled: "+e);}
        }
        private static object Player(){var service=Service("cnk").Invoke(null,null);var world=service==null?null:Call(getWorld,service);return world==null?null:Call(getPlayer,world);}
        private static bool Safe(object player)=>player!=null&&ReferenceEquals(player,Player())&&!(bool)Call(combat,null)&&!(bool)Call(M("efk","ap"),player);
        private static IList Bag(object player)=>(IList)Call(items,Call(getInventory,player));
        private static object Def(object item)=>Call(definition,item);
        private static string Tech(object item){var def=Def(item);return (string)Call(technical,def)??(string)Call(visual,def);}
        private static IList Components(object item){var p=Call(props,Def(item));return p?.GetType().GetProperty("Item").GetValue(p,new object[]{"Components"}) as IList;}
        private static string Family(object frame)
        {
            string code=Tech(frame)??"";
            if(code.StartsWith("crossbowParts",StringComparison.OrdinalIgnoreCase))return "bg";
            if(code.StartsWith("energyPistolFrame",StringComparison.OrdinalIgnoreCase))return "cfm";
            if(code.StartsWith("pistolFrame",StringComparison.OrdinalIgnoreCase))return "ezh";
            if(code.StartsWith("smgFrame",StringComparison.OrdinalIgnoreCase))return "d81";
            if(code.StartsWith("assaultRifleFrame",StringComparison.OrdinalIgnoreCase))return "dp";
            if(code.StartsWith("sniperFrame",StringComparison.OrdinalIgnoreCase))return "coo";
            if(code.IndexOf("shotgunFrame",StringComparison.OrdinalIgnoreCase)>=0)return "dmq";
            return null;
        }
        private static bool Fits(object slot,object part)=>part!=null&&component.IsInstanceOfType(part)&&(int)slotCount.GetValue(slot)==1&&(bool)Call(match,filter.GetValue(slot),part);
        private static object PartGroup(string family,object part)
        {
            if(family=="bg"&&EnhancementSlotsPlugin.CrossbowExpanded)return EnhancementSlotsPlugin.CrossbowGroup(Tech(part));
            return family=="dmq"||family=="cfm"?(object)Tech(part):Call(kind,Def(part));
        }
        private static Plan BuildPlan(object weapon,object part)
        {
            if(weapon==null||part==null||!firearm.IsInstanceOfType(weapon)||!component.IsInstanceOfType(part)||(int)stack.GetValue(weapon,null)!=1||(int)stack.GetValue(part,null)<1)return null;
            var components=Components(weapon);
            if(components==null||components.Count==0)return BuildPredefinedPlan(weapon,part);
            if(!independent.IsInstanceOfType(provider.GetValue(weapon,null))||components.Count<1||components.Cast<object>().Any(x=>x==null||!component.IsInstanceOfType(x)))return null;
            var subtype=Call(M("bke","ae"),Def(weapon))?.ToString();
            var frames=components.Cast<object>().Where(x=>Family(x)!=null).ToArray();
            string family;
            if(subtype=="Crossbow")
            {
                family="bg";
                var probe=Activator.CreateInstance(T(family));
                var basic=((IDictionary)Call(slots,probe))["basicParts"];
                frames=components.Cast<object>().Where(x=>Fits(basic,x)).ToArray();
            }
            else family=frames.Length==1?Family(frames[0]):null;
            if(family==null||frames.Length!=1)return null;
            var recipe=Activator.CreateInstance(T(family));
            var table=(IDictionary)Call(slots,recipe);
            var inputs=(IDictionary)Activator.CreateInstance(typeof(Dictionary<,>).MakeGenericType(typeof(string),T("coh")));
            var remaining=components.Cast<object>().ToList();
            foreach(string key in table.Keys)
            {
                inputs.Add(key,null);
                if(key.StartsWith("enhancement",StringComparison.Ordinal))continue;
                var matches=remaining.Where(x=>Fits(table[key],x)).ToArray();
                if(matches.Length!=1){if(matches.Length==0&&(bool)optional.GetValue(table[key]))continue;return null;}
                inputs[key]=matches[0];remaining.Remove(matches[0]);
            }
            var optionalKeys=table.Keys.Cast<string>().Where(k=>k.StartsWith("enhancement",StringComparison.Ordinal)).OrderBy(k=>k,StringComparer.Ordinal).ToArray();
            if(remaining.Count>=optionalKeys.Length)return null;
            var seen=new HashSet<object>();var ids=new HashSet<string>(StringComparer.Ordinal);
            for(int i=0;i<remaining.Count;i++)
            {
                var p=remaining[i];var key=optionalKeys[i];
                if(!Fits(table[key],p)||!seen.Add(PartGroup(family,p))||!ids.Add(Tech(p)))return null;
                inputs[key]=p;
            }
            if(!Fits(table[optionalKeys[remaining.Count]],part)||seen.Contains(PartGroup(family,part))||ids.Contains(Tech(part)))return null;
            inputs[optionalKeys[remaining.Count]]=part;
            return new Plan{Recipe=recipe,Family=family,Frame=frames[0],Inputs=inputs};
        }

        // Named or purchased weapons may have no native crafting provenance.
        // Reference recipes validate compatibility only, never replace the weapon.
        private const string RetrofitPartsKey="ube.retrofit.parts";
        private static string[] SavedRetrofitParts(object def)
        {
            var p=Call(props,def);
            var value=p?.GetType().GetProperty("Item").GetValue(p,new object[]{RetrofitPartsKey}) as string;
            return string.IsNullOrEmpty(value)?new string[0]:value.Split(new[]{','},StringSplitOptions.RemoveEmptyEntries);
        }
        private static string AttachmentGroup(string tech,bool crossbow=false)
        {
            if(crossbow&&EnhancementSlotsPlugin.CrossbowExpanded)return EnhancementSlotsPlugin.CrossbowGroup(tech);
            if(tech=="extendedPistolMagazine"||tech=="extendedRifleMagazine"||tech=="shotgunTubeExtension")return "magazine";
            if(tech=="scope"||tech=="anatomicallyAwareScope"||tech=="highResolutionDigitalScope"||tech=="reflexSight")return "scope";
            return tech;
        }
        private static HashSet<string> OccupiedPredefined(object def,bool crossbow)
        {
            var occupied=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string description=((string)Call(M("bk3","a0"),def)??"").ToLowerInvariant();
            string id=((string)Call(technical,def)??"").ToLowerInvariant();
            void AddIf(string token,string text){if(description.Contains(text))occupied.Add(token);}
            AddIf("silencer","silencer");AddIf("magazine","extended magazine");
            AddIf("laserSight","laser sight");AddIf(AttachmentGroup("reflexSight",crossbow),"reflex sight");
            AddIf("rifleBipod","bipod");AddIf("scope","scope");AddIf("scope","integrated optics");
            AddIf("forwardGrip","forward grip");AddIf("barrelCompensator","barrel compensator");
            AddIf("muzzleBrake","muzzle brake");AddIf("smartModule","targeting assistance");
            AddIf("rifleBarrelRetractor","barrel retractor");
            var effects=(IList)Call(M("bke","aa"),def);
            if(effects!=null&&effects.Cast<object>().Any(e=>Equals(F("edm","b").GetValue(e),"rapidReload")))occupied.Add(AttachmentGroup("rapidReloader",crossbow));
            if(effects!=null&&effects.Cast<object>().Any(e=>Equals(F("edm","b").GetValue(e),"polarize")))occupied.Add("polarizer");
            AddIf("crossbowSuperString","especially strong string");
            AddIf(AttachmentGroup("pneumaticReloader",crossbow),"pneumatic reloading mechanism");
            AddIf("component.circularWaveAmplifier","circular wave amplifier");
            AddIf("component.highEfficiencyEnergyConverter","energy converter");
            var saved=SavedRetrofitParts(def);
            if(saved!=null)foreach(var value in saved.Cast<string>())occupied.Add(AttachmentGroup(value,crossbow));
            if(id.StartsWith("rancor",StringComparison.Ordinal)||id.StartsWith("doublebarreledshotgun",StringComparison.Ordinal))occupied.Add("fixedMagazine");
            return occupied;
        }
        private static Plan BuildPredefinedPlan(object weapon,object part)
        {
            var def=Def(weapon);
            if(!T("bke").IsInstanceOfType(def))return null;
            string subtype=Call(M("bke","ae"),def)?.ToString()??"";
            string family,frame,barrel;
            if(new[]{"Pistol_5","Pistol_762","Pistol_9","Pistol_44"}.Contains(subtype)){family="ezh";frame="PistolFrame";barrel=subtype.Substring(7);}
            else if(subtype.StartsWith("Smg_",StringComparison.Ordinal)){family="d81";frame="SmgFrame";barrel=subtype.Substring(4);}
            else if(subtype.StartsWith("AssaultRifle_",StringComparison.Ordinal)){family="dp";frame="AssaultRifleFrame";barrel=subtype.Substring(13);}
            else if(subtype.StartsWith("Sniper_",StringComparison.Ordinal)){family="coo";frame="SniperFrame";barrel=subtype.Substring(7);}
            else if(subtype=="Shotgun_Regular"||subtype=="Shotgun_Combat"){family="dmq";frame=subtype=="Shotgun_Combat"?"xpbl\\CombatShotgunFrame":"xpbl\\ShotgunFrame";barrel=null;}
            else if(subtype=="Crossbow"){family="bg";frame="CrossbowParts";barrel=null;}
            else if(new[]{"Pistol_Laser","Pistol_Plasma","Pistol_Electro"}.Contains(subtype)){family="cfm";frame="EnergyPistolFrame";barrel=null;}
            else return null;
            var recipe=Activator.CreateInstance(T(family));var table=(IDictionary)Call(slots,recipe);
            var keys=table.Keys.Cast<string>().Where(k=>k.StartsWith("enhancement",StringComparison.Ordinal)).OrderBy(k=>k,StringComparer.Ordinal).ToArray();
            if(keys.Length==0||!Fits(table[keys[0]],part))return null;
            var occupied=OccupiedPredefined(def,family=="bg");string group=AttachmentGroup(Tech(part),family=="bg");
            if(occupied.Contains(group)||group=="magazine"&&occupied.Contains("fixedMagazine"))return null;
            int count=occupied.Count(x=>x!="fixedMagazine"&&!(family=="coo"&&x=="scope"));
            if(count>=keys.Length)return null;
            var inputs=(IDictionary)Activator.CreateInstance(typeof(Dictionary<,>).MakeGenericType(typeof(string),T("coh")));
            foreach(string key in table.Keys)inputs.Add(key,null);
            object Load(string path)=>Call(loadComponent,null,"Weapons\\"+path);
            if(family=="bg"||family=="cfm")
            {
                if(family=="cfm")
                {
                    inputs["projector"]=Load(subtype=="Pistol_Laser"?"LaserEmitter":subtype=="Pistol_Plasma"?"PlasmaDischarger":"ElectroshockGenerator");
                    inputs["energyCore"]=Call(loadComponent,null,"EnergyCores\\PlasmaCore");
                }
                var basic=Load(family=="bg"?"CrossbowParts1":"EnergyPistolFrame");
                if(basic==null)return null;
                T("fv").GetProperty("QualityLevel").SetValue(basic,40,null);
                inputs[family=="bg"?"basicParts":"frame"]=basic;
                inputs[keys[0]]=part;
                return new Plan{Recipe=recipe,Family=family,Frame=basic,Inputs=inputs,Predefined=true};
            }
            var barrelItem=Load(barrel==null?"xpbl\\LongShotgunBarrel":"Barrel"+barrel);
            if(barrelItem==null)return null;
            inputs["barrel"]=barrelItem;
            if(family=="coo")inputs["scope"]=Load("Scope");
            inputs[keys[0]]=part;
            for(int i=1;i<=(family=="dmq"?3:4);i++)
            {
                var candidate=Load(frame+i);
                if(candidate==null)continue;
                T("fv").GetProperty("QualityLevel").SetValue(candidate,40,null);
                inputs["frame"]=candidate;
                var check=(IDictionary)Activator.CreateInstance(inputs.GetType());
                foreach(DictionaryEntry entry in inputs)check.Add(entry.Key,entry.Value==null?null:Call(M("coh","fy"),entry.Value));
                var preview=Call(craft,recipe,null,check);
                if(!(bool)valid.GetValue(preview))continue;
                return new Plan{Recipe=recipe,Family=family,Frame=candidate,Inputs=inputs,Predefined=true};
            }
            return null;
        }

        private static object[] CompatibleParts(object player,object weapon)
        {
            if(weapon==null||!firearm.IsInstanceOfType(weapon)||!Safe(player)||!Bag(player).Contains(weapon))return new object[0];
            return Bag(player).Cast<object>().Where(p=>component.IsInstanceOfType(p)&&BuildPlan(weapon,p)!=null)
                .GroupBy(p=>Tech(p)+"|"+T("fv").GetProperty("QualityLevel").GetValue(p,null)).Select(g=>g.First()).ToArray();
        }
        // Validate the full recipe using disposable copies, then apply only the new
        // enhancement to a private copy of the original definition. Existing tuning
        // is not recalculated or applied a second time.
        private static bool TryInstall(object player,object weapon,object part,out string error)
        {
            error=null;
            if(!Safe(player)){error="Cannot modify weapons during combat.";return false;}
            var inventory=Call(getInventory,player);var bag=Bag(player);
            if(!bag.Contains(weapon)||!bag.Contains(part)){error="The weapon or component is no longer in your inventory.";return false;}
            var plan=BuildPlan(weapon,part);
            if(plan==null){error="Incompatible attachment or no available slot.";return false;}
            var input=(IDictionary)Activator.CreateInstance(plan.Inputs.GetType());
            foreach(DictionaryEntry entry in plan.Inputs)input.Add(entry.Key,entry.Value==null?null:Call(M("coh","fy"),entry.Value));
            // Native recipes canonicalize enhancement order. Compute the AP delta
            // against an otherwise identical recipe before adding the new part.
            var priorInput=(IDictionary)Activator.CreateInstance(plan.Inputs.GetType());
            foreach(DictionaryEntry entry in plan.Inputs)priorInput.Add(entry.Key,entry.Value==null||ReferenceEquals(entry.Value,part)?null:Call(M("coh","fy"),entry.Value));
            var prior=Call(craft,plan.Recipe,player,priorInput);
            var priorResult=Call(M("cfe","a"),prior);
            if(!(bool)valid.GetValue(prior)||priorResult==null){error="The original recipe could not be reconstructed.";return false;}
            var preview=Call(craft,plan.Recipe,player,input);
            if(!(bool)valid.GetValue(preview)||!(bool)Call(qualifies,preview,player)){error="You do not meet the crafting requirements for this modification.";return false;}
            var result=Call(M("cfe","a"),preview);
            if(result==null){error="The native recipe rejected this combination.";return false;}
            var original=Def(weapon);var copy=plan.Predefined?null:Call(M("coh","fy"),weapon);var changed=plan.Predefined?Call(M("bk3","tw"),original):Def(copy);
            if(ReferenceEquals(original,changed))throw new InvalidOperationException("Native clone shared the weapon definition.");
            for(Type type=original.GetType();type!=null&&type!=typeof(object);type=type.BaseType)
                foreach(var field in type.GetFields(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.DeclaredOnly))
                    if(field.FieldType.IsValueType||field.FieldType==typeof(string))field.SetValue(changed,field.GetValue(original));
            if(!plan.Predefined){
                var previous=Components(weapon);var componentCopy=(IList)Activator.CreateInstance(previous.GetType());
                foreach(var c in previous)componentCopy.Add(c);
                var properties=Call(props,changed);properties.GetType().GetProperty("Item").SetValue(properties,componentCopy,new object[]{"Components"});
            }
            var newPart=Call(M("coh","fy"),part);stack.SetValue(newPart,1,null);
            var symbols=new List<string>();var method=apply[plan.Family];object[] args;
            if(plan.Family=="dp")args=new object[]{changed,newPart,symbols,null};
            else if(plan.Family=="coo")args=new object[]{changed,Def(plan.Frame),newPart,symbols,null};
            else if(plan.Family=="dmq")args=new object[]{changed,Call(M("bke","ae"),changed),newPart,symbols};
            else if(plan.Family=="bg")args=new object[]{changed,newPart,1f,null};
            else if(plan.Family=="cfm")args=new object[]{changed,newPart,Call(M("bke","ae"),changed)};
            else args=new object[]{changed,newPart,symbols};
            method.Invoke(method.IsStatic?null:plan.Recipe,args);
            if(plan.Family=="bg")
            {
                if(args[3]!=null){error=(string)args[3];return false;}
                float multiplier=(float)args[2];
                if(multiplier!=1)
                {
                    var ranges=(IList)Call(M("bke","l"),changed);
                    var previous=(IList)Call(M("bke","l"),Def(priorResult));
                    var next=(IList)Call(M("bke","l"),Def(result));
                    var rangeType=T("a1q");
                    for(int i=0;i<ranges.Count;i++)
                    {
                        var range=ranges[i];var damageType=Call(M("a1q","c"),range);
                        if(Convert.ToInt32(damageType)!=0)continue;
                        if(!plan.Predefined&&i<previous.Count&&i<next.Count&&Equals(range,previous[i]))ranges[i]=next[i];
                        else
                        {
                            int min=(int)Call(M("a1q","a"),range),max=(int)Call(M("a1q","b"),range);
                            ranges[i]=Activator.CreateInstance(rangeType,damageType,(int)(min*multiplier),(int)(max*multiplier));
                        }
                    }
                }
                if(Convert.ToInt32(Call(kind,Def(part)))==14)Call(M("bk3","i",typeof(string)),changed,Call(M("bk3","a0"),changed)+" It is equipped with an especially strong string.");
                else if(Convert.ToInt32(Call(kind,Def(part)))==15)Call(M("bk3","i",typeof(string)),changed,Call(M("bk3","a0"),changed)+" Its reloading speed is enhanced by a pneumatic reloading mechanism mounted to its sides.");
            }
            var ap=M("bke","v");
            int oldAp=(int)Call(ap,original),priorAp=(int)Call(ap,Def(priorResult)),previewAp=(int)Call(ap,Def(result));
            if(!plan.Predefined)Call(M("bke","a",typeof(int)),changed,Math.Max(1,oldAp+previewAp-priorAp));
            if(!plan.Predefined&&Tech(part)=="rapidReloader")
            {
                // The added on-hit AP effect must use the native canonical AP cost.
                var effects=(IList)Call(M("bke","aa"),changed);
                var canonical=((IList)Call(M("bke","aa"),Def(result))).Cast<object>().LastOrDefault(e=>(string)F("edm","b").GetValue(e)=="rapidReload");
                var addedEffect=effects.Cast<object>().LastOrDefault(e=>(string)F("edm","b").GetValue(e)=="rapidReload");
                if(canonical!=null&&addedEffect!=null)F("edm","d").SetValue(addedEffect,F("edm","d").GetValue(canonical));
            }
            object newProvider;
            if(plan.Predefined)
            {
                var metadata=new List<string>();var saved=SavedRetrofitParts(original);
                if(saved!=null)metadata.AddRange(saved.Cast<string>());
                metadata.Add(Tech(part));
                var p=Call(props,changed);
                if(p==null)throw new InvalidOperationException("Missing native property collection.");
                p.GetType().GetProperty("Item").SetValue(p,string.Join(",",metadata),new object[]{RetrofitPartsKey});
                Call(M("bk3","g",typeof(string)),changed,Call(M("bk3","az"),original));
                Call(visualSet,changed,Call(visual,original));
                newProvider=Activator.CreateInstance(independent,new[]{changed});
            }
            else
            {
            var newComponents=Components(copy);
            var nativeComponents=Components(result);
            if(newComponents==null||nativeComponents==null||nativeComponents.Count!=newComponents.Count+1){error="Incomplete native component data.";return false;}
            // Use the native recipe's component clone (one unit, independent GUID)
            // and canonical sprite suffix; do not guess sprite identifiers.
            var added=nativeComponents.Cast<object>().LastOrDefault(x=>Tech(x)==Tech(part));
            if(added==null){error="The native recipe did not retain the attachment.";return false;}
            stack.SetValue(added,1,null);newComponents.Add(added);
            Call(visualSet,changed,Call(visual,Def(result)));
            if(plan.Family=="bg"){Call(M("bk3","g",typeof(string)),changed,Call(M("bk3","az"),Def(result)));Call(M("bk3","i",typeof(string)),changed,Call(M("bk3","a0"),Def(result)));}
            // Native crafting propagates the highest component rarity.
            Call(M("bk3","a",M("bk3","bc").ReturnType),changed,Call(M("bk3","bc"),Def(result)));
            newProvider=provider.GetValue(copy,null);
            }
            var oldProvider=provider.GetValue(weapon,null);
            double oldCondition=(double)durability.GetValue(weapon,null);int oldMax=(int)maxDurability.GetValue(weapon,null);
            int count=(int)stack.GetValue(part,null);int index=bag.IndexOf(part);
            bool removed=false,changedWeapon=false;
            try
            {
                Call(swap,weapon,newProvider);changedWeapon=true;
                int newMax=(int)maxDurability.GetValue(weapon,null);
                double condition=oldMax>0?oldCondition*newMax/oldMax:oldCondition;
                Call(M("coh","a",typeof(double)),weapon,condition);
                if(count==1){if(!(bool)Call(remove,inventory,part))throw new InvalidOperationException("Component removal failed.");removed=true;}
                else{stack.SetValue(part,count-1,null);Call(notify,inventory,part);}
                return true;
            }
            catch
            {
                if(changedWeapon){Call(swap,weapon,oldProvider);Call(M("coh","a",typeof(double)),weapon,oldCondition);}
                if(removed||!bag.Contains(part))Call(M("dcw","z4",typeof(int),T("coh")),inventory,index,part);
                else if((int)stack.GetValue(part,null)!=count){stack.SetValue(part,count,null);Call(notify,inventory,part);}
                throw;
            }
        }
        private static object SlotWeapon(object window,object slot)
        {
            if(slot==null||!slotType.IsInstanceOfType(slot)||!ReferenceEquals(Call(M("dkk","b"),slot),inventoryGrid.GetValue(window)))return null;
            return Call(M("cqy","x6"),slot);
        }
        private static bool InventoryClick(object __instance,object __0,object __1)
        {
            try
            {
                if(Convert.ToInt32(Call(M("b25","b"),__1))!=3||(bool)Call(M("d4f","a"),null))return true;
                var player=inventoryActor.GetValue(__instance);var weapon=SlotWeapon(__instance,__0);
                if(weapon==null||CompatibleParts(player,weapon).Length==0)return true;
                pages.GetValue(weapon,_=>new Page()).Number=0;
                OpenAt(__0,__instance,weapon);
                return false;
            }
            catch(Exception e){instance.Log.LogError("Retrofit menu: "+e);return true;}
        }
        private static void OpenAt(object slot,object owner,object weapon)
        {
                var p=Call(M("euz","at"),slot);var s=Call(M("euz","a3"),slot);
                int x=(int)pointType.GetField("X").GetValue(p)+(int)s.GetType().GetField("c").GetValue(s)/2;
                int y=(int)pointType.GetField("Y").GetValue(p)+(int)s.GetType().GetField("d").GetValue(s)/2;
                Call(openMenu,null,slot,owner,weapon,Activator.CreateInstance(pointType,x,y),false,true);
        }
        private static void MenuChoices<TList>(object __instance,ref TList __result) where TList:class
        {
            try
            {
                var owner=menuOwner.GetValue(__instance);
                if(owner==null||!T("evh").IsInstanceOfType(owner)||(bool)menuAssign.GetValue(__instance))return;
                var p=inventoryActor.GetValue(owner);var w=menuWeapon.GetValue(__instance);
                var list=(IList)__result;var choices=CompatibleParts(p,w);if(choices.Length==0)return;
                int capacity=Math.Max(0,4-list.Count);
                if(capacity==0)return;
                int perPage=choices.Length>capacity?capacity-1:capacity;
                if(perPage==0)return;
                int pageCount=Math.Max(1,(choices.Length+perPage-1)/perPage);
                int page=pages.GetValue(w,_=>new Page()).Number%pageCount;
                var settings=Call(M("wj","a"),null);
                bool classic=Convert.ToInt32(F("wj","d").GetValue(settings))==1;
                                var size=classic?Activator.CreateInstance(T("esj"),41,41):F("wj","n").GetValue(settings);
                // The game's wheel uses a fixed radius; large/huge native slots
                // are slightly wider than the radius. Keep retrofit controls
                // a few pixels smaller so hit regions never overlap.
                int radius=((int)F("ao4","f").GetValue(__instance)+(int)F("ao4","g").GetValue(__instance))/2;
                int Dim(object s)=>Math.Max((int)F("esj","c").GetValue(s),(int)F("esj","d").GetValue(s));
                int nativeMax=list.Cast<object>().Select(x=>Dim(Call(M("euz","a3"),x))).DefaultIfEmpty(0).Max();
                int controlSize=Math.Min(Dim(size),Math.Min(radius-2,2*radius-nativeMax-4));
                if(controlSize<20)return;
                size=Activator.CreateInstance(T("esj"),controlSize,controlSize);
                foreach(var part in choices.Skip(page*perPage).Take(perPage))
                {
                    var icon=Activator.CreateInstance(iconType);
                    Call(assignIcon,icon,part);
                    F("cqy","f").SetValue(icon,size);
                    int glyph=Math.Min(controlSize-4,classic?32:Dim(F("wj","o").GetValue(settings)));
                    F("cqy","g").SetValue(icon,Activator.CreateInstance(T("esj"),glyph,glyph));
                    Call(M("euz","d",T("esj")),icon,size);
                    var choice=new Choice{Player=p,Weapon=w,Part=part,Menu=__instance};
                    icons.Add(icon,choice);
                    var handler=typeof(WeaponRetrofitPlugin).GetMethod(nameof(ClickHandler),Flags).MakeGenericMethod(T("b25")).Invoke(null,new object[]{choice});
                    Call(M("euz","p",handler.GetType()),icon,handler);
                    list.Add(icon);
                }
                if(pageCount>1)
                {
                    var glyphSize=Activator.CreateInstance(T("esj"),controlSize-4,controlSize-4);
                    var more=Activator.CreateInstance(T("eqw"),new[]{__instance,size,glyphSize});
                    Call(M("euz","g",typeof(string)),more,">>");
                    var offset=F("eb1","g");
                    offset.SetValue(more,Activator.CreateInstance(offset.FieldType,(float)(controlSize/2-7),(float)(controlSize/2-7)));
                    Call(M("euz","d",T("esj")),more,size);
                    var choice=new Choice{Player=p,Weapon=w,Menu=__instance,NextPage=(page+1)%pageCount};
                    var handler=typeof(WeaponRetrofitPlugin).GetMethod(nameof(ClickHandler),Flags).MakeGenericMethod(T("b25")).Invoke(null,new object[]{choice});
                    Call(M("euz","p",handler.GetType()),more,handler);
                    list.Add(more);
                }
            }
            catch(Exception e){instance.Log.LogError("Retrofit choices: "+e);}
        }
        private static EventHandler<TEvent> ClickHandler<TEvent>(Choice choice) where TEvent:EventArgs
        {
            return (sender,eventArgs)=>{
                try
                {
                    int button=Convert.ToInt32(Call(M("b25","b"),eventArgs));
                    if(button==3){Call(closeMenu,choice.Menu);return;}
                    if(button!=1)return;
                    if(choice.NextPage>=0){pages.GetValue(choice.Weapon,_=>new Page()).Number=choice.NextPage;var slot=F("ao4","j").GetValue(choice.Menu);var owner=menuOwner.GetValue(choice.Menu);Call(closeMenu,choice.Menu);OpenAt(slot,owner,choice.Weapon);return;}
                    if(TryInstall(choice.Player,choice.Weapon,choice.Part,out var error))
                    {Call(closeMenu,choice.Menu);Call(M("e4z","c"),null);}
                    else{instance.Log.LogWarning(error);Report(error);Call(closeMenu,choice.Menu);}
                }
                catch(Exception e){instance.Log.LogError("Retrofit installation: "+e);Report("Could not install attachment. The weapon was not modified.");Call(closeMenu,choice.Menu);}
            };
        }
        private static void Report(string text)
        {
            try{var service=Service("ps").Invoke(null,null);if(service!=null)Call(M("ps","am3",typeof(string)),service,text);}
            catch(Exception e){instance.Log.LogWarning(e);}
        }
        private static void Tooltip<TTip>(object __instance,ref TTip __result) where TTip:class
        {
            try
            {
                if(__result==null)return;
                string text=null;
                if(icons.TryGetValue(__instance,out var choice))text="Left-click to install on "+Call(M("bk3","az"),Def(choice.Weapon))+". Right-click to cancel.";
                else if(slotType.IsInstanceOfType(__instance)&&string.Equals((string)Call(M("b3w","x8"),Call(M("dkk","b"),__instance)),"PlayerInventory",StringComparison.Ordinal))
                {
                    var p=Player();var w=Call(M("cqy","x6"),__instance);
                    if(w!=null&&Safe(p)&&Bag(p).Contains(w)&&CompatibleParts(p,w).Length>0)text="Right-click to install a compatible attachment.";
                }
                if(text==null)return;
                var color=tooltipLine.GetParameters()[1].ParameterType.GetProperty("LightGray",Flags).GetValue(null,null);
                var font=((IList)tipRows.GetValue(__result)).Cast<object>()
                    .SelectMany(row=>((IList)F("dl6","a").GetValue(row)).Cast<object>())
                    .Select(fragment=>F("bph","a").GetValue(fragment))
                    .Where(p=>p!=null).Select(p=>(string)F("d22","a").GetValue(p))
                    .LastOrDefault(f=>!string.IsNullOrWhiteSpace(f));
                if(font==null)return;
                var line=Call(tooltipLine,null,font,color,text);
                foreach(var row in (IList)tipRows.GetValue(line))((IList)tipRows.GetValue(__result)).Add(row);
            }
            catch(Exception e){instance.Log.LogWarning("Retrofit tooltip: "+e.GetBaseException().Message);}
        }
    }
}
