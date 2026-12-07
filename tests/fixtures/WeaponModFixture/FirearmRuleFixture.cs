using System;
using System.IO;
using System.Text;
using UnderrailBalance.Plugin;

namespace WeaponModFixture
{
    internal enum FirearmSubtype
    {
        Pistol_5, Pistol_762, Pistol_9, Pistol_44,
        Smg_5, Smg_762, Smg_86,
        AssaultRifle_762, AssaultRifle_86, AssaultRifle_9,
        Sniper_762, Sniper_86, Sniper_127, Knife, Pistol_Laser
    }

    internal static class FirearmRuleFixture
    {
        private static FirearmRules Parse(string value) =>
            FirearmRules.Read(new MemoryStream(Encoding.UTF8.GetBytes(value)));
        private static void Check(bool ok, string message)
        {
            if (!ok) throw new InvalidOperationException(message);
        }
        private static void Invalid(string value)
        {
            try { Parse(value); } catch (InvalidDataException) { return; }
            throw new InvalidOperationException("Invalid firearm profile accepted: " + value);
        }
        internal static void Run()
        {
            const string header = "schemaVersion=1\n";
            var rules = Parse(header + "[category:pistol]\ndamagePercent=150\nbaseAttackAp=12\n" +
                "[subtype:Pistol_9]\ndamagePercent=100\n[category:smg]\nbaseAttackAp=8\n" +
                "[subtype:Sniper_86]\ndamagePercent=90\n").Bind(typeof(FirearmSubtype));
            Check(rules.Count == 8, "Unexpected rule count");
            Check(rules[FirearmSubtype.Pistol_5].DamagePercent == 150 && rules[FirearmSubtype.Pistol_5].BaseAttackAp == 12, "Category");
            Check(rules[FirearmSubtype.Pistol_9].DamagePercent == 100 && rules[FirearmSubtype.Pistol_9].BaseAttackAp == 12, "Field override");
            Check(!rules[FirearmSubtype.Smg_86].DamagePercent.HasValue && rules[FirearmSubtype.Smg_86].BaseAttackAp == 8, "AP only");
            Check(rules[FirearmSubtype.Sniper_86].DamagePercent == 90 && !rules[FirearmSubtype.Sniper_86].BaseAttackAp.HasValue, "Damage only");
            Check(!rules.ContainsKey(FirearmSubtype.Knife) && !rules.ContainsKey(FirearmSubtype.Pistol_Laser), "Unexpected category");
            Check(Parse(header).Bind(typeof(FirearmSubtype)).Count == 0, "Empty profile");
            Invalid("schemaVersion=2");
            Invalid(header + "damagePercent=150");
            Invalid(header + "[category:unknown]\nbaseAttackAp=12");
            Invalid(header + "[subtype:Knife]\nbaseAttackAp=12");
            Invalid(header + "[category:pistol]");
            Invalid(header + "[category:pistol]\nbaseAttackAp=12\nbaseAttackAp=15");
            Invalid(header + "[category:pistol]\nbaseAttackAp=12\n[category:pistol]\ndamagePercent=125");
            Invalid(header + "[category:pistol]\ndamagePercent=301");
            Invalid(header + "[category:pistol]\ndamagePercent=24");
            Invalid(header + "[category:pistol]\nbaseAttackAp=51");
            Invalid(header + "[category:pistol]\nbaseAttackAp=0");
            Invalid(header + "[category:pistol]\nunknown=12");
            Invalid(header + new string('#', 32768));
            var profile = Parse(header + "[category:pistol]\nbaseAttackAp=14\n[subtype:Pistol_5]\ndamagePercent=125\n[model:Hawker]\ndamagePercent=150\n[model:Reaper]\nbaseAttackAp=27\n");
            var inherited = profile.Bind(typeof(FirearmSubtype))[FirearmSubtype.Pistol_5];
            Check(profile.HasModels, "Model profile");
            foreach (var key in new[] { "pistol.1.1", "pistol.1.1.el", "pistol.1.1.t" })
            {
                var r = profile.ResolveModel(FirearmSubtype.Pistol_5, key, null, inherited);
                Check(r.DamagePercent == 150 && r.BaseAttackAp == 14, "Model inheritance " + key);
            }
            foreach (var key in new[] { "pistol.1.2", "pistol.1.11", "pistol.1.1.bad", "pistol.1.1.le", "pistol.1.1.", null })
                Check(ReferenceEquals(inherited, profile.ResolveModel(FirearmSubtype.Pistol_5, key, null, inherited)), "Unexpected match " + key);
            var unrelatedModel=profile.ResolveModel(FirearmSubtype.Pistol_5,"pistol.3.1",null,inherited);
            Check(unrelatedModel.DamagePercent==125&&unrelatedModel.BaseAttackAp==14,"Unrelated model inherits group only");
            var predefined=profile.ResolveModel(FirearmSubtype.Pistol_5,"pistol.1.1","unique",inherited);
            Check(predefined.DamagePercent==inherited.DamagePercent&&predefined.BaseAttackAp==inherited.BaseAttackAp,"Predefined item matched crafted model rule");
            Check(profile.ResolveModel(FirearmSubtype.Sniper_86, "sniper.3.2.3.im", null, null).BaseAttackAp == 27, "Model-only sniper");
            Check(profile.ResolveModel(FirearmSubtype.Sniper_86, "sniper.3.2.4", null, null) == null, "Unknown scope");
            Invalid(header + "[model:Unknown]\nbaseAttackAp=12");
            Invalid(header + "[model:Hawker]\nbaseAttackAp=12\n[model:Hawker]\ndamagePercent=120");
            var extra = Parse(header + "[category:pistol]\ncriticalChance=25\ncriticalDamageBonus=200\nprecisionBonus=-15\noptimalRangePercent=150\nburstPrecision=20\nextraBurstRounds=3\nreloadCostPercent=75\n[model:Hawker]\ncriticalChance=0\n");
            var commonExtra=extra.Bind(typeof(FirearmSubtype))[FirearmSubtype.Pistol_5];
            var modelExtra=extra.ResolveModel(FirearmSubtype.Pistol_5,"pistol.1.1",null,commonExtra);
            Check(modelExtra.CriticalChance==0 && modelExtra.CriticalBonus==200 && modelExtra.PrecisionBonus==-15 && modelExtra.OptimalRangePercent==150 && modelExtra.BurstPrecision==20 && modelExtra.ExtraBurstRounds==3 && modelExtra.ReloadCostPercent==75,"Extra stat inheritance");
            Invalid(header+"[category:pistol]\ncriticalChance=101");
            Invalid(header+"[category:pistol]\ncriticalDamageBonus=-1");
            Invalid(header+"[category:pistol]\nprecisionBonus=-101");
            Invalid(header+"[category:pistol]\noptimalRangePercent=24"); Invalid(header+"[category:pistol]\noptimalRangePercent=301");
            Invalid(header+"[category:pistol]\nmaximumRangePercent=24"); Invalid(header+"[category:pistol]\nmaximumRangePercent=301");
            Invalid(header+"[category:pistol]\nmaximumRangePercent=150\nmaximumRangePercent=200");
            var ranges=Parse(header+"[category:pistol]\nmaximumRangePercent=200\noptimalRangePercent=150\n[variant:Hawker@Pistol_5]\nmaximumRangePercent=300\n[weapon:example@Weapons.1]\nmaximumRangePercent=50");
            var baseRange=ranges.Bind(typeof(FirearmSubtype))[FirearmSubtype.Pistol_5];
            Check(ranges.HasExtra&&ranges.HasMaximumRange&&baseRange.MaximumRangeValue(10)==20&&baseRange.OptimalRangeValue(7,10)==10.5f,"Independent range multipliers");
            var variantRange=ranges.ResolveModel(FirearmSubtype.Pistol_5,"pistol.1.1",null,baseRange);
            Check(variantRange.MaximumRangeValue(10)==30&&variantRange.OptimalRangeValue(7,10)==10.5f,"Variant range inheritance");
            var namedRange=ranges.ResolveModel(FirearmSubtype.Pistol_5,"Weapons.1","example",baseRange);
            Check(namedRange.MaximumRangeValue(10)==5&&namedRange.OptimalRangeValue(7,10)==5,"Named range clamps optimal");
            Check(namedRange.WithReference(10,20).MaximumRangePercent==50&&namedRange.WithStatsReference(null,null,null,20).MaximumRangePercent==50,"Range preserved through references");
            var tiles=Parse(header+"[category:pistol]\noptimalRangeTiles=12.5\nmaximumRangeTiles=20\n[variant:Hawker@Pistol_5]\nmaximumRangeTiles=8.25\n[weapon:example@Weapons.1]\nmaximumRangePercent=150");
            var tileBase=tiles.Bind(typeof(FirearmSubtype))[FirearmSubtype.Pistol_5];
            Check(tiles.HasExtra&&tiles.HasMaximumRange&&tileBase.MaximumRangeValue(10)==20&&tileBase.OptimalRangeValue(5,10)==12.5f,"Absolute tile range");
            var tileVariant=tiles.ResolveModel(FirearmSubtype.Pistol_5,"pistol.1.1",null,tileBase);
            Check(tileVariant.MaximumRangeValue(10)==8.25f&&tileVariant.OptimalRangeValue(5,10)==8.25f,"Tile clamp and inheritance");
            var legacyNamed=tiles.ResolveModel(FirearmSubtype.Pistol_5,"Weapons.1","example",tileBase);
            Check(legacyNamed.MaximumRangeValue(10)==15&&legacyNamed.OptimalRangeValue(5,10)==12.5f,"Specific legacy override takes precedence");
            var combinedTiles=Parse(header+"[category:pistol]\nmaximumRangePercent=150\nmaximumRangeTiles=24.5").Bind(typeof(FirearmSubtype))[FirearmSubtype.Pistol_5];
            Check(combinedTiles.MaximumRangeValue(10)==24.5f&&combinedTiles.WithReference(10,20).MaximumRangeValue(10)==24.5f,"Tile priority and preserved reference");
            Invalid(header+"[category:pistol]\nmaximumRangeTiles=0");
            Invalid(header+"[category:pistol]\noptimalRangeTiles=100.01");
            Invalid(header+"[category:pistol]\noptimalRangeTiles=12.345");
            Invalid(header+"[category:pistol]\nmaximumRangeTiles=12\nmaximumRangeTiles=13");
            var unchangedRange=new PistolSettings(null,null);
            Check(unchangedRange.MaximumRangeValue(10)==10&&unchangedRange.OptimalRangeValue(0,10)==0,"Unchanged native range");
            var reduced=new PistolSettings(null,null,maximumRangePercent:50);
            Check(reduced.MaximumRangeValue(10)==5&&reduced.OptimalRangeValue(7,10)==5&&reduced.OptimalRangeValue(0,10)==0,"Maximum-only cap and zero sentinel");
            var zeroOptimal=new PistolSettings(null,null,optimalRangePercent:150,maximumRangePercent:200);
            Check(zeroOptimal.OptimalRangeValue(0,10)==15,"Zero optimal scales original maximum exactly once");
            Invalid(header+"[category:pistol]\nburstPrecision=101"); Invalid(header+"[category:pistol]\nextraBurstRounds=-1"); Invalid(header+"[category:pistol]\nextraBurstRounds=11"); Invalid(header+"[category:pistol]\nreloadCostPercent=0");
            var exact=Parse(header+"[category:pistol]\ndamagePercent=125\n[model:Hawker]\nbaseAttackAp=12\n[variant:Hawker@Pistol_5]\nbaseAttackAp=7\n[weapon:example@Weapons.1]\ndamagePercent=200");
            var baseRule=exact.Bind(typeof(FirearmSubtype))[FirearmSubtype.Pistol_5];
            Check(exact.ResolveModel(FirearmSubtype.Pistol_5,"pistol.1.1",null,baseRule).BaseAttackAp==7,"Variant override");
            Check(exact.ResolveModel(FirearmSubtype.Pistol_762,"pistol.1.2",null,baseRule).BaseAttackAp==12,"Other caliber inherits model");
            Check(exact.ResolveModel(FirearmSubtype.Pistol_5,"Weapons.1","example",baseRule).DamagePercent==200,"Named override");
            var unmatchedNamed=exact.ResolveModel(FirearmSubtype.Pistol_5,"Weapons.2","example",baseRule);
            Check(unmatchedNamed.DamagePercent==baseRule.DamagePercent&&unmatchedNamed.BaseAttackAp==baseRule.BaseAttackAp,"Named visual isolation");
            var rifle = Parse(header+"[variant:Marauder@AssaultRifle_86]\ndamagePercent=200\nbaseAttackAp=12\n");
            foreach (var key in new[]{"rifle.1.2","rifle.1.2.i","rifle.1.2.im","rifle.1.2.s1","rifle.1.2.s2","rifle.1.2.s3","rifle.1.2.s4","rifle.1.2.ms4","rifle.1.2.abmrs4","rifle.1.2.amrss4","rifle.1.2.ss1"})
            {
                var rule=rifle.ResolveModel(FirearmSubtype.AssaultRifle_86,key,null,null);
                Check(rule!=null && rule.DamagePercent==200 && rule.BaseAttackAp==12,"Rifle attachment identity "+key);
            }
            foreach (var key in new[]{"rifle.1.2.s9","rifle.1.2.s1s2","rifle.1.2.ss1s2","rifle.1.2.ss","rifle.1.2.s4m","rifle.1.2.abegims4","rifle.1.2.bad","rifle.1.2.s4.extra","rifle.1.3.s4"})
                Check(rifle.ResolveModel(FirearmSubtype.AssaultRifle_86,key,null,null)==null,"Invalid rifle identity "+key);
            Check(rifle.ResolveModel(FirearmSubtype.AssaultRifle_86,"rifle.1.2.s4","unique",null)==null,"Scoped predefined isolation");
            Invalid(header+"[variant:Hawker@Pistol_44]\nbaseAttackAp=7");
            Invalid(header+"[weapon:bad/id@Weapons.1]\nbaseAttackAp=7");
            var catalog=Path.GetTempFileName();
            try
            {
                File.WriteAllText(catalog,@"{""ok"":true,""suite"":""catalog"",""build"":""c76248ff1082ce852fbcec25349cd2e15a80696bcee3f1b7e1d74bb19daa8a7c"",""results"":[{""model"":""Hawker"",""subtype"":""Pistol_5"",""visual"":""pistol.1.1"",""damage"":""11-19 Mechanical""},{""model"":""additional"",""subtype"":""Crossbow"",""visual"":""crossbow.1"",""damage"":""20-30 Mechanical""}]}");
                File.WriteAllText(catalog,File.ReadAllText(catalog).Replace("\"damage\":\"11-19 Mechanical\"","\"damage\":\"11-19 Mechanical\",\"ap\":16,\"crit\":0.1,\"critBonus\":1,\"precision\":0,\"burst\":0,\"rounds\":0,\"reload\":1"));
                var attachmentProfile=Parse(header+"[variant:Hawker@Pistol_5]\nbaseAttackAp=10\ncriticalChance=20\ncriticalDamageBonus=150\nprecisionBonus=5\nburstPrecision=10\nextraBurstRounds=1\nreloadCostPercent=80");
                attachmentProfile.BindDamageReferences(catalog);
                var enhanced=attachmentProfile.ResolveModel(FirearmSubtype.Pistol_5,"pistol.1.1.el",null,null);
                Check(enhanced.AttackAp(16)==10&&enhanced.AttackAp(18)==12&&enhanced.AttackAp(14)==8,"Attachment AP delta");
                Check(Math.Abs(enhanced.CriticalChanceValue(.15)-.25)<1e-9,"Attachment critical chance delta");
                Check(Math.Abs(enhanced.CriticalBonusValue(1.25)-1.75)<1e-9,"Attachment critical damage delta");
                Check(Math.Abs(enhanced.PrecisionValue(.1)-.15)<1e-9,"Attachment precision delta");
                Check(Math.Abs(enhanced.BurstPrecisionValue(.2)-.3)<1e-9&&enhanced.BurstRoundsValue(2)==3,"Attachment burst delta");
                Check(Math.Abs(enhanced.ReloadValue(.75)-.6)<1e-9,"Attachment reload factor");
                var inheritedOnly=Parse(header+"[category:pistol]\nbaseAttackAp=10\n[variant:Hawker@Pistol_5]\ncriticalChance=20");
                inheritedOnly.BindDamageReferences(catalog);
                Check(inheritedOnly.ResolveModel(FirearmSubtype.Pistol_5,"pistol.1.1.el",null,inheritedOnly.Bind(typeof(FirearmSubtype))[FirearmSubtype.Pistol_5]).AttackAp(18)==12,"Inherited group AP preserves native attachment delta");
                var rapid=Parse(header+"[variant:Hawker@Pistol_5]\nbaseAttackAp=5");
                rapid.BindDamageReferences(catalog,null,40);
                var fast=rapid.ResolveModel(FirearmSubtype.Pistol_5,"pistol.1.1.r",null,null);
                Check(fast.AttackAp(10)==3,"40 percent rapid reduction must apply to target AP 5, not native 16");
                Check(fast.AttackAp(13)==4,"Existing vanilla reloader preserves its 20 percent reduction");
                var historical=new PistolSettings(null,25).WithStatsReference(new CraftedStatReference(35,null,null,null,null,null,null),"r","sniper",20);
                Check(historical.AttackAp(21)==15,"Previously crafted 40 percent reloader retains compatible reduction after reset");
                var oldPair=new PistolSettings(null,25).WithStatsReference(new CraftedStatReference(35,null,null,null,null,null,null),"ir","sniper",20);
                Check(oldPair.AttackAp(12)==10,"Historical 80 percent reloader with vanilla bipod after reset");
                // Active construction must take precedence even when its stored AP
                // coincides with a different vanilla construction.
                var currentPair=new PistolSettings(null,25).WithStatsReference(new CraftedStatReference(35,null,null,null,null,null,null),"ir","sniper",50,300);
                Check(currentPair.AttackAp(33)==28,"Active 50 percent reloader and 300 percent bipod");
                foreach(string family in new[]{"rifle","sniper"})
                foreach(int original in new[]{10,13,14,20,25,32,35,40})
                foreach(int target in new[]{5,8,20,25,35})
                foreach(int rapidRate in new[]{1,10,20,25,40,50,60,75,80})
                foreach(int bipodRate in new[]{0,50,100,150,200,250,300})
                {
                    int penalty=(int)Math.Round(5*bipodRate/100.0,MidpointRounding.AwayFromZero);
                    if(family=="rifle")penalty/=4;
                    int stored=original-Math.Max(1,(int)(original*(rapidRate/100.0)))+penalty;
                    int expected=Math.Max(1,target-Math.Max(1,(int)(target*(rapidRate/100.0)))+penalty);
                    var rule=new PistolSettings(null,target).WithStatsReference(new CraftedStatReference(original,null,null,null,null,null,null),"ir",family,rapidRate,bipodRate);
                    Check(rule.AttackAp(stored)==expected,"Active combined AP: "+family+"/"+original+"/"+target+"/"+rapidRate+"/"+bipodRate);
                }
                var unchanged=new PistolSettings(null,35).WithStatsReference(new CraftedStatReference(35,null,null,null,null,null,null),"ir","sniper",20);
                Check(unchanged.AttackAp(26)==26,"Unchanged base AP must preserve stored attachment result even for ambiguous historical rate");
                var missing=new PistolSettings(null,5).WithStatsReference(null,"r","rifle",40);
                Check(missing.AttackAp(8)==5,"Missing AP reference retains exact override rather than guessing");
                var grouped=Parse(header+"[category:pistol]\nbaseAttackAp=8\nprecisionBonus=20");
                grouped.BindDamageReferences(catalog);
                var groupRule=grouped.ResolveModel(FirearmSubtype.Pistol_5,"pistol.1.1.lr",null,grouped.Bind(typeof(FirearmSubtype))[FirearmSubtype.Pistol_5]);
                Check(groupRule.AttackAp(13)==7&&Math.Abs(groupRule.PrecisionValue(.1)-.3)<1e-9,"Group rapid and laser modifiers");
                foreach(var example in new[]{new[]{35,25,20},new[]{32,20,16},new[]{32,24,20},new[]{10,8,7}})
                {
                    var reference=new CraftedStatReference(example[0],null,null,null,null,null,null);
                    var setting=new PistolSettings(null,example[1]).WithStatsReference(reference,"r","rifle",20);
                    int stored=example[0]-Math.Max(1,(int)(example[0]*.2));
                    Check(setting.AttackAp(stored)==example[2],"Client rapid AP regression "+example[0]+"/"+example[1]);
                }
                var malformed=Path.GetTempFileName();
                try
                {
                    File.WriteAllText(malformed,"invalid catalog");
                    bool warned=false;
                    var fallbackProfile=Parse(header+"[variant:Hawker@Pistol_5]\nbaseAttackAp=8");
                    fallbackProfile.BindDamageReferences(malformed,_=>warned=true);
                    Check(warned&&fallbackProfile.ResolveModel(FirearmSubtype.Pistol_5,"pistol.1.1",null,null).AttackAp(16)==8,"Malformed optional catalog isolates reference failure");
                }
                finally{File.Delete(malformed);}
                var scalable=Parse(header+"[category:pistol]\ndamagePercent=200\n[variant:Hawker@Pistol_5]\ndamageMin=8\ndamageMax=20\n[weapon:example@Weapons.1]\ndamageMin=5\ndamageMax=9\n[crafted:Crossbow@crossbow.1]\ndamageMax=40");
                scalable.BindDamageReferences(catalog);
                var native=scalable.ResolveModel(FirearmSubtype.Pistol_5,"pistol.1.1.el",null,new PistolSettings(200,12));
                Check(native.DamageMin==8&&native.DamageMax==20&&native.ReferenceMin==11&&native.ReferenceMax==19&&native.BaseAttackAp==12,"Legacy direct profile retains values and inherits AP");
                Check(PistolSettings.ScaleBound(11,8,native.ReferenceMin)==8&&PistolSettings.ScaleBound(19,20,native.ReferenceMax)==20,"Q40 targets");
                Check(PistolSettings.ScaleBound(22,8,native.ReferenceMin)==16&&PistolSettings.ScaleBound(38,20,native.ReferenceMax)==40,"Q80 scaling");
                var named=scalable.ResolveModel(FirearmSubtype.Pistol_5,"Weapons.1","example",null);
                Check(named.ReferenceMin==null&&named.DamageMin==5,"Named weapon retains exact override");
                var additional=scalable.ResolveModel("Crossbow","crossbow.1",null,null);
                Check(additional.ReferenceMax==30&&additional.DamageMax==40,"Additional crafted reference");
                bool refused=false;try{Parse(header+"[variant:Hawker@Pistol_762]\ndamageMin=7").BindDamageReferences(catalog);}catch(InvalidDataException){refused=true;}
                Check(refused,"Missing reference refused instead of silently flattening quality");
            }
            finally{File.Delete(catalog);}
            Console.WriteLine("FirearmRuleFixture passed");
        }
    }
}
