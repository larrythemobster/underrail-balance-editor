using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace UnderrailBalance.Testing
{
    public sealed partial class Runner
    {
        private static string AttachmentRegression()
        {
            var load=Map(0x06002f06,"f52076103604d3449ee9a0063df407c930b7d00594ebd01c32ed349ebeb593b4","zp","a");
            var craft=Map(0x060097d2,"0232b5bdb256d2366484995aa3803ceb4452f85a26c0813065a98b2e588d6164","cwp","a");
            var damage=game.ResolveMethod(0x06008973);
            var plugin=AppDomain.CurrentDomain.GetAssemblies().Single(a=>a.GetType("UnderrailBalance.Plugin.PistolReadPatch",false)!=null);
            var flags=BindingFlags.Static|BindingFlags.NonPublic;
            var patch=plugin.GetType("UnderrailBalance.Plugin.PistolReadPatch",true);
            var extra=plugin.GetType("UnderrailBalance.Plugin.FirearmExtraPatch",true);
            var readDamage=patch.GetMethod("ReadDamage",flags).MakeGenericMethod(((MethodInfo)damage).ReturnType.GetGenericArguments()[0]);
            var readAp=patch.GetMethod("ReadAp",flags);
                        // Independent expected profile values supplied by the isolated launch.
            var mode=Environment.GetEnvironmentVariable("UBE_ATTACHMENT_TEST_MODE")??"tuned";
            bool tuned=mode=="tuned";
            if(!tuned&&mode!="vanilla")throw new InvalidOperationException("Unknown test mode "+mode);
            var rows=new List<object>();
            foreach(var spec in new[]{
                new{Recipe="dp",Frame="AssaultRifleFrame1",Caliber="762",Label="plain",Parts=new string[0]},
                new{Recipe="dp",Frame="AssaultRifleFrame1",Caliber="762",Label="scope",Parts=new[]{"Scope"}},
                new{Recipe="dp",Frame="AssaultRifleFrame1",Caliber="762",Label="anatomical",Parts=new[]{"AnatomicallyAwareScope"}},
                new{Recipe="dp",Frame="AssaultRifleFrame1",Caliber="762",Label="digital",Parts=new[]{"HighResolutionDigitalScope"}},
                new{Recipe="dp",Frame="AssaultRifleFrame1",Caliber="762",Label="reflex",Parts=new[]{"ReflexSight"}},
                new{Recipe="dp",Frame="AssaultRifleFrame1",Caliber="762",Label="bipod",Parts=new[]{"Bipod"}},
                new{Recipe="dp",Frame="AssaultRifleFrame1",Caliber="762",Label="magazine",Parts=new[]{"ExtendedRifleMagazine"}},
                new{Recipe="dp",Frame="AssaultRifleFrame1",Caliber="762",Label="rapid",Parts=new[]{"RapidReloader"}},
                new{Recipe="dp",Frame="AssaultRifleFrame1",Caliber="762",Label="compensator",Parts=new[]{"BarrelCompensator"}},
                new{Recipe="dp",Frame="AssaultRifleFrame1",Caliber="762",Label="muzzle",Parts=new[]{"MuzzleBrake"}},
                new{Recipe="dp",Frame="AssaultRifleFrame1",Caliber="762",Label="smart",Parts=new[]{"SmartModule"}},
                new{Recipe="dp",Frame="AssaultRifleFrame1",Caliber="762",Label="five",Parts=new[]{"ExtendedRifleMagazine","RapidReloader","SmartModule","BarrelCompensator","ReflexSight"}},
                new{Recipe="ezh",Frame="PistolFrame1",Caliber="5",Label="pistol plain",Parts=new string[0]},
                new{Recipe="ezh",Frame="PistolFrame1",Caliber="5",Label="pistol laser",Parts=new[]{"LaserSight"}},
                new{Recipe="ezh",Frame="PistolFrame1",Caliber="5",Label="pistol magazine",Parts=new[]{"ExtendedPistolMagazine"}},
                new{Recipe="ezh",Frame="PistolFrame1",Caliber="5",Label="pistol five",Parts=new[]{"LaserSight","ExtendedPistolMagazine","RapidReloader","SmartModule","Silencer"}}})
            foreach(int quality in new[]{20,40,60})
            {
                var recipe=Activator.CreateInstance(T(spec.Recipe));
                var slots=(IDictionary)T("cwp").GetProperty("Slots").GetValue(recipe,null);
                var input=(IDictionary)Activator.CreateInstance(typeof(Dictionary<,>).MakeGenericType(typeof(string),T("coh")));
                foreach(string key in slots.Keys)input.Add(key,null);
                input["frame"]=load.Invoke(null,new object[]{"Weapons\\"+spec.Frame});
                input["barrel"]=load.Invoke(null,new object[]{"Weapons\\Barrel"+spec.Caliber});
                T("fv").GetProperty("QualityLevel").SetValue(input["frame"],quality,null);
                for(int i=0;i<spec.Parts.Length;i++)
                {
                    var part=load.Invoke(null,new object[]{"Weapons\\"+spec.Parts[i]});
                    if(part==null||!input.Contains("enhancement"+(i+1)))throw new InvalidOperationException("Missing enhancement "+spec.Parts[i]);
                    input["enhancement"+(i+1)]=part;
                }
                var result=craft.Invoke(recipe,new[]{null,input});
                var item=M(T("cfe"),"a").Invoke(result,null);
                if(!(bool)T("cfe").GetField("d").GetValue(result)||item==null)throw new InvalidOperationException("Invalid recipe: "+spec.Label+" "+T("cfe").GetField("e").GetValue(result));
                var def=T("coh").GetProperty("Definition").GetValue(item,null);
                Func<int,object> raw=token=>game.ResolveMethod(token).Invoke(def,null);
                Func<string,object> edited=name=>extra.GetMethod(name,flags).Invoke(null,new[]{def});
                var before=((IList)damage.Invoke(def,null))[0].ToString();
                var applied=((IList)readDamage.Invoke(null,new[]{def}))[0].ToString();
                var match=System.Text.RegularExpressions.Regex.Match(before,@"^(\d+)-(\d+) Mechanical$");
                if(!match.Success)throw new InvalidOperationException("Unexpected native damage: "+before);
                bool rifle=spec.Recipe=="dp";
                int low=(int)Math.Round(int.Parse(match.Groups[1].Value)*(rifle?39.0/12:20.0/11),MidpointRounding.AwayFromZero);
                int high=(int)Math.Round(int.Parse(match.Groups[2].Value)*(rifle?55.0/29:40.0/19),MidpointRounding.AwayFromZero);
                if(applied!=low+"-"+high+" Mechanical")throw new InvalidOperationException("Damage override mismatch: "+spec.Label+" Q"+quality+" expected "+low+"-"+high+" got "+applied);
                int nativeAp=(int)raw(0x0600898f);
                int expectedAp=10;
                // This fixture's tuned run uses 40% rapid reduction and zero
                // bipod penalty, not the plugin's additive AP implementation.
                if(spec.Parts.Contains("RapidReloader"))expectedAp-=Math.Max(1,(int)(expectedAp*(tuned?0.4:0.2)));
                if(spec.Parts.Contains("Bipod")&&!tuned)expectedAp+=1;
                if((int)readAp.Invoke(null,new[]{def})!=expectedAp)throw new InvalidOperationException("AP mismatch: "+spec.Label+" Q"+quality);
                string tooltip=null,tooltipError=null;
                try
                {
                    var tooltipBody=Activator.CreateInstance(T("ecs"));
                    Map(0x0600bef2,"be029b6012a5dd66323e7d15c8a04001554976be4cbf4089e09c6890138abc01","cq4","g").Invoke(null,new[]{tooltipBody,item,null});
                    tooltip=(string)M(T("ecs"),"a").Invoke(tooltipBody,null);
                }
                catch(Exception e){tooltipError=e.GetBaseException().Message;}
                rows.Add(new {label=spec.Label,quality,visual=M(T("bk3"),"a3").Invoke(def,null),name=M(T("bk3"),"az").Invoke(def,null),storedDamage=before,damage=applied,
                    capacity=raw(0x0600898b),focus=raw(0x0600899b),ap=raw(0x0600898f),editedAp=readAp.Invoke(null,new[]{def}),crit=raw(0x06008980),editedCrit=edited("Chance"),critBonus=raw(0x06008982),editedCritBonus=edited("Bonus"),
                    precision=raw(0x06008993),editedPrecision=edited("Precision"),burst=raw(0x06008995),editedBurst=edited("BurstPrecision"),
                    rounds=raw(0x06008997),editedRounds=edited("ExtraBurstRounds"),reload=raw(0x06008991),editedReload=edited("ReloadCost"),
                    tooltip,tooltipError});
                if(((IList)damage.Invoke(def,null))[0].ToString()!=before)throw new InvalidOperationException("Native definition mutated.");
            }
            return Json(new{ok=true,suite="attachment-regression",mode,results=rows});
        }
    }
}