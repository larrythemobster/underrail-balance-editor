using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace UnderrailBalance.Testing
{
    public sealed partial class Runner
    {
        private static string SnipeDelayRegression()
        {
            int expected=int.Parse(Environment.GetEnvironmentVariable("UBE_SNIPE_DELAY")??"4000");
            var snipe=Activator.CreateInstance(T("cit"));var aimed=Activator.CreateInstance(T("e77"));
            int actual=(int)Map(0x0600B27B,"40f0a0734cec19ae80ca1c6f2170a2def91d0833dc5b1f2b442cdb02d1cc1360","cit","br").Invoke(snipe,new object[]{null});
            int aimedDelay=(int)Map(0x0600B28B,"51739a710cfaa9cc2bf46eda1dd9a0abe8be1b01e8b6215a17d0826c8e8ddd9b","e77","br").Invoke(aimed,new object[]{null});
            if(actual!=expected||aimedDelay!=500)throw new InvalidOperationException("Unexpected native ability timing: "+actual+"/"+aimedDelay);
            return Json(new{ok=true,snipeDelay=actual,aimedShotDelay=aimedDelay,expected});
        }

        private static string ExistingWeaponRetrofit()
        {
            if(testGameData==null)throw new InvalidOperationException("Disposable session required.");
            var player=LivePlayer();
            var inventory=M(T("efk"),"m").Invoke(player,null);
            var bag=(IList)M(T("dcw"),"z2").Invoke(inventory,null);
            var skills=T("efk").GetProperty("Skills").GetValue(player,null);
            foreach(string skill in new[]{"Mechanics","Electronics","Tailoring","Chemistry","Biology"})
                SetNativeStat(M(T("ech"),"a",typeof(string)).Invoke(skills,new object[]{skill}),3000);
            var plugin=AppDomain.CurrentDomain.GetAssemblies().Single(a=>a.GetType("UnderrailBalance.Plugin.WeaponRetrofitPlugin",false)!=null).GetType("UnderrailBalance.Plugin.WeaponRetrofitPlugin");
            var flags=BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic;
            var install=plugin.GetMethod("TryInstall",flags);var compatible=plugin.GetMethod("CompatibleParts",flags);
            var create=game.ResolveMethod(0x06008903);
            var load=Map(0x06002f06,"f52076103604d3449ee9a0063df407c930b7d00594ebd01c32ed349ebeb593b4","zp","a");
            var def=T("coh").GetProperty("Definition");var id=T("coh").GetProperty("Id");var stack=T("coh").GetProperty("Stacks");
            var dur=T("coh").GetProperty("Durability");var max=T("coh").GetProperty("MaxDurability");
            var ammo=T("cd1").GetProperty("LoadedAmmo");
            string Name(object d)=>(string)M(T("bk3"),"az").Invoke(d,null);
            string Visual(object d)=>(string)M(T("bk3"),"a3").Invoke(d,null);
            string Tech(object d)=>(string)M(T("bk3"),"a5").Invoke(d,null);
            string Damage(object d)=>string.Join(",",((IList)game.ResolveMethod(0x06008973).Invoke(d,null)).Cast<object>().Select(x=>x.ToString()));
            string Effects(object d)=>string.Join(",",((IList)M(T("bke"),"aa").Invoke(d,null)).Cast<object>().Select(x=>T("edm").GetField("b",BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic).GetValue(x)));
            double Precision(object d)=>(double)M(T("bke"),"ab").Invoke(d,null);
            void Add(object item)=>M(T("dcw"),"z3",T("coh"),typeof(bool)).Invoke(inventory,new[]{item,(object)false});
            bool Install(object w,object part,out string error){var args=new[]{player,w,part,null};bool success=(bool)install.Invoke(null,args);error=(string)args[3];return success;}
            bool namedOverrides=Environment.GetEnvironmentVariable("UBE_NAMED_RETROFIT_TEST")=="1";
            var weaponRead=plugin.Assembly.GetType("UnderrailBalance.Plugin.PistolReadPatch",true);
            var extraRead=plugin.Assembly.GetType("UnderrailBalance.Plugin.FirearmExtraPatch",true);
            var nativeDamage=(MethodInfo)game.ResolveMethod(0x06008973);
            var readDamage=weaponRead.GetMethod("ReadDamage",flags).MakeGenericMethod(nativeDamage.ReturnType.GetGenericArguments()[0]);
            var readAp=weaponRead.GetMethod("ReadAp",flags);
            void CheckNamedOverride(object original,object changed,string part)
            {
                if(!namedOverrides)return;
                int nativeBefore=(int)M(T("bke"),"v").Invoke(original,null);
                int nativeAfter=(int)M(T("bke"),"v").Invoke(changed,null);
                int expectedAp=18+nativeAfter-nativeBefore;
                if(part=="RapidReloader")expectedAp=15;
                if((int)readAp.Invoke(null,new[]{original})!=18||(int)readAp.Invoke(null,new[]{changed})!=expectedAp)
                    throw new InvalidOperationException("Named AP override failed: "+Name(changed)+" expected "+expectedAp+" got "+readAp.Invoke(null,new[]{changed}));
                double expectedPrecision=.20+Precision(changed)-Precision(original);
                double editedPrecision=(double)extraRead.GetMethod("Precision",flags).Invoke(null,new[]{changed});
                if(Math.Abs(editedPrecision-expectedPrecision)>.0001)throw new InvalidOperationException("Named precision override lost attachment contribution: "+Name(changed));
                var baseRanges=(IList)nativeDamage.Invoke(original,null);var newRanges=(IList)nativeDamage.Invoke(changed,null);
                var effective=(IList)readDamage.Invoke(null,new[]{changed});
                if(baseRanges.Count==1&&newRanges.Count==1)
                {
                    var type=T("a1q");
                    int oldLo=(int)M(type,"a").Invoke(baseRanges[0],null),oldHi=(int)M(type,"b").Invoke(baseRanges[0],null);
                    int newLo=(int)M(type,"a").Invoke(newRanges[0],null),newHi=(int)M(type,"b").Invoke(newRanges[0],null);
                    int Want(int native,int baseline,int target)=>(int)Math.Round(baseline==0?native+target:native*(double)target/baseline,MidpointRounding.AwayFromZero);
                    int lo=Want(newLo,oldLo,40),hi=Want(newHi,oldHi,60);
                    if((int)M(type,"a").Invoke(effective[0],null)!=Math.Min(lo,hi)||(int)M(type,"b").Invoke(effective[0],null)!=hi)
                        throw new InvalidOperationException("Named damage override lost attachment contribution: "+Name(changed));
                }
            }
            var rows=new List<object>();var errors=new List<string>();var ids=new List<string>();
            foreach(var spec in new[]{
                new[]{"weapons\\ak","ReflexSight","Caliber_762_Std"},
                new[]{"weapons\\beretta99","LaserSight","Caliber_5_Std"},
                new[]{"weapons\\deserteagle","LaserSight","Caliber_44_Std"},
                new[]{"weapons\\mp5","LaserSight","Caliber_86_Std"},
                new[]{"weapons\\blackarrow","Bipod","Caliber_127_Std"},
                new[]{"weapons\\dragunov","Bipod","Caliber_762_Std"},
                new[]{"weapons\\blackarrow","RapidReloader","Caliber_127_Std"},
                new[]{"weapons\\xpbl\\doublebarreledshotgun","xpbl\\ShotgunChoke",""},
                new[]{"weapons\\xpbl\\rancor","VerticalForegrip",""},
                new[]{"weapons\\needler","ReflexSight","Bolts"},
                new[]{"weapons\\rathoundkingcrossbow","CrossbowSuperString","Bolts"},
                new[]{"weapons\\rathoundkingcrossbow","PneumaticReloader","Bolts"},
                new[]{"weapons\\phasegun","SmartModule",""},
                new[]{"weapons\\xpbl\\lemurianblaster","SmartModule",""}})
            {
                try{
                    var w=create.Invoke(null,new object[]{spec[0]});var another=create.Invoke(null,new object[]{spec[0]});var original=def.GetValue(w,null);
                    string name=Name(original),visual=Visual(original),tech=Tech(original),damage=Damage(original),effects=Effects(original);
                    var before=Precision(original);var oldId=id.GetValue(w,null);Add(w);
                    var part=load.Invoke(null,new object[]{"Weapons\\"+spec[1]});stack.SetValue(part,2,null);Add(part);
                    if((int)max.GetValue(w,null)>0)M(T("coh"),"a",typeof(double)).Invoke(w,new object[]{(int)max.GetValue(w,null)*.63});
                    double condition=(double)dur.GetValue(w,null);
                    if(spec[2]!="")((IList)ammo.GetValue(w,null)).Add(Enum.Parse(T("TimelapseVertigo.Rules.Items.AmmoType"),spec[2]));
                    if(!((object[])compatible.Invoke(null,new[]{player,w})).Any(x=>Tech(def.GetValue(x,null))==Tech(def.GetValue(part,null))))throw new InvalidOperationException("Missing candidate");
                    if(!Install(w,part,out var error))throw new InvalidOperationException(error);
                    var changed=def.GetValue(w,null);
                    if(!Equals(oldId,id.GetValue(w,null))||ReferenceEquals(original,changed)||Name(changed)!=name||Visual(changed)!=visual||Tech(changed)!=tech||(spec[1]!="xpbl\\ShotgunChoke"&&spec[1]!="CrossbowSuperString"&&Damage(changed)!=damage)||(spec[1]=="RapidReloader"?!Effects(changed).Split(',').Contains("rapidReload"):Effects(changed)!=effects)||Math.Abs((double)dur.GetValue(w,null)-condition)>.001||!bag.Contains(part)||(int)stack.GetValue(part,null)!=1)throw new InvalidOperationException("Original stats/state changed: name="+Name(changed)+" tech="+Tech(changed)+" damage="+Damage(changed)+" original="+damage+" effects="+Effects(changed)+" condition="+dur.GetValue(w,null)+" old="+condition+" stack="+stack.GetValue(part,null));
                    CheckNamedOverride(original,changed,spec[1]);
                    if(Name(def.GetValue(another,null))!=name||Precision(def.GetValue(another,null))!=before||Effects(def.GetValue(another,null))!=effects)throw new InvalidOperationException("Shared library definition changed");
                    if(Install(w,part,out error)||(int)stack.GetValue(part,null)!=1)throw new InvalidOperationException("Duplicate accepted");
                    ids.Add(oldId.ToString());rows.Add(new{key=spec[0],name,attachment=spec[1],precisionBefore=before,precisionAfter=Precision(changed),damage,damageAfter=Damage(changed),effects,identityPreserved=true});
                    M(T("dcw"),"z5",T("coh")).Invoke(inventory,new[]{part});
                }catch(Exception e){errors.Add(spec[0]+": "+e.ToString());}
            }
            foreach(var spec in new[]{
                new[]{"bg","CrossbowParts1","CrossbowSuperString"},
                new[]{"bg","CrossbowParts2","CrossbowSuperString"},
                new[]{"bg","CrossbowParts3","CrossbowSuperString"},
                new[]{"bg","CrossbowParts4","CrossbowSuperString"},
                new[]{"bg","CrossbowParts5","CrossbowSuperString"},
                new[]{"bg","CrossbowParts1","PneumaticReloader"},
                new[]{"bg","CrossbowParts3","ReflexSight"},
                new[]{"cfm","LaserEmitter","SmartModule"},
                new[]{"cfm","PlasmaDischarger","SmartModule"},
                new[]{"cfm","ElectroshockGenerator","SmartModule"}})
            foreach(int q in new[]{20,40,60,100})
            {
                try{
                    object Make(bool enhanced)
                    {
                        var recipe=Activator.CreateInstance(T(spec[0]));var slots=(IDictionary)T("cwp").GetProperty("Slots").GetValue(recipe,null);
                        var input=(IDictionary)Activator.CreateInstance(typeof(Dictionary<,>).MakeGenericType(typeof(string),T("coh")));
                        foreach(string key in slots.Keys)input.Add(key,null);
                        object Load(string key,int quality){var p=load.Invoke(null,new object[]{key});T("fv").GetProperty("QualityLevel").SetValue(p,quality,null);return p;}
                        if(spec[0]=="bg")input["basicParts"]=Load("Weapons\\"+spec[1],q);
                        else{input["frame"]=Load("Weapons\\EnergyPistolFrame",q);input["projector"]=Load("Weapons\\"+spec[1],q);input["energyCore"]=Load("EnergyCores\\PlasmaCore",q);}
                        if(enhanced)input["enhancement1"]=Load("Weapons\\"+spec[2],40);
                        var r=game.ResolveMethod(0x060097D2).Invoke(recipe,new[]{null,input});
                        var output=M(T("cfe"),"a").Invoke(r,null);
                        if(enhanced){var req=(IDictionary)T("cfe").GetField("b").GetValue(r);File.AppendAllText(Path.Combine(testGameData,"retrofit-requirements.txt"),string.Join("/",spec)+" Q"+q+" "+string.Join(",",req.Keys.Cast<string>().Select(k=>k+"="+req[k]))+Environment.NewLine);}
                        if(output==null||!(bool)T("cfe").GetField("d").GetValue(r))throw new InvalidOperationException("Native craft failed");
                        return output;
                    }
                    var w=Make(false);var expected=Make(true);var oldId=id.GetValue(w,null);Add(w);
                    var part=load.Invoke(null,new object[]{"Weapons\\"+spec[2]});T("fv").GetProperty("QualityLevel").SetValue(part,40,null);Add(part);
                    if(!Install(w,part,out var error))throw new InvalidOperationException(error);
                    var a=def.GetValue(w,null);var b=def.GetValue(expected,null);
                    string Signature(object d)=>string.Join("|",new[]{"ab","ai","y","aj","v","f","k"}.Select(n=>M(T("bke"),n).Invoke(d,null).ToString()))+"|"+Damage(d)+"|"+Visual(d);
                    if(!Equals(oldId,id.GetValue(w,null))||Signature(a)!=Signature(b))throw new InvalidOperationException("Native comparison failed "+Signature(a)+" != "+Signature(b));
                    ids.Add(oldId.ToString());rows.Add(new{family=spec[0],model=spec[1],q,attachment=spec[2],name=Name(a),stats=Signature(a)});
                }catch(Exception e){errors.Add(string.Join("/",spec)+" Q"+q+": "+e.ToString());}
            }
            // Exercise every added slot, including non-contiguous inputs and actual
            // successive inventory installs. Compare against native full recipes.
            foreach(var spec in new[]{
                new[]{"bg","CrossbowParts3","CrossbowSuperString","PneumaticReloader","Scope","ReflexSight","LaserSight"},
                new[]{"bg","CrossbowParts3","CrossbowSuperString","RapidReloader","Scope","ReflexSight","LaserSight"},
                new[]{"bg","CrossbowParts3","Scope","ReflexSight"},
                new[]{"dmq","xpbl\\ShotgunFrame1","xpbl\\ShotgunChoke","xpbl\\ShotgunTubeExtension","VerticalForegrip","LaserSight","ReflexSight"},
                new[]{"dmq","xpbl\\CombatShotgunFrame1","xpbl\\ShotgunChoke","xpbl\\ShotgunTubeExtension","VerticalForegrip","LaserSight","ReflexSight"}})
            {
                try
                {
                    var recipe=Activator.CreateInstance(T(spec[0]));
                    var table=(IDictionary)T("cwp").GetProperty("Slots").GetValue(recipe,null);
                    if(table.Keys.Cast<string>().Count(k=>k.StartsWith("enhancement"))!=5)throw new InvalidOperationException("Expected five slots");
                    var controls=CraftingControls(recipe);
                    object Load(string path){var p=load.Invoke(null,new object[]{"Weapons\\"+path});if(p==null)throw new InvalidOperationException("Missing "+path);T("fv").GetProperty("QualityLevel").SetValue(p,40,null);return p;}
                    var filter=T("cgo").GetFields(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic).Single(f=>f.FieldType.FullName=="cb6");
                    var matches=M(T("cb6"),"ahb",T("coh"));
                    var names=spec.Skip(2).Where(n=>(bool)matches.Invoke(filter.GetValue(table["enhancement1"]),new[]{Load(n)})).ToArray();
                    if(names.Length!=spec.Length-2)throw new InvalidOperationException("Missing legal enhancement: "+string.Join(",",spec.Skip(2).Except(names)));
                    object Make(string[] parts,bool gap=false,bool invalid=false)
                    {
                        var input=(IDictionary)Activator.CreateInstance(typeof(Dictionary<,>).MakeGenericType(typeof(string),T("coh")));
                        foreach(string key in table.Keys)input.Add(key,null);
                        if(spec[0]=="bg")input["basicParts"]=Load(spec[1]);
                        else{input["frame"]=Load(spec[1]);input["barrel"]=Load("xpbl\\LongShotgunBarrel");}
                        for(int n=0;n<parts.Length;n++)input["enhancement"+(gap?5-parts.Length+n+1:n+1)]=Load(parts[n]);
                        var result=game.ResolveMethod(0x060097D2).Invoke(recipe,new[]{null,input});
                        bool valid=(bool)T("cfe").GetField("d").GetValue(result);
                        if(invalid){if(valid)throw new InvalidOperationException("Invalid combination accepted");return null;}
                        if(!valid)throw new InvalidOperationException("Craft rejected: "+T("cfe").GetField("e").GetValue(result));
                        return M(T("cfe"),"a").Invoke(result,null);
                    }
                    string Sig(object item){var d=def.GetValue(item,null);return string.Join("|",new[]{"ab","ai","y","aj","v","f","k"}.Select(n=>M(T("bke"),n).Invoke(d,null)))+"|"+Damage(d)+"|"+Visual(d)+"|"+Effects(d);}
                    var full=Make(names);var gapItem=Make(names,true);
                    if(Sig(full)!=Sig(gapItem))throw new InvalidOperationException("Gap crafting changed stats");
                    Make(new[]{names[0],names[0]},false,true);
                    if(spec[0]=="bg"){
                        Make(new[]{"Scope","HighResolutionDigitalScope"},false,true);
                        Make(new[]{"PneumaticReloader","RapidReloader"},false,true);
                        Make(new[]{"ReflexSight","ReflexSight"},false,true);
                    }
                    var weapon=Make(new string[0]);Add(weapon);var oldId=id.GetValue(weapon,null);
                    foreach(var n in names)
                    {
                        var part=Load(n);Add(part);
                        if(!Install(weapon,part,out var error))throw new InvalidOperationException(n+": "+error);
                    }
                    if(Sig(weapon)!=Sig(full))throw new InvalidOperationException("Multi-retrofit differs: "+Sig(weapon)+" != "+Sig(full));
                    var props=M(T("bk3"),"a7").Invoke(def.GetValue(weapon,null),null);
                    var retained=(IList)props.GetType().GetProperty("Item").GetValue(props,new object[]{"Components"});
                    int expected=(spec[0]=="bg"?1:2)+names.Length;
                    if(retained.Count!=expected||!Equals(oldId,id.GetValue(weapon,null)))throw new InvalidOperationException("Components or identity lost");
                    var dupe=Load(names[0]);Add(dupe);if(Install(weapon,dupe,out var duplicateError))throw new InvalidOperationException("Duplicate retrofit accepted");
                    ids.Add(oldId.ToString());
                    rows.Add(new{family=spec[0],model=spec[1],slots=5,installed=names,stats=Sig(weapon),controls,components=retained.Count});
                }
                catch(Exception e){errors.Add("Expanded slots "+spec[1]+": "+e.ToString());}
            }
            File.WriteAllLines(Path.Combine(testGameData,"existing-retrofit-ids.txt"),ids.ToArray());
            return Json(new{ok=errors.Count==0,results=rows,errors});
        }
        private static string ExistingWeaponInventory()
        {
            if(testGameData==null)throw new InvalidOperationException("Disposable session required.");
            var player=LivePlayer();
            var bag=(IList)M(T("dcw"),"z2").Invoke(M(T("efk"),"m").Invoke(player,null),null);
            var wanted=new HashSet<string>(File.ReadAllLines(Path.Combine(testGameData,"existing-retrofit-ids.txt")));
            var rows=new List<object>();
            foreach(var w in bag.Cast<object>())
            {
                var id=T("coh").GetProperty("Id").GetValue(w,null).ToString();
                if(!wanted.Contains(id))continue;
                var def=T("coh").GetProperty("Definition").GetValue(w,null);
                var props=M(T("bk3"),"a7").Invoke(def,null);
                var metadata=props.GetType().GetProperty("Item").GetValue(props,new object[]{"ube.retrofit.parts"}) as string;
                if(string.IsNullOrEmpty(metadata)){var components=(IList)props.GetType().GetProperty("Item").GetValue(props,new object[]{"Components"});if(components==null||components.Count<2)throw new InvalidOperationException("Missing retrofit components for "+id);metadata=string.Join("|",components.Cast<object>().Select(c=>{var d=T("coh").GetProperty("Definition").GetValue(c,null);return M(T("bk3"),"a5").Invoke(d,null)+":"+M(T("bk3"),"a3").Invoke(d,null)+":"+T("fv").GetProperty("QualityLevel").GetValue(c,null);}));}
                rows.Add(new{id,tech=M(T("bk3"),"a5").Invoke(def,null),name=M(T("bk3"),"az").Invoke(def,null),visual=M(T("bk3"),"a3").Invoke(def,null),
                    stats=string.Join("|",new[]{"ab","ai","y","aj","v","f","k"}.Select(n=>M(T("bke"),n).Invoke(def,null).ToString())),
                    damage=string.Join(",",((IList)game.ResolveMethod(0x06008973).Invoke(def,null)).Cast<object>().Select(x=>x.ToString())),
                    effects=((IList)M(T("bke"),"aa").Invoke(def,null)).Cast<object>().Select(x=>T("edm").GetField("b",BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic).GetValue(x)).ToArray(),
                    condition=T("coh").GetProperty("Durability").GetValue(w,null),loaded=((IList)T("cd1").GetProperty("LoadedAmmo").GetValue(w,null)).Cast<object>().Select(x=>x.ToString()).ToArray(),metadata});
            }
            if(rows.Count!=wanted.Count)throw new InvalidOperationException("Missing retrofitted weapons: "+rows.Count+"/"+wanted.Count);
            return Json(new{ok=true,results=rows});
        }
        private static string ExistingWeaponSurvey()
        {
            if(testGameData==null)throw new InvalidOperationException("Disposable session required.");
            var root=Path.Combine(Path.GetDirectoryName(game.Assembly.Location),"Data","Rules","Items");
            var create=game.ResolveMethod(0x06008903);
            var rows=new List<object>();var errors=new List<string>();
            foreach(var path in Directory.GetFiles(Path.Combine(root,"weapons"),"*.item",SearchOption.AllDirectories))
            {
                var key=path.Substring(root.Length+1);key=key.Substring(0,key.Length-5);
                try{
                    var item=create.Invoke(null,new object[]{key});if(item==null)continue;
                    var def=T("coh").GetProperty("Definition").GetValue(item,null);
                    if(!T("bke").IsInstanceOfType(def))continue;
                    var p=M(T("bk3"),"a7").Invoke(def,null);
                    var effects=(IList)M(T("bke"),"aa").Invoke(def,null);
                    rows.Add(new{key,itemType=item.GetType().Name,subtype=M(T("bke"),"ae").Invoke(def,null)?.ToString(),name=M(T("bk3"),"az").Invoke(def,null),
                        tech=M(T("bk3"),"a5").Invoke(def,null),description=M(T("bk3"),"a0").Invoke(def,null),visual=M(T("bk3"),"a3").Invoke(def,null),
                        provider=T("coh").GetProperty("DefinitionProvider").GetValue(item,null).GetType().Name,
                        stats=string.Join("|",new[]{"ab","ai","y","aj","v","f","k"}.Select(n=>M(T("bke"),n).Invoke(def,null).ToString())),
                        effects=effects==null?null:effects.Cast<object>().Select(e=>T("edm").GetField("b",BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic).GetValue(e)).ToArray(),
                        props=((IEnumerable)p.GetType().GetProperty("Properties").GetValue(p,null)).Cast<object>().Select(x=>x.ToString()).ToArray()});
                }catch(Exception e){errors.Add(key+" "+e.GetBaseException().Message);}
            }
            return Json(new{ok=true,results=rows,errors});
        }
    }
}
