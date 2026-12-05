using System;
using System.Collections;
using System.Linq;
using System.Reflection;

namespace UnderrailBalance.Testing
{
    public sealed partial class Runner
    {
        private static object liveStealthTarget,liveStealthAction;
        private static string LiveStealth(string command)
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
            var states=Prop(player,"SpecialStates");
            var stealth=T("cbg").GetField("g");
            bool InCombat()=>(bool)M(T("d02"),"ahg").Invoke(combat,null);
            bool IsStealth()=>(bool)stealth.GetValue(states);
            double Coordinate(object entity,string axis){var loc=Prop(entity,"Location");return Convert.ToDouble(loc.GetType().GetField(axis).GetValue(loc));}
            double Distance(object entity)=>Math.Sqrt(Math.Pow(Coordinate(entity,"X")-Coordinate(entityPlayer,"X"),2)+Math.Pow(Coordinate(entity,"Y")-Coordinate(entityPlayer,"Y"),2));
            if(command=="live-stealth-setup")
            {
                if(InCombat())throw new InvalidOperationException("Unexpected existing combat");
                bool has=Environment.GetEnvironmentVariable("UBE_STEALTH_HAS_FEAT")=="1";
                var feats=Prop(player,"Feats");
                var existing=((IEnumerable)M(T("an2"),"b").Invoke(feats,null)).Cast<object>().Any(f=>f.GetType()==T("c4y"));
                if(has&&!existing&&!((bool)M(T("an2"),"d",typeof(Type)).Invoke(feats,new object[]{T("c4y")})))throw new InvalidOperationException("Feat grant failed");
                if(!has&&existing)throw new InvalidOperationException("Seed already has Interloper");
                var targets=((IEnumerable)Prop(Prop(entityPlayer,"Area"),"Entities")).Cast<object>().Where(x=>T("c5x").IsInstanceOfType(x)&&!ReferenceEquals(x,entityPlayer))
                    .Select(x=>new{entity=x,aspect=Aspect(x),distance=Distance(x)}).Where(x=>x.aspect!=null)
                    .Select(x=>new{x.entity,x.aspect,x.distance,actor=M(T("amc"),"aa").Invoke(x.aspect,null)})
                    .Where(x=>x.actor!=null&&!(bool)Prop(x.actor,"Dead")&&!(bool)Prop(x.actor,"Passive")).OrderBy(x=>x.distance).ToArray();
                var target=targets.FirstOrDefault();
                if(target==null)throw new InvalidOperationException("No live target in current area");
                liveStealthTarget=target.aspect;
                // The disposable seed starts outside pistol range. Move the
                // target beside the player for this controlled encounter.
                var origin=Prop(entityPlayer,"Location");
                var vector=origin.GetType();
                var close=Activator.CreateInstance(vector,(float)(Coordinate(entityPlayer,"X")+2),(float)Coordinate(entityPlayer,"Y"),(float)Coordinate(entityPlayer,"Z"));
                T("b0b").GetProperty("Location",flags).SetValue(target.entity,close,null);
                var create=Map(0x06008903,"2230a9bcf0a95e8c3a1240312e5e019e83a57463edc021f1adc7995493823f6b","ez2","a");
                var gun=create.Invoke(null,new object[]{"Weapons\\beretta99"});
                var ammo=(IList)Prop(gun,"LoadedAmmo");
                for(int i=0;i<4;i++)ammo.Add(Enum.Parse(T("TimelapseVertigo.Rules.Items.AmmoType"),"Caliber_5_Std"));
                var slots=(IDictionary)M(T("acd"),"j").Invoke(Prop(player,"Gear"),null);
                var selected=M(T("dcu"),"au").Invoke(offense,null);
                var weaponSlot=slots[selected];
                M(weaponSlot.GetType(),"a",T("cd1")).Invoke(weaponSlot,new[]{gun});
                if(!ReferenceEquals(Prop(weaponSlot,"Item"),gun))throw new InvalidOperationException("Native gear slot failed");
                M(T("dcu"),"r").Invoke(offense,null);
                if(!ReferenceEquals(M(T("dcu"),"u").Invoke(offense,null),gun))throw new InvalidOperationException("Could not equip disposable pistol");
                stealth.SetValue(states,true);
                M(T("amc"),"u").Invoke(aspect,null);
                return Json(new{ok=true,has,target=Prop(target.actor,"Name"),distance=Distance(target.entity),stealth=IsStealth(),ap=M(T("dcu"),"n").Invoke(offense,null),mp=M(T("dcu"),"m").Invoke(offense,null),attackAp=M(T("dcu"),"av").Invoke(offense,null),ammo=ammo.Count});
            }
            if(command=="live-stealth-shot"||command=="live-stealth-followup")
            {
                if(liveStealthTarget==null)throw new InvalidOperationException("Missing live target");
                if(command=="live-stealth-shot")
                {
                    if(!IsStealth()||InCombat())throw new InvalidOperationException("Not in pre-shot stealth");
                }
                else
                {
                    var playerEntry=M(T("d02"),"ahu",T("efk")).Invoke(combat,new[]{player});
                    if(IsStealth()||!InCombat()||playerEntry==null||!ReferenceEquals(playerEntry,M(T("d02"),"ahe").Invoke(combat,null)))
                        throw new InvalidOperationException("Follow-up requires the active player turn");
                    int spend=Math.Min(5,(int)(double)T("d4n").GetField("d").GetValue(playerEntry));
                    M(T("d4n"),"b",typeof(int),typeof(bool)).Invoke(playerEntry,new object[]{spend,false});
                }
                var manager=Prop(Prop(entityPlayer,"Zone"),"ActionManager");
                liveStealthAction=Activator.CreateInstance(T("a13"),new[]{aspect,liveStealthTarget});
                var enqueue=M(T("cix"),"g9",T("auv"),T("atp"));
                enqueue.Invoke(manager,new[]{liveStealthAction,Enum.ToObject(T("atp"),0)});
                return Json(new{ok=true,queued=true});
            }
            var entry=M(T("d02"),"ahu",T("efk")).Invoke(combat,new[]{player});
            var current=M(T("d02"),"ahe").Invoke(combat,null);
            var active=M(T("dcu"),"u").Invoke(offense,null);
            var ammoNow=(IList)Prop(active,"LoadedAmmo");
            return Json(new{ok=true,stealth=IsStealth(),combat=InCombat(),playerTurn=entry!=null&&ReferenceEquals(entry,current),ap=entry==null?-1:Convert.ToDouble(T("d4n").GetField("c").GetValue(entry)),mp=entry==null?-1:Convert.ToDouble(T("d4n").GetField("d").GetValue(entry)),maxAp=M(T("dcu"),"n").Invoke(offense,null),maxMp=M(T("dcu"),"m").Invoke(offense,null),ammo=ammoNow.Count,action=liveStealthAction==null?"none":T("auv").GetProperty("State").GetValue(liveStealthAction,null).ToString()});
        }
    }
}
