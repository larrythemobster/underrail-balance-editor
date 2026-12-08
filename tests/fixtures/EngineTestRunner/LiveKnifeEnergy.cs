using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace UnderrailBalance.Testing
{
    public sealed partial class Runner
    {
        private static object liveAttributePlayer, liveAttributeTarget, liveAttributeAction, liveAttributeHit;
        private static MethodInfo liveAttributeCalc;
        private static Harmony liveAttributeHarmony;
        private static FieldInfo liveAttributeRng;
        private static object liveAttributeOldRng;
        private sealed class FixedCombatRandom:Random
        {
            public override double NextDouble()=>0.12;
        }
        private static void RecordAttributeHit(object __0,object __1,object __result)
        {
            if(ReferenceEquals(__0,liveAttributePlayer)&&ReferenceEquals(__1,liveAttributeTarget))
                liveAttributeHit=__result;
        }
        private static string LiveKnifeEnergy(string command)
        {
            var player=LivePlayer();
            var flags=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance;
            object Prop(object obj,string name)=>obj.GetType().GetProperty(name,flags).GetValue(obj,null);
            object Aspect(object entity)
            {
                var accessor=T("c5x").GetField("h",flags|BindingFlags.DeclaredOnly).GetValue(entity);
                return accessor.GetType().GetField("b",flags).GetValue(accessor);
            }
            var entityPlayer=M(T("au2"),"b").Invoke(player,null);
            var aspect=Aspect(entityPlayer);
            var combat=SuperService("d02");
            var offense=Prop(player,"Offense");
            bool InCombat()=>(bool)M(T("d02"),"ahg").Invoke(combat,null);
            bool knife=Environment.GetEnvironmentVariable("UBE_LIVE_ATTRIBUTE_WEAPON")=="knife";
            int attribute=int.Parse(Environment.GetEnvironmentVariable("UBE_LIVE_ATTRIBUTE_VALUE")??"13");
            bool has=Environment.GetEnvironmentVariable("UBE_LIVE_ATTRIBUTE_FEAT")=="1";
            double Coordinate(object entity,string axis)=>Convert.ToDouble(Prop(entity,"Location").GetType().GetField(axis).GetValue(Prop(entity,"Location")));
            if(command=="live-knife-energy-setup")
            {
                if(InCombat()||liveAttributePlayer!=null)throw new InvalidOperationException("Expected clean disposable campaign.");
                var targets=((IEnumerable)Prop(Prop(entityPlayer,"Area"),"Entities")).Cast<object>().Where(x=>T("c5x").IsInstanceOfType(x)&&!ReferenceEquals(x,entityPlayer))
                    .Select(x=>new{entity=x,aspect=Aspect(x),distance=Math.Sqrt(Math.Pow(Coordinate(x,"X")-Coordinate(entityPlayer,"X"),2)+Math.Pow(Coordinate(x,"Y")-Coordinate(entityPlayer,"Y"),2))})
                    .Where(x=>x.aspect!=null).Select(x=>new{x.entity,x.aspect,x.distance,actor=M(T("amc"),"aa").Invoke(x.aspect,null)})
                    .Where(x=>x.actor!=null&&!(bool)Prop(x.actor,"Dead")&&!(bool)Prop(x.actor,"Passive")).OrderBy(x=>x.distance).ToArray();
                var target=targets.FirstOrDefault();
                if(target==null)throw new InvalidOperationException("No disposable live target.");
                var origin=Prop(entityPlayer,"Location");
                var close=Activator.CreateInstance(origin.GetType(),(float)(Coordinate(entityPlayer,"X")+(knife?1:2)),(float)Coordinate(entityPlayer,"Y"),(float)Coordinate(entityPlayer,"Z"));
                T("b0b").GetProperty("Location",flags).SetValue(target.entity,close,null);
                var abilities=Prop(player,"BaseAbilities");
                SetNativeStat(M(T("bn2"),"b",typeof(string)).Invoke(abilities,new object[]{knife?"Dexterity":"Intelligence"}),attribute);
                if(has)
                {
                    var feats=Prop(player,"Feats");
                    if(!(bool)M(T("an2"),"c",typeof(Type)).Invoke(feats,new object[]{T("n4")})&&!(bool)M(T("an2"),"d",typeof(Type)).Invoke(feats,new object[]{T("n4")}))
                        throw new InvalidOperationException("High-Technicalities grant failed.");
                }
                var spec=AdditionalRecipes().First(x=>knife?x.Item1=="dqx"&&x.Item3[0].EndsWith("Steel")&&x.Item3[1].EndsWith("KnifeMold")&&x.Item2.Length==3:x.Item1=="cfm"&&x.Item3[1].EndsWith("LaserEmitter"));
                var weapon=MakeAdditional(spec,40);
                if(!knife)M(T("coh"),"b",typeof(double)).Invoke(weapon,new object[]{(double)(int)Prop(weapon,"MaxBattery")});
                var slots=(IDictionary)M(T("acd"),"j").Invoke(Prop(player,"Gear"),null);
                var slot=slots[M(T("dcu"),"au").Invoke(offense,null)];
                M(slot.GetType(),"a",T("cd1")).Invoke(slot,new[]{weapon});
                M(T("dcu"),"r").Invoke(offense,null);
                if(!ReferenceEquals(M(T("dcu"),"u").Invoke(offense,null),weapon))throw new InvalidOperationException("Native equip failed.");
                T("cbg").GetField("g").SetValue(Prop(player,"SpecialStates"),true);
                M(T("amc"),"u").Invoke(aspect,null);
                liveAttributePlayer=player;liveAttributeTarget=target.actor;
                liveAttributeAction=Activator.CreateInstance(T(knife?"dto":"a13"),new[]{aspect,target.aspect});
                liveAttributeCalc=knife?Map(0x06009d27,"512e991ba69c5480b4db40da4df4c250de58abb740730e9bea782c271fd19f68","euf","a"):Map(0x06009d2b,"443c6e14d06abc683f8ea39fd508fc34133acb8704963688d482685c5f834029","euf","a");
                liveAttributeHarmony=new Harmony("underrailbalance.testing.liveattributes");
                liveAttributeHarmony.Patch(liveAttributeCalc,postfix:new HarmonyMethod(typeof(Runner).GetMethod(nameof(RecordAttributeHit),BindingFlags.Static|BindingFlags.NonPublic)));
                var body=Activator.CreateInstance(T("ecs"));Map(0x0600bef2,"be029b6012a5dd66323e7d15c8a04001554976be4cbf4089e09c6890138abc01","cq4","g").Invoke(null,new[]{body,weapon,player});
                return Json(new{ok=true,knife,attribute,has,target=Prop(target.actor,"Name"),ap=M(T("dcu"),"n").Invoke(offense,null),attackAp=M(T("dcu"),"av").Invoke(offense,null),tooltip=M(T("ecs"),"a").Invoke(body,null)});
            }
            if(command=="live-knife-energy-attack")
            {
                if(liveAttributeAction==null||InCombat())throw new InvalidOperationException("Expected pre-combat state.");
                liveAttributeRng=T("euf").GetFields(BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.DeclaredOnly).Single(f=>f.FieldType==typeof(Random));
                liveAttributeOldRng=liveAttributeRng.GetValue(null);
                liveAttributeRng.SetValue(null,new FixedCombatRandom());
                var manager=Prop(Prop(entityPlayer,"Zone"),"ActionManager");
                M(T("cix"),"g9",T("auv"),T("atp")).Invoke(manager,new[]{liveAttributeAction,Enum.ToObject(T("atp"),0)});
                return Json(new{ok=true,queued=true});
            }
            var entry=M(T("d02"),"ahu",T("efk")).Invoke(combat,new[]{player});
            var active=M(T("dcu"),"u").Invoke(offense,null);
            var result=liveAttributeHit;
            if(result!=null&&liveAttributeRng!=null)
            {
                liveAttributeRng.SetValue(null,liveAttributeOldRng);liveAttributeRng=null;
                liveAttributeHarmony.Unpatch(liveAttributeCalc,HarmonyPatchType.Postfix,liveAttributeHarmony.Id);
            }
            return Json(new{ok=true,combat=InCombat(),playerTurn=entry!=null&&ReferenceEquals(entry,M(T("d02"),"ahe").Invoke(combat,null)),ap=entry==null?-1:Convert.ToDouble(T("d4n").GetField("c").GetValue(entry)),maxAp=M(T("dcu"),"n").Invoke(offense,null),attackAp=M(T("dcu"),"av").Invoke(offense,null),
                action=liveAttributeAction==null?"none":T("auv").GetProperty("State").GetValue(liveAttributeAction,null).ToString(),captured=result!=null,hit=result!=null&&(bool)T("cwt").GetField("b").GetValue(result),critical=result!=null&&(bool)T("cwt").GetField("e").GetValue(result),
                damage=result==null?null:((IEnumerable)T("cwt").GetField("f").GetValue(result)).Cast<object>().Select(x=>new{type=x.GetType().GetProperty("DamageType").GetValue(x,null).ToString(),amount=x.GetType().GetProperty("Amount").GetValue(x,null)}).ToArray()});
        }
    }
}
