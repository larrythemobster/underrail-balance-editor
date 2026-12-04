using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace UnderrailBalance.Testing
{
    public sealed partial class Runner
    {
        private static string RetrofitTransaction()
        {
            if(testGameData==null)throw new InvalidOperationException("Disposable session required.");
            var player=LivePlayer();var inventory=M(T("efk"),"m").Invoke(player,null);
            var bag=(IList)M(T("dcw"),"z2").Invoke(inventory,null);
            var skills=T("efk").GetProperty("Skills").GetValue(player,null);
            foreach(string skill in new[]{"Mechanics","Electronics","Tailoring","Chemistry","Biology"})
                SetNativeStat(M(T("ech"),"a",typeof(string)).Invoke(skills,new object[]{skill}),300);
            var plugin=AppDomain.CurrentDomain.GetAssemblies().Single(a=>a.GetType("UnderrailBalance.Plugin.WeaponRetrofitPlugin",false)!=null).GetType("UnderrailBalance.Plugin.WeaponRetrofitPlugin");
            var flags=BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic;
            var install=plugin.GetMethod("TryInstall",flags);var compatible=plugin.GetMethod("CompatibleParts",flags);
            var load=Map(0x06002f06,"f52076103604d3449ee9a0063df407c930b7d00594ebd01c32ed349ebeb593b4","zp","a");
            var craft=Map(0x060097d2,"0232b5bdb256d2366484995aa3803ceb4452f85a26c0813065a98b2e588d6164","cwp","a");
            var def=T("coh").GetProperty("Definition");var stack=T("coh").GetProperty("Stacks");
            var ammo=T("cd1").GetProperty("LoadedAmmo");var id=T("coh").GetProperty("Id");
            var dur=T("coh").GetProperty("Durability");var max=T("coh").GetProperty("MaxDurability");
            string Visual(object w)=>(string)M(T("bk3"),"a3").Invoke(def.GetValue(w,null),null);
            string Name(object w)=>(string)M(T("bk3"),"az").Invoke(def.GetValue(w,null),null);
            IList Components(object w){var p=M(T("bk3"),"a7").Invoke(def.GetValue(w,null),null);return p.GetType().GetProperty("Item").GetValue(p,new object[]{"Components"}) as IList;}
            string Stats(object w)=>string.Join("|",new[]{"ab","ai","y","aj","v","f"}.Select(n=>M(T("bke"),n).Invoke(def.GetValue(w,null),null).ToString()))+"|"+string.Join(",",((IList)game.ResolveMethod(0x06008973).Invoke(def.GetValue(w,null),null)).Cast<object>().Select(x=>x.ToString()));
            void Add(object item)=>M(T("dcw"),"z3",T("coh"),typeof(bool)).Invoke(inventory,new[]{item,(object)false});
            bool Install(object w,object part,out string error){var args=new[]{player,w,part,null};bool success=(bool)install.Invoke(null,args);error=(string)args[3];return success;}
            var patch=Harmony.GetPatchInfo(game.ResolveMethod(0x0600250F));
            if(patch==null||!patch.Owners.Contains("BepInEx.Plugin.underrailbalance.retrofit"))throw new InvalidOperationException("Retrofit plugin inactive.");
            var rows=new List<object>();var campaignIds=new List<string>();var rejectionRows=new List<string>();
            bool native=Environment.GetEnvironmentVariable("UBE_RETROFIT_NATIVE")=="1";
            foreach(var spec in new[]{
                new{recipe="ezh",frame="Weapons\\PistolFrame1",barrel="Weapons\\Barrel5",scope=false,oldPart="ExtendedPistolMagazine",part=native?"LaserSight":"ReflexSight",caliber="5"},
                new{recipe="d81",frame="Weapons\\SmgFrame1",barrel="Weapons\\Barrel5",scope=false,oldPart="RapidReloader",part=native?"LaserSight":"ReflexSight",caliber="5"},
                new{recipe="dp",frame="Weapons\\AssaultRifleFrame1",barrel="Weapons\\Barrel86",scope=false,oldPart="Bipod",part=native?"ReflexSight":"LaserSight",caliber="86"},
                new{recipe="coo",frame="Weapons\\SniperFrame1",barrel="Weapons\\Barrel762",scope=true,oldPart="Bipod",part="RapidReloader",caliber="762"},
                new{recipe="dmq",frame="Weapons\\xpbl\\ShotgunFrame1",barrel="Weapons\\xpbl\\LongShotgunBarrel",scope=false,oldPart="",part=native?"Choke":"LaserSight",caliber=""},
                new{recipe="dmq",frame="Weapons\\xpbl\\CombatShotgunFrame1",barrel="Weapons\\xpbl\\LongShotgunBarrel",scope=false,oldPart="",part=native?"Choke":"ReflexSight",caliber=""}})
            foreach(int q in new[]{20,40,100})
            {
                if(native&&spec.recipe=="dmq")continue;
                object Make(params string[] parts){
                    var recipe=Activator.CreateInstance(T(spec.recipe));var slots=(IDictionary)T("cwp").GetProperty("Slots").GetValue(recipe,null);
                    var inputs=(IDictionary)Activator.CreateInstance(typeof(Dictionary<,>).MakeGenericType(typeof(string),T("coh")));
                    foreach(string key in slots.Keys)inputs.Add(key,null);
                    inputs["frame"]=load.Invoke(null,new object[]{spec.frame});inputs["barrel"]=load.Invoke(null,new object[]{spec.barrel});
                    T("fv").GetProperty("QualityLevel").SetValue(inputs["frame"],q,null);
                    if(spec.scope)inputs["scope"]=load.Invoke(null,new object[]{"Weapons\\Scope"});
                    int i=0;foreach(string s in parts.Where(x=>!string.IsNullOrEmpty(x)))inputs["enhancement"+(++i)]=load.Invoke(null,new object[]{"Weapons\\"+s});
                    var r=craft.Invoke(recipe,new[]{null,inputs});var w=M(T("cfe"),"a").Invoke(r,null);
                    if(w==null||!(bool)T("cfe").GetField("d").GetValue(r))throw new InvalidOperationException("Craft "+spec.frame+" "+string.Join(",",parts));
                    return w;
                }
                var gun=Make(spec.oldPart);var original=Make(spec.oldPart);var fresh=Make(spec.oldPart,spec.part);
                Add(gun);
                var part=load.Invoke(null,new object[]{"Weapons\\"+spec.part});int count=q==40?2:1;stack.SetValue(part,count,null);Add(part);
                var bad=load.Invoke(null,new object[]{"Weapons\\Barrel5"});Add(bad);
                var oldId=id.GetValue(gun,null);int components=Components(gun).Count;
                var oldDefinition=def.GetValue(gun,null);var oldComponents=Components(gun);string oldStats=Stats(gun);
                M(T("coh"),"a",typeof(double)).Invoke(gun,new object[]{(int)max.GetValue(gun,null)*.63});
                if(spec.caliber!="")((IList)ammo.GetValue(gun,null)).Add(Enum.Parse(T("TimelapseVertigo.Rules.Items.AmmoType"),"Caliber_"+spec.caliber+"_Std"));
                var custom=T("coh").GetProperty("CustomProperties").GetValue(gun,null);custom.GetType().GetProperty("Item").SetValue(custom,"retained",new object[]{"ube.retrofit"});
                var candidates=(object[])compatible.Invoke(null,new[]{player,gun});
                if(!candidates.Any(c=>Name(c)==Name(part)))throw new InvalidOperationException("Missing candidate "+spec.frame+" "+spec.part+" metadata "+string.Join(",",Components(gun).Cast<object>().Select(Name)));
                if(Install(gun,bad,out var rejected)||!bag.Contains(bad)||Components(gun).Count!=components)throw new InvalidOperationException("Incompatible part consumed.");
                                if(q==20){
                    var mechanics=M(T("ech"),"a",typeof(string)).Invoke(skills,new object[]{"Mechanics"});
                    var electronics=M(T("ech"),"a",typeof(string)).Invoke(skills,new object[]{"Electronics"});
                    SetNativeStat(mechanics,0);SetNativeStat(electronics,0);
                    bool failed=Install(gun,part,out var skillError);
                    SetNativeStat(mechanics,300);SetNativeStat(electronics,300);
                    if(failed||!bag.Contains(part)||Components(gun).Count!=components||Stats(gun)!=oldStats||string.IsNullOrEmpty(skillError))throw new InvalidOperationException("Skill rejection failed "+spec.frame);
                    rejectionRows.Add(spec.recipe+" insufficient skill");
                    var unavailable=load.Invoke(null,new object[]{"Weapons\\"+spec.part});
                    if(Install(gun,unavailable,out rejected)||Components(gun).Count!=components)throw new InvalidOperationException("Missing component accepted.");
                    rejectionRows.Add(spec.recipe+" missing component");
                }
                if(!Install(gun,part,out var error))throw new InvalidOperationException("Install failed "+spec.frame+" Q"+q+" "+error);
                if(!id.GetValue(gun,null).Equals(oldId)||!bag.Contains(gun)||Components(gun).Count!=components+1||Stats(gun)!=Stats(fresh)||Visual(gun)!=Visual(fresh))throw new InvalidOperationException("Stats or identity changed "+spec.frame+" Q"+q+" actual "+Stats(gun)+" expected "+Stats(fresh)+" visuals "+Visual(gun)+" / "+Visual(fresh));
                if(oldComponents.Count!=components||ReferenceEquals(oldDefinition,def.GetValue(gun,null)))throw new InvalidOperationException("Original definition was not isolated.");
                if((int)stack.GetValue(Components(gun).Cast<object>().Last(),null)!=1)throw new InvalidOperationException("Stored attachment contains multiple units.");
                if(count==1?bag.Contains(part):(!bag.Contains(part)||(int)stack.GetValue(part,null)!=1))throw new InvalidOperationException("Wrong part count.");
                var duplicate=load.Invoke(null,new object[]{"Weapons\\"+spec.part});Add(duplicate);
                if(Install(gun,duplicate,out rejected)||!bag.Contains(duplicate)||Components(gun).Count!=components+1)throw new InvalidOperationException("Duplicate accepted.");
                var restored=gun;
                var marker=T("coh").GetProperty("CustomProperties").GetValue(restored,null);
                if(Stats(restored)!=Stats(gun)||!id.GetValue(restored,null).Equals(oldId)||Math.Abs((double)dur.GetValue(restored,null)/(int)max.GetValue(restored,null)-.63)>.001||!Equals(marker.GetType().GetProperty("Item").GetValue(marker,new object[]{"ube.retrofit"}),"retained")||((IList)ammo.GetValue(restored,null)).Count!=((IList)ammo.GetValue(gun,null)).Count||Components(original).Count!=components)throw new InvalidOperationException("Roundtrip state mismatch.");
                campaignIds.Add(oldId.ToString());
                File.AppendAllText(Path.Combine(testGameData,"retrofit-progress.txt"),spec.frame+" Q"+q+" PASS"+Environment.NewLine);
                rows.Add(new{spec.recipe,q,name=Name(gun),components=Components(gun).Count,stats=Stats(gun),visual=Visual(gun),count,statePreserved=true});
                // Remove unrelated test components to avoid duplicate candidates in later cases.
                foreach(var x in new[]{bad,duplicate,part})if(bag.Contains(x))M(T("dcw"),"z5",T("coh")).Invoke(inventory,new[]{x});
            }
            File.WriteAllLines(Path.Combine(testGameData,"retrofit-ids.txt"),campaignIds.ToArray());
            return Json(new{ok=true,suite="retrofit-transaction",results=rows,rejections=rejectionRows});
        }
    }
}
