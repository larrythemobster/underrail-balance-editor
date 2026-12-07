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
        private static string NamedMatrix()
        {
            if(testGameData==null)throw new InvalidOperationException("Disposable session required.");
            var create=Map(0x06008903,"2230a9bcf0a95e8c3a1240312e5e019e83a57463edc021f1adc7995493823f6b","ez2","a");
            var ap=Map(0x06009cb1,"eba0a4450e4fc07dd013c97560170509b89da1bde7ff52674f3045577686149d","dcu","av");
            var tip=Map(0x0600bef2,"be029b6012a5dd66323e7d15c8a04001554976be4cbf4089e09c6890138abc01","cq4","g");
            var damage=(MethodInfo)game.ResolveMethod(0x06008973);
            var plugin=AppDomain.CurrentDomain.GetAssemblies().Single(a=>a.GetType("UnderrailBalance.Plugin.PistolReadPatch",false)!=null);
            var flags=BindingFlags.Static|BindingFlags.NonPublic;
            var patch=plugin.GetType("UnderrailBalance.Plugin.PistolReadPatch",true);
            var extra=plugin.GetType("UnderrailBalance.Plugin.FirearmExtraPatch",true);
            var readDamage=patch.GetMethod("ReadDamage",flags).MakeGenericMethod(damage.ReturnType.GetGenericArguments()[0]);
            var readAp=patch.GetMethod("ReadAp",flags);
            var expected=new Dictionary<string,Dictionary<string,decimal>>(StringComparer.Ordinal);
            Dictionary<string,decimal> current=null;
            foreach(string line in File.ReadAllLines(Path.Combine(BepInEx.Paths.ConfigPath,"underrailbalance.firearms.cfg")))
            {
                if(line.StartsWith("[")){current=new Dictionary<string,decimal>();expected.Add(line.Trim('[',']'),current);}
                else if(current!=null){var parts=line.Split('=');if(parts.Length==2)current.Add(parts[0],decimal.Parse(parts[1],System.Globalization.CultureInfo.InvariantCulture));}
            }
            bool live=Environment.GetEnvironmentVariable("UBE_NAMED_MATRIX_LIVE")=="1";
            var livePlayer=live?LivePlayer():null;
            var rows=new List<object>();var visited=new HashSet<string>(StringComparer.Ordinal);
            var root=Path.Combine(Path.GetDirectoryName(game.Assembly.Location),"Data","Rules","Items");
            foreach(var file in Directory.GetFiles(Path.Combine(root,"weapons"),"*.item",SearchOption.AllDirectories).OrderBy(x=>x))
            {
                var path=file.Substring(root.Length+1);path=path.Substring(0,path.Length-5);
                var item=create.Invoke(null,new object[]{path});
                if(item==null)continue;
                var def=T("coh").GetProperty("Definition").GetValue(item,null);
                if(!T("bke").IsInstanceOfType(def))continue;
                string id=(string)M(T("bk3"),"a5").Invoke(def,null),visual=(string)M(T("bk3"),"a3").Invoke(def,null);
                string key="weapon:"+id+"@"+visual;
                if(!expected.TryGetValue(key,out var values)||!visited.Add(key))continue;
                int storedAp=(int)game.ResolveMethod(0x0600898f).Invoke(def,null);
                var before=((IList)damage.Invoke(def,null)).Cast<object>().Select(x=>x.ToString()).ToArray();
                var after=((IList)readDamage.Invoke(null,new[]{def})).Cast<object>().Select(x=>x.ToString()).ToArray();
                if(before.Length!=after.Length)throw new InvalidOperationException("Damage types changed: "+key);
                for(int i=0;i<before.Length;i++)
                {
                    var match=System.Text.RegularExpressions.Regex.Match(before[i],@"^(\d+)-(\d+) (.+)$");
                    if(!match.Success)throw new InvalidOperationException("Unrecognized damage "+before[i]);
                    int lo=int.Parse(match.Groups[1].Value),hi=int.Parse(match.Groups[2].Value);
                    if(values.TryGetValue("damageMin",out decimal fixedLo)){lo=(int)fixedLo;hi=(int)values["damageMax"];}
                    else if(match.Groups[3].Value=="Mechanical"||key.Contains("phaseGun")||before.Length>1)
                    {lo=(int)Math.Round(lo*1.5,MidpointRounding.AwayFromZero);hi=(int)Math.Round(hi*1.5,MidpointRounding.AwayFromZero);}
                    if(after[i]!=lo+"-"+hi+" "+match.Groups[3].Value)throw new InvalidOperationException("Damage mismatch "+key+" "+after[i]+" expected "+lo+"-"+hi);
                }
                double Edited(string name)=>Convert.ToDouble(extra.GetMethod(name,flags).Invoke(null,new[]{def}));
                void Equal(double observed,double want,string field){if(Math.Abs(observed-want)>0.0001)throw new InvalidOperationException(key+" "+field+": "+observed+" expected "+want);}
                Equal((int)readAp.Invoke(null,new[]{def}),(double)values["baseAttackAp"],"read AP");
                Equal(Edited("Chance"),(double)values["criticalChance"]/100.0,"crit");
                Equal(Edited("Bonus"),(double)values["criticalDamageBonus"]/100.0,"crit damage");
                Equal(Edited("Precision"),(double)values["precisionBonus"]/100.0,"precision");
                if(values.TryGetValue("burstPrecision",out decimal burst))
                {Equal(Edited("BurstPrecision"),(double)burst/100.0,"burst precision");Equal(Edited("ExtraBurstRounds"),(double)values["extraBurstRounds"],"burst rounds");}
                Equal(Edited("ReloadCost"),(double)values["reloadCostPercent"]/100.0,"reload");
                var actor=Activator.CreateInstance(T("efk"));
                var abilities=T("efk").GetProperty("BaseAbilities").GetValue(actor,null);
                SetNativeStat(M(T("bn2"),"b",typeof(string)).Invoke(abilities,new object[]{"Dexterity"}),5);
                var defaults=(IDictionary)T("efk").GetProperty("DefaultWeapons").GetValue(actor,null);
                foreach(var slot in Enum.GetValues(defaults.GetType().GetGenericArguments()[0]))defaults[slot]=item;
                var offense=T("efk").GetProperty("Offense").GetValue(actor,null);M(T("dcu"),"o").Invoke(offense,null);
                Equal((int)ap.Invoke(offense,null),(double)values["baseAttackAp"],"native attack AP");
                double nativeRange=Convert.ToDouble(game.ResolveMethod(0x0600897a).Invoke(def,null));
                double maximumRange=Convert.ToDouble(game.ResolveMethod(0x06008978).Invoke(def,null));
                double expectedRange=maximumRange<=0?nativeRange:Math.Min(maximumRange,Math.Max(.25,(nativeRange>0?nativeRange:maximumRange)*.75));
                double expectedMaximum=maximumRange<=0?maximumRange:values.TryGetValue("maximumRangeTiles",out var maxTiles)?(double)maxTiles:Math.Max(.25,maximumRange*(double)values["maximumRangePercent"]/100.0);
                expectedRange=expectedMaximum<=0?nativeRange:Math.Min(expectedMaximum,values.TryGetValue("optimalRangeTiles",out var optTiles)?(double)optTiles:Math.Max(.25,(nativeRange>0?nativeRange:maximumRange)*.75));
                Equal(Edited("MaximumRange"),expectedMaximum,"maximum range");
                Equal(Edited("OptimalRange"),expectedRange,"optimal range");
                var context=Activator.CreateInstance(T("eoj"),new[]{actor,item,item});
                var attack=Activator.CreateInstance(T("c91"));
                var nativeTargetRange=Map(0x060082f2,"e8a19a3d322e9bd5427be28a7c66f8d208f94db1ccf1ab6681997ac034ca988f","bon","f0");
                double actionRange=Convert.ToDouble(nativeTargetRange.Invoke(attack,new[]{context}));
                Equal(actionRange,expectedMaximum,"native attack targeting range");
                string tooltip=null,tooltipError=null;
                try
                {
                    var body=Activator.CreateInstance(T("ecs"));tip.Invoke(null,new[]{body,item,live?livePlayer:actor});
                    tooltip=(string)M(T("ecs"),"a").Invoke(body,null);
                }
                catch(TargetInvocationException e) when(!live&&e.GetBaseException() is NullReferenceException)
                {tooltipError="Detached actor has no world/UI context";}
                if(live)
                {
                    if(string.IsNullOrWhiteSpace(tooltip))throw new InvalidOperationException("Missing live tooltip "+key);
                    var rangeMatch=System.Text.RegularExpressions.Regex.Match(tooltip,@"Range:\s*(\d+(?:[.,]\d+)?)");
                    if(!rangeMatch.Success)throw new InvalidOperationException("Missing live range tooltip "+key);
                    Equal(double.Parse(rangeMatch.Groups[1].Value.Replace(',','.'),System.Globalization.CultureInfo.InvariantCulture),expectedMaximum,"live tooltip maximum");
                    var optimum=System.Text.RegularExpressions.Regex.Match(tooltip,@"\(optimal:\s*(\d+(?:[.,]\d+)?)\)");
                    if(expectedRange>0&&Math.Abs(expectedRange-expectedMaximum)>0.0001)
                    {
                        if(!optimum.Success)throw new InvalidOperationException("Missing optimal tooltip "+key);
                        Equal(double.Parse(optimum.Groups[1].Value.Replace(',','.'),System.Globalization.CultureInfo.InvariantCulture),expectedRange,"live tooltip optimal");
                    }
                    var match=System.Text.RegularExpressions.Regex.Match(tooltip,@"Base action points:\s*(\d+)");
                    if(!match.Success||int.Parse(match.Groups[1].Value)!=values["baseAttackAp"])throw new InvalidOperationException("Live tooltip AP mismatch "+key+": "+tooltip);
                    foreach(var range in after)
                    {
                        var parts=System.Text.RegularExpressions.Regex.Match(range,@"^(\d+)-(\d+) (.+)$");
                        if(!tooltip.Contains(parts.Groups[1].Value+"-"+parts.Groups[2].Value))
                            throw new InvalidOperationException("Live tooltip damage mismatch "+key+": "+tooltip);
                    }
                }
                Equal(Convert.ToDouble(game.ResolveMethod(0x06008978).Invoke(def,null)),maximumRange,"stored maximum unchanged");
                Equal(Convert.ToDouble(game.ResolveMethod(0x0600897a).Invoke(def,null)),nativeRange,"stored optimal unchanged");
                if(storedAp!=(int)game.ResolveMethod(0x0600898f).Invoke(def,null)||!before.SequenceEqual(((IList)damage.Invoke(def,null)).Cast<object>().Select(x=>x.ToString())))throw new InvalidOperationException("Stored definition mutated "+key);
                rows.Add(new{key,storedAp,ap=values["baseAttackAp"],before,after,precision=Edited("Precision"),range=Edited("OptimalRange"),maximumRange=Edited("MaximumRange"),rawMaximum=maximumRange,actionRange,tooltipAvailable=!string.IsNullOrEmpty(tooltip),tooltipError,tooltip=live?tooltip:null});
            }
            var missing=expected.Keys.Where(x=>!visited.Contains(x)).ToArray();
            if(missing.Length>0)throw new InvalidOperationException("Missing named selectors: "+string.Join(", ",missing));
            return Json(new{ok=true,suite="named-matrix",rows});
        }
    }
}
