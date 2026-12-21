namespace UnderrailBalance.Editor;

internal static class SelfTest
{
    private static void Check(bool value,string description){if(!value)throw new InvalidOperationException(description);}
    internal static void Run()
    {
        var root=Path.Combine(Path.GetTempPath(),"ube-selftest-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(root,"BepInEx","config"));
        ProfileStore store=null;
        try
        {
            const string asset="weapons\\synthetic";
            const string weightKey="item."+asset+".weight";
            const string priceKey="item."+asset+".value";
            File.WriteAllBytes(Path.Combine(root,"BepInEx","config",ItemReferences.FileName),System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(new{
                ok=true,build=ProfileStore.SupportedHash,results=new[]{new ItemReference(asset,"weapons","Synthetic weapon",1.25,10,10,1,15,0,true)}}));
            var items=Catalog.Panels.Single(p=>p.Id=="items");
            store=new ProfileStore(root,true);
            var original=store.Snapshot();
            var changed=new Dictionary<string,byte[]>();
            foreach(var panel in Catalog.Panels)
            {
                if(panel==items)
                {
                    changed.Add(panel.FileName,ProfileCodec.Encode(panel,new(){[("",weightKey)]="125",[("",priceKey)]="250"}));
                    foreach(var invalid in new[]{@"item.plot\example.weight=10",weightKey+"=60001",priceKey+"=1000001",weightKey+"=100\n"+weightKey.ToUpperInvariant().Replace("ITEM.","item.").Replace(".WEIGHT",".weight")+"=100"})
                    {
                        bool refusedItem=false;
                        try{ProfileCodec.Decode(items,System.Text.Encoding.UTF8.GetBytes("schemaVersion=1\n"+invalid));}catch(InvalidDataException){refusedItem=true;}
                        Check(refusedItem,"Invalid item weight profile accepted");
                    }
                    continue;
                }
                if(panel.Id=="zones")
                {
                    var zones=ProfileCodec.Encode(panel,new(){[("","zone.a-1")]="0",[("","zone.a-2")]="1",[("","zone.a_3")]="2"});
                    var saved=ProfileCodec.Decode(panel,zones);
                    Check(saved.Count==3&&saved[("","zone.a-1")]=="0"&&saved[("","zone.a-2")]=="1"&&saved[("","zone.a_3")]=="2","Zone levels changed");
                    changed.Add(panel.FileName,zones);
                    foreach(var invalidZone in new[]{"zone.a=3","zone.a=-1","zone.a=0\nzone.a=1","zone.=1","zone../a=1","zone.a=01","zone.a=1\nschemaVersion=1"})
                    {
                        bool zoneRefused=false;
                        try{ProfileCodec.Decode(panel,System.Text.Encoding.UTF8.GetBytes("schemaVersion=1\n"+invalidZone));}catch(InvalidDataException){zoneRefused=true;}
                        Check(zoneRefused,"Invalid zone profile accepted: "+invalidZone);
                    }
                    continue;
                }
                if(panel.Id=="psi")
                {
                    var psiValues=new Dictionary<(string,string),string>{[("","psi.dzs.ap")]="12",[("","psi.dzs.cost")]="22",[("","psi.dxh.cooldown")]="3"};
                    var psiBytes=ProfileCodec.Encode(panel,psiValues);Check(ProfileCodec.Decode(panel,psiBytes).Count==3,"Psi profile roundtrip");
                    changed.Add(panel.FileName,psiBytes);
                    foreach(var bad in new[]{"psi.unknown.ap=10","psi.e5o.cost=5","psi.dzs.cost=201","psi.dxh.cooldown=31","psi.h7.coldMin=20","psi.h7.coldMax=501","psi.a9y.damageMin=1"})
                    {
                        bool refusedPsi=false;try{ProfileCodec.Decode(panel,System.Text.Encoding.UTF8.GetBytes("schemaVersion=1\n"+bad));}catch(InvalidDataException){refusedPsi=true;}
                        Check(refusedPsi,"Invalid psi profile accepted");
                    }
                    continue;
                }
                var values=new Dictionary<(string,string),string>();
                foreach(var section in panel.Sectioned?panel.Selectors:new[]{""})
                    foreach(var f in panel.Fields.Where(f=>f.Key is not ("damageMin" or "damageMax") || UnderrailBalance.Plugin.FirearmRules.Individual(section)))
                        values.Add((section,f.Key),f.Min.ToString(System.Globalization.CultureInfo.InvariantCulture));
                var encoded=ProfileCodec.Encode(panel,values);
                Check(ProfileCodec.Decode(panel,encoded).Count==values.Count,"Catalog roundtrip "+panel.Id);
                changed.Add(panel.FileName,encoded);
                var first=panel.Fields.First(f=>f.Key is not ("damageMin" or "damageMax"));
                values[(panel.Sectioned?panel.Selectors[0]:"",first.Key)]=(first.Max+1).ToString();
                bool rejected=false;try{ProfileCodec.Encode(panel,values);}catch(InvalidDataException){rejected=true;}
                Check(rejected,"Range rejected "+panel.Id);
            }
            Check(UnderrailBalance.Plugin.PistolSettings.ScaleBound(11,8,11)==8,"Q40 lower bound");
            Check(UnderrailBalance.Plugin.PistolSettings.ScaleBound(22,8,11)==16,"Higher quality lower bound");
            Check(UnderrailBalance.Plugin.PistolSettings.ScaleBound(10,20,19)==11,"Lower quality upper bound");
            Check(UnderrailBalance.Plugin.PistolSettings.ScaleBound(22,8,null)==8,"Predefined fixed bound");
            Check(UnderrailBalance.Plugin.PistolSettings.ScaleBound(3,8,0)==11,"Zero reference delta");
            var exported=ProfileBundle.Encode(changed);
            var bundle=ProfileBundle.Decode(exported);
            foreach(var pair in changed)Check(ProfileStore.Equal(bundle[pair.Key],pair.Value),"Preset roundtrip "+pair.Key);
            var progression=Catalog.Panels.Single(p=>p.Id=="progression");
            var previousPreset=System.Text.Json.Nodes.JsonNode.Parse(exported);
            previousPreset["profiles"].AsObject().Remove(progression.Id);
            previousPreset["profiles"].AsObject().Remove(items.Id);
            previousPreset["profiles"].AsObject().Remove("gameplay");
            previousPreset["profiles"].AsObject().Remove("psi");
            previousPreset["profiles"].AsObject().Remove("zones");
            Check(ProfileBundle.Decode(System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(previousPreset))["underrailbalance.zones.cfg"]==null,"Older preset must retain vanilla zones");
            Check(ProfileBundle.Decode(System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(previousPreset))[progression.FileName]==null,"Older preset keeps original progression");
            foreach(var invalid in new[]{"{}","{\"schemaVersion\":2,\"profiles\":{}}","{\"schemaVersion\":1,\"schemaVersion\":1,\"profiles\":{}}","{\"schemaVersion\":1,\"profiles\":{\"unknown\":null}}"})
            {
                bool rejected=false;try{ProfileBundle.Decode(System.Text.Encoding.UTF8.GetBytes(invalid));}catch(InvalidDataException){rejected=true;}
                Check(rejected,"Invalid preset rejected");
            }
            var backup=store.Apply(original,changed);
            Check(backup!=null&&store.Backups().Contains(backup),"Backup made");
            var current=store.Snapshot();
            foreach(var pair in changed)Check(ProfileStore.Equal(current[pair.Key],pair.Value),"Written "+pair.Key);
            using(var form=new EditorForm())
            {
                form.TestLoad(store);
                form.CreateControl();form.TestPages();form.TestDefaultRangeControls();form.TestDefaultMeleeTypes();
                foreach(var pair in form.TestCollect())Check(ProfileStore.Equal(pair.Value,changed[pair.Key]),"Form roundtrip "+pair.Key);
                form.TestControl("economy","","buyPricePercent",75);
                var edited=form.TestCollect();
                var economy=Catalog.Panels.Single(p=>p.Id=="economy");
                Check(ProfileCodec.Decode(economy,edited[economy.FileName])[("","buyPricePercent")]=="75","Edited control serialized");
                form.TestControl("gameplay","","difficultyNpcHealthPercent",125);
                form.TestControl("gameplay","","difficultyBossHealthPercent",175);
                form.TestControl("gameplay","","difficultyDegradationPercent",25);
                var difficultyPanel=Catalog.Panels.Single(p=>p.Id=="gameplay");
                var difficultyValues=ProfileCodec.Decode(difficultyPanel,form.TestCollect()[difficultyPanel.FileName]);
                Check(difficultyValues[("","difficultyNpcHealthPercent")]=="125"&&difficultyValues[("","difficultyBossHealthPercent")]=="175"&&difficultyValues[("","difficultyDegradationPercent")]=="25","Difficulty controls roundtrip");
                form.TestControl("gameplay","","difficultyNpcHealthPercent",null);
                form.TestControl("gameplay","","difficultyBossHealthPercent",null);
                form.TestControl("gameplay","","difficultyDegradationPercent",null);
                form.TestControl("gameplay","","generatedQualityPercent",150);
                form.TestControl("gameplay","","generatedQualityMin",20);
                form.TestControl("gameplay","","generatedQualityMax",250);
                var qualityPanel=Catalog.Panels.Single(p=>p.Id=="gameplay");
                var qualityValues=ProfileCodec.Decode(qualityPanel,form.TestCollect()[qualityPanel.FileName]);
                Check(qualityValues[("","generatedQualityPercent")]=="150"&&qualityValues[("","generatedQualityMin")]=="20"&&qualityValues[("","generatedQualityMax")]=="250","Generated quality controls roundtrip");
                form.TestControl("gameplay","","generatedQualityPercent",null);
                form.TestControl("gameplay","","generatedQualityMin",null);
                form.TestControl("gameplay","","generatedQualityMax",null);
                form.TestControl("gameplay","","attachmentRifleMagazinePercent",200);
                form.TestControl("gameplay","","attachmentRapidApPercent",40);
                form.TestControl("gameplay","","attachmentScopePrecisionPercent",200);
                var attachmentPanel=Catalog.Panels.Single(p=>p.Id=="gameplay");
                var attachmentValues=ProfileCodec.Decode(attachmentPanel,form.TestCollect()[attachmentPanel.FileName]);
                Check(attachmentValues[("","attachmentRifleMagazinePercent")]=="200"&&attachmentValues[("","attachmentRapidApPercent")]=="40"&&attachmentValues[("","attachmentScopePrecisionPercent")]=="200","Attachment controls roundtrip");
                form.TestControl("gameplay","","attachmentRifleMagazinePercent",null);
                form.TestControl("gameplay","","attachmentRapidApPercent",null);
                form.TestControl("gameplay","","attachmentScopePrecisionPercent",null);
                var newGameplayControls=new Dictionary<string,int>{
                    ["weaponRetrofitEnabled"]=1,
                    ["sightCompatibilityExpanded"]=1,
                    ["deviceLanternEnergyPercent"]=25,
                    ["deviceNightVisionEnergyPercent"]=50,
                    ["deviceEnergyWeaponPercent"]=50,
                    ["deviceEnergyCoreCapacityPercent"]=200,
                    ["attachmentEnergySmartPercent"]=50,
                    ["attachmentEnergyAmplifierPercent"]=50,
                    ["attachmentEnergyPolarizerPercent"]=0,
                    ["attachmentEnergyConverterPercent"]=150,
                    ["enemyMechanicalResistancePercent"]=50,
                    ["enemyMechanicalThresholdPercent"]=75,
                    ["enemyPenetration5Percent"]=5,
                    ["enemyPenetration762Percent"]=15,
                    ["enemyPenetration9Percent"]=10,
                    ["enemyPenetration44Percent"]=20,
                    ["enemyPenetration86Percent"]=25,
                    ["enemyPenetration127Percent"]=30,
                    ["randomEncounterMinimumChancePercent"]=100
                };
                foreach(var entry in newGameplayControls) form.TestControl("gameplay","",entry.Key,entry.Value);
                var newGameplayValues=ProfileCodec.Decode(attachmentPanel,form.TestCollect()[attachmentPanel.FileName]);
                foreach(var entry in newGameplayControls){
                    Check(newGameplayValues[("",entry.Key)]==entry.Value.ToString(System.Globalization.CultureInfo.InvariantCulture),"Gameplay control roundtrip "+entry.Key);
                    form.TestControl("gameplay","",entry.Key,null);
                }
                newGameplayValues=ProfileCodec.Decode(attachmentPanel,form.TestCollect()[attachmentPanel.FileName]);
                foreach(var entry in newGameplayControls) Check(!newGameplayValues.ContainsKey(("",entry.Key)),"Gameplay control reset "+entry.Key);
                form.TestControl("gameplay","","fishingReelSeconds",12);
                var gameplay=Catalog.Panels.Single(p=>p.Id=="gameplay");
                Check(ProfileCodec.Decode(gameplay,form.TestCollect()[gameplay.FileName])[("","fishingReelSeconds")]=="12","Fishing timer edit");
                form.TestControl("gameplay","","fishingReelSeconds",null);
                Check(!ProfileCodec.Decode(gameplay,form.TestCollect()[gameplay.FileName]).ContainsKey(("","fishingReelSeconds")),"Fishing timer reset");
                form.TestControl("progression","","healthPerConstitutionLevel",24);
                form.TestControl("progression","","psiSlotsAttributeDivisor",1);
                var healthRules=ProfileCodec.Decode(progression,form.TestCollect()[progression.FileName]);
                Check(healthRules[("","healthPerConstitutionLevel")]=="24"&&healthRules[("","psiSlotsAttributeDivisor")]=="1","Health and psi slot controls roundtrip");
                form.TestControl("progression","","dexterityApReduction",6);
                form.TestControl("progression","","skillIntelligenceEffectPercent",200);
                form.TestControl("progression","","constitutionFortitudeWeight",160);
                var effectRules=ProfileCodec.Decode(progression,form.TestCollect()[progression.FileName]);
                Check(effectRules[("","dexterityApReduction")]=="6"&&effectRules[("","skillIntelligenceEffectPercent")]=="200"&&effectRules[("","constitutionFortitudeWeight")]=="160","Attribute effects roundtrip");
                form.TestControl("progression","","dexterityApReduction",null);
                var craftingPanel=Catalog.Panels.Single(p=>p.Id=="crafting");
                form.TestControl("crafting","","pistolEnhancementSlots",5);
                form.TestControl("crafting","","rifleEnhancementSlots",4);
                form.TestControl("crafting","","metalArmorEnhancementSlots",5);
                form.TestControl("crafting","","crossbowEnhancementSlots",5);
                form.TestControl("crafting","","shotgunEnhancementSlots",5);
                form.TestControl("crafting","","energyPistolEnhancementSlots",5);
                var enhancementRules=ProfileCodec.Decode(craftingPanel,form.TestCollect()[craftingPanel.FileName]);
                Check(enhancementRules[("","pistolEnhancementSlots")]=="5"&&enhancementRules[("","rifleEnhancementSlots")]=="4"&&enhancementRules[("","metalArmorEnhancementSlots")]=="5"&&enhancementRules[("","crossbowEnhancementSlots")]=="5"&&enhancementRules[("","shotgunEnhancementSlots")]=="5"&&enhancementRules[("","energyPistolEnhancementSlots")]=="5","Crafting slots roundtrip");
                form.TestControl("crafting","","pistolEnhancementSlots",null);
                Check(!ProfileCodec.Decode(craftingPanel,form.TestCollect()[craftingPanel.FileName]).ContainsKey(("","pistolEnhancementSlots")),"Crafting slots reset");
                form.TestControl("progression","","startingSkills",144);
                form.TestControl("progression","","skillCapGrowth",int.MaxValue);
                Check(ProfileCodec.Decode(progression,form.TestCollect()[progression.FileName])[("","skillCapGrowth")]==int.MaxValue.ToString(),"Uncapped skill growth roundtrip");
                form.TestControl("progression","","skillCapGrowth",50);
                form.TestControl("progression","","startingSkillCap",30);
                Check(UnderrailBalance.Plugin.ProgressionSettings.SkillCap(30,50,4)==180,"High growth calculation");
                Check(UnderrailBalance.Plugin.ProgressionSettings.SkillCap(30,int.MaxValue,30)==int.MaxValue,"Skill cap saturates");
                Check(UnderrailBalance.Plugin.ProgressionSettings.SkillCap(int.MaxValue,int.MaxValue,30)==int.MaxValue,"Both limits saturate");
                Check(UnderrailBalance.Plugin.ProgressionSettings.SkillCap(0,0,30)==0,"Zero cap calculation");
                form.TestControl("progression","","featInterval",null);
                var awards=ProfileCodec.Decode(progression,form.TestCollect()[progression.FileName]);
                Check(awards[("","startingSkills")]=="144"&&!awards.ContainsKey(("","featInterval")),"Progression edit and reset");
                form.TestControl("items",asset,weightKey,2.75m);
                Check(ProfileCodec.Decode(items,form.TestCollect()[items.FileName])[("",weightKey)]=="275","Decimal item weight saved");
                form.TestControl("items",asset,weightKey,null);
                Check(!ProfileCodec.Decode(items,form.TestCollect()[items.FileName]).ContainsKey(("",weightKey)),"Item weight reset");
                form.TestControl("items",asset,priceKey,321);
                Check(ProfileCodec.Decode(items,form.TestCollect()[items.FileName])[("",priceKey)]=="321","Item value saved");
                form.TestControl("items",asset,priceKey,null);
                Check(ProfileCodec.Decode(items,form.TestCollect()[items.FileName]).Count==0,"Item value reset");
                var loot=Catalog.Panels.Single(p=>p.Id=="loot");
                const string minimum="loot.currency.sc.min",maximum="loot.currency.sc.max";
                form.TestControl(loot.Id,"currency.sc",minimum,50);
                form.TestControl(loot.Id,"currency.sc",maximum,60);
                var amounts=ProfileCodec.Decode(loot,form.TestCollect()[loot.FileName]);
                Check(amounts[("",minimum)]=="50"&&amounts[("",maximum)]=="60","Individual loot bounds saved");
                form.TestControl(loot.Id,"currency.sc",maximum,40);
                bool inverted=false;try{form.TestCollect();}catch(InvalidDataException){inverted=true;}
                Check(inverted,"Inverted loot bounds rejected");
                form.TestControl(loot.Id,"currency.sc",minimum,null);
                form.TestControl(loot.Id,"currency.sc",maximum,null);
                Check(!ProfileCodec.Decode(loot,form.TestCollect()[loot.FileName]).ContainsKey(("",minimum)),"Individual loot reset leaves the group setting");
                form.TestControl("firearms","category:pistol","optimalRangeTiles",12.5m);
                form.TestControl("firearms","category:pistol","maximumRangeTiles",20m);
                form.TestControl("firearms","category:pistol","damagePercent",125);
                form.TestControl("firearms","subtype:Pistol_5","damagePercent",null);
                form.TestControl("firearms","model:Hawker","baseAttackAp",7);
                var firearms=Catalog.Panels.Single(p=>p.Id=="firearms");
                var rules=ProfileCodec.Decode(firearms,form.TestCollect()[firearms.FileName]);
                Check(rules[("category:pistol","optimalRangeTiles")]=="12.50"||rules[("category:pistol","optimalRangeTiles")]=="12.5","Fractional effective range UI roundtrip");
                Check(decimal.Parse(rules[("category:pistol","maximumRangeTiles")],System.Globalization.CultureInfo.InvariantCulture)==20m,"Maximum range UI roundtrip");
                Check(rules[("category:pistol","damagePercent")]=="125"&&!rules.ContainsKey(("subtype:Pistol_5","damagePercent"))&&rules[("model:Hawker","baseAttackAp")]=="7","Category/model controls and default reset");
                form.TestControl("firearms","category:energy","batteryCapacityPercent",250);
                Check(ProfileCodec.Decode(firearms,form.TestCollect()[firearms.FileName])[("category:energy","batteryCapacityPercent")]=="250","Energy battery capacity roundtrip");
                form.TestControl("firearms","category:energy","batteryCapacityPercent",null);
                form.TestEdit("economy",0,"value","999");
                bool rejected=false;try{form.TestCollect();}catch(InvalidDataException){rejected=true;}
                Check(rejected,"Invalid grid rejected");
            }
            bool stale=false;try{store.Apply(original,changed);}catch(IOException){stale=true;}
            Check(stale,"Stale snapshot rejected");
            var restored=store.Apply(current,store.ReadBackup(backup));
            Check(restored!=null&&store.Snapshot().Values.All(v=>v==null),"Restored absent profiles");
            bool refused=false;try{new ProfileStore(root);}catch(FileNotFoundException){refused=true;}
            Check(refused,"Unprepared target rejected");
        }
        finally
        {
            if(store!=null&&Directory.Exists(store.BackupRoot))Directory.Delete(store.BackupRoot,true);
            if(Directory.Exists(root))Directory.Delete(root,true);
        }
    }
}
