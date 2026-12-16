using System;
using System.Collections;
using System.Linq;
using System.Reflection;

namespace UnderrailBalance.Testing
{
    public sealed partial class Runner
    {
        private static object liveStealthTarget,liveStealthAction;
        private static object rapidDefense;
        private static int rapidDamage;
        private static void RecordRapidDamage(object __instance,object __result)
        {
            if(!ReferenceEquals(__instance,rapidDefense)||__result==null)return;
            var amounts=(IList)T("cru").GetField("a",BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic).GetValue(__result);
            var value=T("csk").GetField("b",BindingFlags.Instance|BindingFlags.NonPublic);
            if(amounts!=null)foreach(object amount in amounts)rapidDamage+=(int)value.GetValue(amount);
        }
        private static object AttachedPistol()
        {
            var load=Map(0x06002f06,"f52076103604d3449ee9a0063df407c930b7d00594ebd01c32ed349ebeb593b4","zp","a");
            var craft=Map(0x060097d2,"0232b5bdb256d2366484995aa3803ceb4452f85a26c0813065a98b2e588d6164","cwp","a");
            var recipe=Activator.CreateInstance(T("ezh"));
            var slots=(IDictionary)T("cwp").GetProperty("Slots").GetValue(recipe,null);
            var inputs=(IDictionary)Activator.CreateInstance(typeof(System.Collections.Generic.Dictionary<,>).MakeGenericType(typeof(string),T("coh")));
            foreach(string key in slots.Keys)inputs.Add(key,null);
            object Part(string name)=>load.Invoke(null,new object[]{"Weapons\\"+name});
            inputs["frame"]=Part("PistolFrame1");
            T("fv").GetProperty("QualityLevel").SetValue(inputs["frame"],40,null);
            inputs["barrel"]=Part("Barrel5");
            inputs["enhancement1"]=Part("RapidReloader");
            inputs["enhancement2"]=Part("LaserSight");
            var result=craft.Invoke(recipe,new[]{null,inputs});
            if(!(bool)T("cfe").GetField("d").GetValue(result))throw new InvalidOperationException("Pistol recipe failed.");
            return M(T("cfe"),"a").Invoke(result,null);
        }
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
            bool rapid=command.StartsWith("rapid-",StringComparison.Ordinal);
            if(rapid&&testGameData==null)throw new InvalidOperationException("Disposable session required.");
            int ZoneLevel()=>Convert.ToInt32(M(T("eir"),"d",T("c1a")).Invoke(null,new[]{Prop(entityPlayer,"Zone")}));
            if(command=="rapid-crime")
            {
                var victim=M(T("amc"),"aa").Invoke(liveStealthTarget,null);
                var entity=M(T("amc"),"a8").Invoke(liveStealthTarget,null);
                var faction=Prop(victim,"FactionId");
                var campaign=M(T("cnk"),"aqu").Invoke(SuperService("cnk"),null);
                var locale=M(T("c2w"),"b").Invoke(M(T("cyt"),"c").Invoke(campaign,null),null);
                var relations=M(T("cyt"),"ac").Invoke(campaign,null);
                string Standing()=>M(T("efk"),"a",T("oj"),typeof(string)).Invoke(victim,new[]{relations,Prop(player,"FactionId")}).ToString();
                var before=Standing();
                int level=Convert.ToInt32(M(T("eir"),"a",T("c1a"),typeof(string)).Invoke(null,new[]{Prop(entity,"Zone"),faction}));
                var owner=Activator.CreateInstance(T("Ouroboros.Playfield.References.EntityAspectReference`2").MakeGenericType(T("amc"),T("amc")),new[]{aspect});
                var caltrops=Activator.CreateInstance(T("dn"),new object[]{entityPlayer,owner,1,null});
                M(T("arn"),"a",T("c5x")).Invoke(caltrops,new[]{entity});
                return Json(new{ok=true,locale,faction,before,level,after=Standing(),combat=InCombat()});
            }
            if(command=="live-stealth-setup"||command=="rapid-setup"||command=="rapid-resume")
            {
                if(InCombat())throw new InvalidOperationException("Unexpected existing combat");
                bool has=Environment.GetEnvironmentVariable("UBE_STEALTH_HAS_FEAT")=="1";
                var feats=Prop(player,"Feats");
                var existing=((IEnumerable)M(T("an2"),"b").Invoke(feats,null)).Cast<object>().Any(f=>f.GetType()==T("c4y"));
                if(!rapid&&has&&!existing&&!((bool)M(T("an2"),"d",typeof(Type)).Invoke(feats,new object[]{T("c4y")})))throw new InvalidOperationException("Feat grant failed");
                if(!rapid&&!has&&existing)throw new InvalidOperationException("Seed already has Interloper");
                // A reloaded campaign can already own the feats. rapid-shot checks native readiness.
                if(rapid&&command!="rapid-resume")
                    foreach(string id in new[]{"elo","dtc"})
                        if(!((IEnumerable)M(T("an2"),"b").Invoke(feats,null)).Cast<object>().Any(f=>f.GetType()==T(id)))
                            M(T("an2"),"d",typeof(Type)).Invoke(feats,new object[]{T(id)});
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
                var close=Activator.CreateInstance(vector,(float)(Coordinate(entityPlayer,"X")+(rapid?1:2)),(float)Coordinate(entityPlayer,"Y"),(float)Coordinate(entityPlayer,"Z"));
                T("b0b").GetProperty("Location",flags).SetValue(target.entity,close,null);
                if(command=="rapid-resume")
                {
                    var loaded=M(T("dcu"),"u").Invoke(offense,null);
                    return Json(new{ok=true,combat=InCombat(),target=Prop(target.actor,"Name"),control=ZoneLevel(),
                        attackAp=M(T("dcu"),"av").Invoke(offense,null),ammo=((IList)Prop(loaded,"LoadedAmmo")).Count});
                }
                var create=Map(0x06008903,"2230a9bcf0a95e8c3a1240312e5e019e83a57463edc021f1adc7995493823f6b","ez2","a");
                var gun=rapid&&Environment.GetEnvironmentVariable("UBE_RAPID_ATTACHED")=="1"?AttachedPistol():create.Invoke(null,new object[]{"Weapons\\beretta99"});
                var ammo=(IList)Prop(gun,"LoadedAmmo");
                for(int i=0;i<(rapid?7:4);i++)ammo.Add(Enum.Parse(T("TimelapseVertigo.Rules.Items.AmmoType"),"Caliber_5_Std"));
                var slots=(IDictionary)M(T("acd"),"j").Invoke(Prop(player,"Gear"),null);
                var selected=M(T("dcu"),"au").Invoke(offense,null);
                var weaponSlot=slots[selected];
                M(weaponSlot.GetType(),"a",T("cd1")).Invoke(weaponSlot,new[]{gun});
                if(!ReferenceEquals(Prop(weaponSlot,"Item"),gun))throw new InvalidOperationException("Native gear slot failed");
                M(T("dcu"),"r").Invoke(offense,null);
                if(!ReferenceEquals(M(T("dcu"),"u").Invoke(offense,null),gun))throw new InvalidOperationException("Could not equip disposable pistol");
                if(!rapid)
                {
                    stealth.SetValue(states,true);
                    M(T("amc"),"u").Invoke(aspect,null);
                }
                return Json(new{ok=true,has,control=ZoneLevel(),target=Prop(target.actor,"Name"),distance=Distance(target.entity),stealth=IsStealth(),ap=M(T("dcu"),"n").Invoke(offense,null),mp=M(T("dcu"),"m").Invoke(offense,null),attackAp=M(T("dcu"),"av").Invoke(offense,null),ammo=ammo.Count});
            }
            if(command=="rapid-shot")
            {
                if(rapidDefense==null)
                {
                    var attack=Map(0x06009C59,"c1f2968e599977019ec88f2331f1c4ad588a1a9f73a2a13c0dff13e027bfafc8","nw","a");
                    new HarmonyLib.Harmony("underrailbalance.testing.rapid").Patch(attack,
                        postfix:new HarmonyLib.HarmonyMethod(typeof(Runner).GetMethod(nameof(RecordRapidDamage),BindingFlags.Static|BindingFlags.NonPublic)));
                    rapidDefense=T("efk").GetProperty("Defense").GetValue(M(T("amc"),"aa").Invoke(liveStealthTarget,null),null);
                }
                rapidDamage=0;
                var reference=Activator.CreateInstance(T("Ouroboros.Playfield.References.EntityAspectReference`2").MakeGenericType(T("amc"),T("amc")),new[]{aspect});
                var invoker=Activator.CreateInstance(T("eru"),new[]{reference});
                var ability=T("dgk").GetMethods(BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic)
                    .Single(m=>m.Name=="Get"&&m.IsGenericMethodDefinition&&m.GetParameters().Length==0).MakeGenericMethod(T("uw")).Invoke(null,null);
                if(liveStealthAction!=null&&T("ad5").IsInstanceOfType(liveStealthAction))
                {
                    // Advance the ability timer only, without ending the disposable player's turn.
                    M(T("c40"),"a",typeof(double)).Invoke(Prop(player,"Cooldowns"),new object[]{60000d});
                }
                var proxy=T("ecf").GetMethod("a").Invoke(null,new[]{ability,invoker,null});
                var cost=M(T("c3n"),"afh",T("cnm")).Invoke(ability,new[]{proxy});
                var target=M(T("amc"),"a8").Invoke(liveStealthTarget,null);
                var accuracy=M(T("awq"),"a",T("eu7"),T("amc"),typeof(double)).Invoke(null,new[]{proxy,liveStealthTarget,(object)6d});
                liveStealthAction=M(T("cp"),"b",T("eu7"),T("c5x"),typeof(object)).Invoke(null,new[]{proxy,entityPlayer,target});
                return Json(new{ok=liveStealthAction!=null,cost,accuracy,ready=M(T("av"),"yw").Invoke(proxy,null),range=M(T("eu7"),"c",typeof(object)).Invoke(proxy,new[]{target})});
            }
            if(command=="rapid-open"||command=="live-stealth-shot"||command=="live-stealth-followup")
            {
                if(liveStealthTarget==null)throw new InvalidOperationException("Missing live target");
                if(command!="live-stealth-followup")
                {
                    if(InCombat()||(!rapid&&!IsStealth()))throw new InvalidOperationException("Unexpected pre-shot state");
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
            if(rapid)
            {
                int control=ZoneLevel();
                var victim=M(T("amc"),"aa").Invoke(liveStealthTarget,null);
                var defense=T("efk").GetProperty("Defense").GetValue(victim,null);
                var standing=M(T("efk"),"a",T("oj"),typeof(string)).Invoke(victim,new object[]{null,Prop(player,"FactionId")}).ToString();
                var state=T("auv").GetProperty("State");
                var hp=M(T("nw"),"q");
                var health=M(hp.ReturnType,"zo").Invoke(hp.Invoke(defense,null),null);
                var steps=T("ad5").IsInstanceOfType(liveStealthAction)
                    ?((IEnumerable)M(T("f7"),"ad").Invoke(liveStealthAction,null)).Cast<object>().Select(x=>x.GetType().Name+":"+state.GetValue(x,null)).ToArray():null;
                return Json(new{ok=true,control,standing,rapidDamage,combat=InCombat(),playerTurn=entry!=null&&ReferenceEquals(entry,current),
                    ap=entry==null?-1:Convert.ToDouble(T("d4n").GetField("c").GetValue(entry)),health,ammo=ammoNow.Count,
                    action=state.GetValue(liveStealthAction,null).ToString(),steps});
            }
            return Json(new{ok=true,stealth=IsStealth(),combat=InCombat(),playerTurn=entry!=null&&ReferenceEquals(entry,current),ap=entry==null?-1:Convert.ToDouble(T("d4n").GetField("c").GetValue(entry)),mp=entry==null?-1:Convert.ToDouble(T("d4n").GetField("d").GetValue(entry)),maxAp=M(T("dcu"),"n").Invoke(offense,null),maxMp=M(T("dcu"),"m").Invoke(offense,null),ammo=ammoNow.Count,action=liveStealthAction==null?"none":T("auv").GetProperty("State").GetValue(liveStealthAction,null).ToString()});
        }
    }
}
