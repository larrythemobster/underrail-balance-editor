using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace UnderrailBalance.Testing
{
    public sealed partial class Runner
    {
        private static string FinalRegression()
        {
            var load=Map(0x06002f06,"f52076103604d3449ee9a0063df407c930b7d00594ebd01c32ed349ebeb593b4","zp","a");
            var craft=Map(0x060097d2,"0232b5bdb256d2366484995aa3803ceb4452f85a26c0813065a98b2e588d6164","cwp","a");
            var flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.DeclaredOnly;
            var qprop=T("fv").GetProperty("QualityLevel");
            var rows=new List<object>();
            foreach(var spec in new[]{
                new{Recipe="d81",Frame="SmgFrame1",Caliber="5",Label="smg plain",Parts=new string[0]},
                new{Recipe="d81",Frame="SmgFrame1",Caliber="5",Label="smg magazine",Parts=new[]{"ExtendedPistolMagazine"}},
                new{Recipe="d81",Frame="SmgFrame1",Caliber="5",Label="smg laser",Parts=new[]{"LaserSight"}},
                new{Recipe="coo",Frame="SniperFrame3",Caliber="762",Label="sniper plain",Parts=new string[0]},
                new{Recipe="coo",Frame="SniperFrame3",Caliber="762",Label="sniper magazine",Parts=new[]{"ExtendedRifleMagazine"}},
                new{Recipe="coo",Frame="SniperFrame3",Caliber="762",Label="sniper bipod",Parts=new[]{"Bipod"}},
                new{Recipe="dp",Frame="AssaultRifleFrame1",Caliber="762",Label="smart module",Parts=new[]{"SmartModule"}}})
            foreach(int q in new[]{20,40,60})
            {
                var recipe=Activator.CreateInstance(T(spec.Recipe));
                var slots=(IDictionary)T("cwp").GetProperty("Slots").GetValue(recipe,null);
                var input=(IDictionary)Activator.CreateInstance(typeof(Dictionary<,>).MakeGenericType(typeof(string),T("coh")));
                foreach(string key in slots.Keys)input.Add(key,null);
                input["frame"]=load.Invoke(null,new object[]{"Weapons\\"+spec.Frame});
                input["barrel"]=load.Invoke(null,new object[]{"Weapons\\Barrel"+spec.Caliber});
                qprop.SetValue(input["frame"],q,null);
                if(spec.Recipe=="coo")input["scope"]=load.Invoke(null,new object[]{"Weapons\\Scope"});
                for(int i=0;i<spec.Parts.Length;i++)
                {
                    var part=load.Invoke(null,new object[]{"Weapons\\"+spec.Parts[i]});
                    if(part==null)throw new InvalidOperationException("Missing part "+spec.Parts[i]);
                    if(spec.Parts[i]=="SmartModule")qprop.SetValue(part,q,null);
                    input["enhancement"+(i+1)]=part;
                }
                var result=craft.Invoke(recipe,new[]{null,input});
                var item=M(T("cfe"),"a").Invoke(result,null);
                if(item==null||!(bool)T("cfe").GetField("d").GetValue(result))throw new InvalidOperationException(spec.Label+": "+T("cfe").GetField("e").GetValue(result));
                var def=T("coh").GetProperty("Definition").GetValue(item,null);
                Func<int,object> raw=token=>game.ResolveMethod(token).Invoke(def,null);
                var effects=((IEnumerable)M(T("diz"),"ar").Invoke(def,null)).Cast<object>().Where(e=>e.GetType()==T("efx")).Select(e=>(double)T("d91").GetField("a",flags).GetValue(e)).ToArray();
                rows.Add(new{label=spec.Label,quality=q,capacity=raw(0x0600898b),ap=raw(0x0600898f),precision=raw(0x06008993),focus=raw(0x0600899b),crit=raw(0x06008980),smart=effects});
            }
            var health=new List<object>();
            var calculate=Map(0x06009C64,"3cd24c6ba9dfc37a209ff02e56e90517232d2af6a58402f82790070fe512ad60","nw","h");
            var hp=T("nw").GetField("m",flags);
            foreach(int level in new[]{1,10,25})
            foreach(string kind in new[]{"npc","boss","player"})
            {
                var actor=Activator.CreateInstance(T(kind=="player"?"e3q":"efk"));
                T("efk").GetProperty("Level").SetValue(actor,level,null);
                if(kind=="boss")M(T("efk"),"a",T("d8o")).Invoke(actor,new[]{Enum.ToObject(T("d8o"),8192L)});
                var defense=T("efk").GetProperty("Defense").GetValue(actor,null);
                var abilities=T("efk").GetProperty("BaseAbilities").GetValue(actor,null);
                SetNativeStat(M(T("bn2"),"b",typeof(string)).Invoke(abilities,new object[]{"Constitution"}),5);
                T("nw").GetField("q",flags).SetValue(defense,1d);
                T("nw").GetField("p",flags).SetValue(defense,null);
                calculate.Invoke(defense,null);
                if((float)hp.FieldType.GetMethod("zm").Invoke(hp.GetValue(defense),null)<=1)throw new InvalidOperationException("Uninitialized health fixture");
                health.Add(new{kind,level,maximum=hp.FieldType.GetMethod("zm").Invoke(hp.GetValue(defense),null)});
            }
            var preset=game.ResolveMethod(0x06009D04).Invoke(null,null);
            var presetValues=preset.GetType().GetFields(BindingFlags.Instance|BindingFlags.Public).ToDictionary(f=>f.Name,f=>f.GetValue(preset));
            var create=Map(0x06008903,"2230a9bcf0a95e8c3a1240312e5e019e83a57463edc021f1adc7995493823f6b","ez2","a");
            var armor=create.Invoke(null,new object[]{"Armor\\BlastSuit"});
            var wearActor=Activator.CreateInstance(T("efk"));
            var equipment=M(T("efk"),"w").Invoke(wearActor,null);
            var slot=M(T("acd"),"l").Invoke(equipment,null);
            M(slot.GetType(),"a",T("c8d")).Invoke(slot,new[]{armor});
            if(!ReferenceEquals(M(slot.GetType(),"a").Invoke(slot,null),armor))throw new InvalidOperationException("Armor not equipped");
            var durability=T("coh").GetProperty("Durability");
            double before=(double)durability.GetValue(armor,null);
            var hits=(IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(T("csk")));
            hits.Add(Activator.CreateInstance(T("csk"),new[]{Enum.Parse(T("TimelapseVertigo.Rules.Combat.DamageType"),"Mechanical"),(object)50}));
            var wear=Map(0x06009C5B,"45da9966e964654d14742297fa711c030694a2735924ba94a71800b7703fbdcf","nw","a");
            wear.Invoke(T("efk").GetProperty("Defense").GetValue(wearActor,null),new[]{hits});
            double after=(double)durability.GetValue(armor,null);
            if(before<=after)throw new InvalidOperationException("No armor wear");
            // Exercise the actual native weapon-wear callback using an isolated
            // actor and a real crafted weapon. No campaign entities are used.
            var gun=MakeWeapon("dp","AssaultRifleFrame1","762",false,40);
            var entity=Activator.CreateInstance(T("c5x"));
            var aspect=Activator.CreateInstance(T("amc"),new[]{entity});
            var accessor=T("c5x").GetField("h",BindingFlags.Public|BindingFlags.Instance|BindingFlags.DeclaredOnly).GetValue(entity);
            accessor.GetType().GetField("b").SetValue(accessor,aspect);
            var gunActor=M(T("amc"),"aa").Invoke(aspect,null);
            var offense=T("efk").GetProperty("Offense").GetValue(gunActor,null);
            var defaults=(IDictionary)T("efk").GetProperty("DefaultWeapons").GetValue(gunActor,null);
            foreach(var key in Enum.GetValues(defaults.GetType().GetGenericArguments()[0]))defaults[key]=gun;
            M(T("dcu"),"o").Invoke(offense,null);
            M(T("dcu"),"i",typeof(double)).Invoke(offense,new object[]{1.0});
            if(!ReferenceEquals(M(T("dcu"),"u").Invoke(offense,null),gun))throw new InvalidOperationException("Weapon wear fixture not equipped");
            var weaponWear=Map(0x0600736E,"489be5326076f07beb8bc18a0f2504615d48ea107664319f722f38383dc9ac50","cg6","fr");
            var callback=Activator.CreateInstance(T("cg6"),new[]{aspect});
            // The native reference resolves through the playfield by default;
            // seed only its detached cache instead of registering a test entity.
            var reference=T("cg6").GetField("a",flags).GetValue(callback);
            var cache=reference.GetType().BaseType;
            cache.GetField("a",flags).SetValue(reference,aspect);
            cache.GetField("d",flags).SetValue(reference,true);
            double gunBefore=(double)durability.GetValue(gun,null);
            string weaponWearError=null;
            try{weaponWear.Invoke(callback,new object[]{TimeSpan.Zero,TimeSpan.Zero});}
            catch(Exception e){weaponWearError=e.GetBaseException().Message;}
            double gunAfter=(double)durability.GetValue(gun,null);
            if(gunAfter>=gunBefore)throw new InvalidOperationException("Native weapon wear did not execute: "+weaponWearError);
            var template=load.Invoke(null,new object[]{"Weapons\\PistolFrame1"});
            qprop.SetValue(template,40,null);
            var gen=Activator.CreateInstance(T("a64"));
            T("a64").GetField("b",flags).SetValue(gen,template);
            T("a64").GetField("d",flags).SetValue(gen,true);
            T("y8").GetField("a",flags).SetValue(gen,30);
            T("y8").GetField("b",flags).SetValue(gen,30);
            var pool=Activator.CreateInstance(T("c9y"));
            var opportunity=Activator.CreateInstance(T("xs"));
            T("xs").GetProperty("Generator").SetValue(opportunity,gen,null);
            T("xs").GetProperty("Lootable").SetValue(opportunity,true,null);
            ((IList)M(T("c9y"),"g").Invoke(pool,null)).Add(opportunity);
            var shipment=Activator.CreateInstance(T("d6w"));
            M(T("d6w"),"a",typeof(string)).Invoke(shipment,new object[]{"test-quality"});
            M(T("d6w"),"a",T("c9y")).Invoke(shipment,new[]{pool});
            var merchant=Activator.CreateInstance(T("dvp"),new[]{Activator.CreateInstance(T("c5x"))});
            var store=Activator.CreateInstance(T("p9"));
            M(T("dvp"),"b",typeof(string)).Invoke(merchant,new object[]{"test-quality"});
            T("dvp").GetFields(flags).Single(f=>f.FieldType==T("p9")).SetValue(merchant,store);
            ((IList)M(T("p9"),"b").Invoke(store,null)).Add(shipment);
            var stock=Map(0x060029da,"db8aaa0ef366460223a9bb54c9917601f27bdccce90765d26a70f17e177d8e25","p9","a");
            var generate=Map(0x06002f52,"f93f8af6cf7702fa95f60bbfe9cda8dff73194c0559c448cf15dec8dd52a0592","c9y","c");
            var merchantQuality=new List<int>();var lootQuality=new List<int>();
            for(int i=0;i<10;i++)
            {
                var stockItems=(IList)T("iv").GetField("c").GetValue(stock.Invoke(store,new[]{merchant}));
                if(stockItems.Count!=1)throw new InvalidOperationException("Unexpected generated stock count");
                merchantQuality.Add((int)qprop.GetValue(stockItems[0],null));
                var lootItems=(IList)generate.Invoke(pool,null);
                if(lootItems.Count!=1)throw new InvalidOperationException("Unexpected generated loot count");
                var item=T("bmd").GetProperty("Item").GetValue(lootItems[0],null);
                var bag=Activator.CreateInstance(T("dcw"));
                M(T("dcw"),"z3",T("coh"),typeof(bool)).Invoke(bag,new[]{item,(object)true});
                var inserted=((IEnumerable)M(T("dcw"),"z2").Invoke(bag,null)).Cast<object>().Single();
                lootQuality.Add((int)qprop.GetValue(inserted,null));
            }
            if((int)qprop.GetValue(template,null)!=40)throw new InvalidOperationException("Template changed");
            return Json(new{ok=true,suite="final-regression",attachments=rows,health,preset=presetValues,wear=before-after,weaponWear=gunBefore-gunAfter,weaponWearError,merchantQuality,lootQuality});
        }
    }
}