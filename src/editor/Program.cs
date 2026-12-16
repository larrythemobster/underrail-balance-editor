namespace UnderrailBalance.Editor;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        if(args.Length==2&&args[0]=="--self-test")
        {
            try{SelfTest.Run();File.WriteAllText(args[1],"PASS: shared parsers, profile and preset roundtrip, backup/restore, stale-write protection, actual settings controls, weapon scope switching and unified weapons page.");return 0;}
            catch(Exception error){File.WriteAllText(args[1],error.ToString());return 1;}
        }
        if(args.Length==3&&args[0]=="--verify-setup")
        {
            try{SetupSelfTest.Run(args[1]);File.WriteAllText(args[2],"PASS: Steam and standalone source validation, incompatible build rejection, nested file copying, overlap and overwrite protection, verified loader checksum and x86 launcher, unchanged source.");return 0;}
            catch(Exception error){File.WriteAllText(args[2],error.ToString());return 1;}
        }
        if(args.Length==4&&args[0]=="--verify-preset")
        {
            try
            {
                var store=new ProfileStore(args[1]);var before=store.Snapshot();
                using var form=new EditorForm();form.TestLoad(store);
                var preset=ProfileBundle.Decode(File.ReadAllBytes(args[2]));
                var roundtrip=ProfileBundle.Decode(ProfileBundle.Encode(preset));
                int count=0;
                foreach(var spec in Catalog.Panels)
                {
                    var source=preset[spec.FileName];var target=roundtrip[spec.FileName];
                    if(source==null){if(target!=null)throw new InvalidDataException("Unexpected profile");continue;}
                    var a=ProfileCodec.Decode(spec,source);var b=ProfileCodec.Decode(spec,target);
                    if(a.Count!=b.Count||a.Any(k=>!b.TryGetValue(k.Key,out var v)||v!=k.Value))throw new InvalidDataException("Preset values changed: "+spec.Id);
                    count+=a.Count;
                }
                store.CheckCurrent(before);
                File.WriteAllText(args[3],"PASS: "+count+" settings preserved through actual preset import/export codec; no profiles changed.");
                return 0;
            }
            catch(Exception error){File.WriteAllText(args[3],error.ToString());return 1;}
        }
        if(args.Length==3&&args[0]=="--verify-range-controls")
        {
            try
            {
                var store=new ProfileStore(args[1]);var before=store.Snapshot();
                using var form=new EditorForm();form.TestLoad(store);form.CreateControl();
                int count=form.TestDefaultRangeControls();
                var spec=Catalog.Panels.Single(p=>p.Id=="firearms");
                int named=spec.Selectors.Count(s=>s.StartsWith("weapon:"));
                int crafted=spec.Selectors.Count(s=>s.StartsWith("crafted:"));
                if(named==0||crafted==0)throw new InvalidDataException("Missing live reference catalog");
                store.CheckCurrent(before);
                File.WriteAllText(args[2],$"PASS: {count} weapon selections; {named} named and {crafted} additional crafted entries; both range controls first, advanced disabled; no saved profiles changed.");return 0;
            }
            catch(Exception error){File.WriteAllText(args[2],error.ToString());return 1;}
        }
        if(args.Length==3&&args[0]=="--verify-copy")
        {
            try
            {
                var store=new ProfileStore(args[1]);
                var before=store.Snapshot();
                using var form=new EditorForm();
                form.TestLoad(store);
                form.CreateControl();
                var roundtrip=form.TestCollect();
                foreach(var panel in Catalog.Panels)
                    if(!ProfileStore.Equal(before[panel.FileName],roundtrip[panel.FileName]))
                        throw new InvalidDataException("Loaded profile differs: "+panel.FileName);
                foreach(var panel in Catalog.Panels.Where(p=>p.Sectioned))
                {
                    var named=panel.Selectors.FirstOrDefault(x=>x.StartsWith("weapon:"));
                    if(named!=null)
                    {
                        if(WeaponReferences.Find(named)==null)throw new InvalidDataException("Missing weapon reference.");
                        form.TestControl(panel.Id,named,"damagePercent",125);
                        var selected=ProfileCodec.Decode(panel,form.TestCollect()[panel.FileName]);
                        if(selected[(named,"damagePercent")]!="125")throw new InvalidDataException("Named weapon UI roundtrip failed.");
                    }
                }
                form.TestControl("firearms","variant:Hawker@Pistol_5","baseAttackAp",7);
                var firearms=Catalog.Panels.Single(p=>p.Id=="firearms");
                if(ProfileCodec.Decode(firearms,form.TestCollect()[firearms.FileName])[("variant:Hawker@Pistol_5","baseAttackAp")]!="7")throw new InvalidDataException("Variant UI roundtrip failed.");
                var expanded=firearms.Selectors.Where(x=>x.StartsWith("weapon:")&&WeaponReferences.Find(x) is WeaponReference w&&w.subtype=="Pistol_Plasma").ToArray();
                if(expanded.Length>0)
                {
                    form.TestControl("firearms",expanded[0],"damagePercent",150);
                    if(ProfileCodec.Decode(firearms,form.TestCollect()[firearms.FileName])[(expanded[0],"damagePercent")]!="150")throw new InvalidDataException("Expanded weapon control failed.");
                }
                if(WeaponReferences.Find("variant:Hawker@Pistol_5")?.SingleDamage==true)
                {
                    var section="variant:Hawker@Pistol_5";
                    form.TestControl("firearms",section,"damageMin",21);
                    form.TestControl("firearms",section,"damageMax",31);
                    var decoded=ProfileCodec.Decode(firearms,form.TestCollect()[firearms.FileName]);
                    if(decoded[(section,"damageMin")]!="21"||decoded[(section,"damageMax")]!="31")
                        throw new InvalidDataException("Absolute damage control did not serialize.");
                    form.TestControl("firearms",section,"damageMin",null);
                    form.TestControl("firearms",section,"damageMax",null);
                }
                foreach(var panel in Catalog.Panels.Where(p=>p.Sectioned))
                {
                    var crafted=panel.Selectors.Where(x=>x.StartsWith("crafted:")).ToArray();
                    foreach(var selected in crafted)
                    {
                        form.TestControl(panel.Id,selected,"damagePercent",175);
                        if(ProfileCodec.Decode(panel,form.TestCollect()[panel.FileName])[(selected,"damagePercent")]!="175")
                            throw new InvalidDataException("Crafted weapon control failed.");
                    }
                    if(crafted.Length>0)File.AppendAllText(args[2]+".counts",panel.Id+": "+crafted.Length+Environment.NewLine);
                }
                if(BalanceReferences.Feats.Length>0||BalanceReferences.Recipes.Length>0)
                {
                    if(BalanceReferences.Feats.Length!=239||BalanceReferences.Recipes.Length!=119)
                        throw new InvalidDataException("Incomplete local feat/recipe library.");
                    var feats=Catalog.Panels.Single(p=>p.Id=="feats");
                    var crafting=Catalog.Panels.Single(p=>p.Id=="crafting");
                    foreach(var test in new[]{
                        (Panel:feats,Item:"avk",Key:"feat.avk.ability.0",Value:5),
                        (Panel:feats,Item:"avk",Key:"aimedShotCooldown",Value:2),
                        (Panel:feats,Item:"b03",Key:"sharpshooterRifles",Value:1),
                        (Panel:feats,Item:"b03",Key:"sharpshooterPistols",Value:0),
                        (Panel:feats,Item:"b03",Key:"sharpshooterSmgs",Value:1),
                        (Panel:feats,Item:"dtc",Key:"gunslingerPistols",Value:0),
                        (Panel:feats,Item:"dtc",Key:"gunslingerRifles",Value:1),
                        (Panel:feats,Item:"alw",Key:"sprintMovement",Value:55),
                        (Panel:feats,Item:"elo",Key:"rapidFireApPercent",Value:125),
                        (Panel:feats,Item:"q1",Key:"feat.q1.skill.1",Value:60),
                        (Panel:feats,Item:"cln",Key:"feat.cln.skill.2",Value:30),
                        (Panel:crafting,Item:"drk",Key:"recipe.drk.ingredient.blood",Value:2),
                        (Panel:crafting,Item:"c8n",Key:"recipe.c8n.ingredient.vial",Value:5),
                        (Panel:crafting,Item:"ezh",Key:"recipe.ezh.skill.Mechanics",Value:25),
                        (Panel:crafting,Item:"c8n",Key:"recipe.c8n.output.quantity",Value:20),
                        (Panel:crafting,Item:"bew",Key:"recipe.bew.ingredient.barrel",Value:3),
                        (Panel:crafting,Item:"asn",Key:"recipe.asn.ingredient.mech_scraps",Value:75),
                        (Panel:crafting,Item:"d46",Key:"recipe.d46.ingredient.soles",Value:1)})
                    {
                        form.TestControl(test.Panel.Id,test.Item,test.Key,test.Value);
                        var decoded=ProfileCodec.Decode(test.Panel,form.TestCollect()[test.Panel.FileName]);
                        if(decoded[("",test.Key)]!=test.Value.ToString(System.Globalization.CultureInfo.InvariantCulture))
                            throw new InvalidDataException("Direct library control did not serialize: "+test.Key);
                        form.TestControl(test.Panel.Id,test.Item,test.Key,null);
                        var resetBytes=form.TestCollect()[test.Panel.FileName];
                        if(resetBytes!=null&&ProfileCodec.Decode(test.Panel,resetBytes).ContainsKey(("",test.Key)))
                            throw new InvalidDataException("Direct library reset did not serialize: "+test.Key);
                    }
                    form.TestFeatLevelPreview();
                    var allFeatFields=BalanceReferences.Feats.SelectMany(BalanceReferences.Fields).ToArray();
                    var allCraftFields=BalanceReferences.Recipes.SelectMany(BalanceReferences.Fields).ToArray();
                    if(BalanceReferences.Recipes.Count(r=>r.samples.Length>0)!=118||allCraftFields.Count(f=>f.Field.Key.EndsWith(".output.quantity"))!=68)throw new InvalidDataException("Incomplete recipe samples/output controls.");
                    foreach(var group in new[]{(Panel:feats,Fields:allFeatFields),(Panel:crafting,Fields:allCraftFields)})
                    {
                        var map=group.Fields.ToDictionary(f=>("",f.Field.Key),f=>f.Original.ToString(System.Globalization.CultureInfo.InvariantCulture));
                        var bytes=ProfileCodec.Encode(group.Panel,map);
                        if(ProfileCodec.Decode(group.Panel,bytes).Count!=map.Count)throw new InvalidDataException("Complete direct field roundtrip failed.");
                    }
                    File.AppendAllText(args[2]+".counts","Feat fields: "+allFeatFields.Length+"; recipe fields: "+allCraftFields.Length+"; sampled recipes: "+BalanceReferences.Recipes.Count(r=>r.samples.Length>0)+Environment.NewLine);
                }
                if(ItemReferences.Items.FirstOrDefault(i=>i.group=="ammo") is ItemReference ammo)
                {
                    var items=Catalog.Panels.Single(p=>p.Id=="items");
                    form.TestControl(items.Id,ammo.key,ammo.WeightKey,0.35m);
                    if(ProfileCodec.Decode(items,form.TestCollect()[items.FileName])[("",ammo.WeightKey)]!="35")
                        throw new InvalidDataException("Item weight did not serialize.");
                    form.TestControl(items.Id,ammo.key,ammo.WeightKey,null);
                    var reset=form.TestCollect()[items.FileName];
                    if(reset!=null&&ProfileCodec.Decode(items,reset).ContainsKey(("",ammo.WeightKey)))
                        throw new InvalidDataException("Item weight did not reset.");
                    var priced=ItemReferences.Items.First(i=>i.PriceEditable);
                    form.TestControl(items.Id,priced.key,priced.PriceKey,250);
                    if(ProfileCodec.Decode(items,form.TestCollect()[items.FileName])[("",priced.PriceKey)]!="250")throw new InvalidDataException("Item value did not serialize.");
                    form.TestControl(items.Id,priced.key,priced.PriceKey,null);
                    var dynamicItems=ItemReferences.Items.Where(i=>i.tradeEditable&&!i.baseValue.HasValue).ToArray();
                    if(dynamicItems.Length==0||dynamicItems.Any(i=>!i.PriceEditable))throw new InvalidDataException("Calculated value controls missing.");
                    foreach(var calculated in dynamicItems.GroupBy(i=>i.group).Select(g=>g.First()).Concat(dynamicItems.Where(i=>i.key.EndsWith("rapidreloader",StringComparison.OrdinalIgnoreCase)||i.key.EndsWith("pneumaticreloader",StringComparison.OrdinalIgnoreCase))).Distinct())
                    {
                        form.TestControl(items.Id,calculated.key,calculated.PriceKey,251);
                        if(ProfileCodec.Decode(items,form.TestCollect()[items.FileName])[("",calculated.PriceKey)]!="251")throw new InvalidDataException("Calculated item value did not serialize: "+calculated.key);
                        form.TestControl(items.Id,calculated.key,calculated.PriceKey,null);
                        var calculatedReset=form.TestCollect()[items.FileName];
                        if(calculatedReset!=null&&ProfileCodec.Decode(items,calculatedReset).ContainsKey(("",calculated.PriceKey)))throw new InvalidDataException("Calculated item value did not reset: "+calculated.key);
                    }
                    foreach(string group in UnderrailBalance.Plugin.ItemSettings.GeneratedArmorGroups)
                    foreach(string property in UnderrailBalance.Plugin.ItemSettings.GeneratedArmorProperties)
                    {
                        string key="generatedArmor."+group+"."+property;
                        form.TestControl("items","generatedArmor."+group,key,150);
                        if(ProfileCodec.Decode(items,form.TestCollect()[items.FileName])[("",key)]!="150")throw new InvalidDataException("Generated armor control roundtrip failed.");
                        form.TestControl("items","generatedArmor."+group,key,null);
                        var generatedReset=form.TestCollect()[items.FileName];
                        if(generatedReset!=null&&ProfileCodec.Decode(items,generatedReset).ContainsKey(("",key)))throw new InvalidDataException("Generated armor control reset failed.");
                    }
                    foreach(string group in UnderrailBalance.Plugin.ItemSettings.GeneratedArmorGroups)
                    foreach(string property in UnderrailBalance.Plugin.ItemSettings.ArmorTargetProperties)
                    {
                        if(!UnderrailBalance.Plugin.ItemSettings.TryArmorReference(group,property,out int baseline))continue;
                        string key="generatedArmor."+group+"."+property;
                        form.TestControl("items","generatedArmor."+group,key,baseline+1);
                        if(ProfileCodec.Decode(items,form.TestCollect()[items.FileName])[("",key)]!=(baseline+1).ToString())throw new InvalidDataException("Q40 armor target roundtrip failed.");
                        form.TestControl("items","generatedArmor."+group,key,null);
                        var resetTarget=form.TestCollect()[items.FileName];
                        if(resetTarget!=null&&ProfileCodec.Decode(items,resetTarget).ContainsKey(("",key)))throw new InvalidDataException("Q40 armor target reset failed.");
                    }
                    var armor=ItemReferences.Items.SelectMany(i=>i.ArmorFields()).ToArray();
                    if(armor.Length==0)throw new InvalidDataException("Armor references missing.");
                    var armorMap=armor.ToDictionary(f=>("",f.Field.Key),f=>f.Original.ToString(System.Globalization.CultureInfo.InvariantCulture));
                    if(ProfileCodec.Decode(items,ProfileCodec.Encode(items,armorMap)).Count!=armor.Length)throw new InvalidDataException("Armor settings roundtrip failed.");
                    var suit=ItemReferences.Items.Single(i=>i.key.Equals(@"armor\blastsuit",StringComparison.OrdinalIgnoreCase));
                    foreach(var field in suit.ArmorFields())
                    {
                        var key=field.Field.Key;
                        int value=key.EndsWith("armorPenalty")?25:key.Contains(".resistance")?65:50;
                        form.TestControl(items.Id,suit.key,key,value);
                        if(ProfileCodec.Decode(items,form.TestCollect()[items.FileName])[("",key)]!=value.ToString())throw new InvalidDataException("Armor control did not serialize.");
                        form.TestControl(items.Id,suit.key,key,null);
                        var restored=form.TestCollect()[items.FileName];
                        if(restored!=null&&ProfileCodec.Decode(items,restored).ContainsKey(("",key)))throw new InvalidDataException("Armor control reset failed.");
                    }
                    File.AppendAllText(args[2]+".counts","Native armor definitions: "+ItemReferences.Items.Count(i=>i.armor!=null)+"; controls: "+armor.Length+Environment.NewLine);
                    File.AppendAllText(args[2]+".counts","Native item definitions: "+ItemReferences.Items.Length+"; editable trade values: "+ItemReferences.Items.Count(i=>i.PriceEditable)+Environment.NewLine);
                }
                if(PsiReferences.Abilities.Length>0)
                {
                    var psi=Catalog.Panels.Single(p=>p.Id=="psi");
                    var all=PsiReferences.Abilities.SelectMany(a=>a.Fields()).ToArray();
                    if(all.Length!=118||PsiReferences.Abilities.Length!=39)throw new InvalidDataException("Incomplete psi ability list.");
                    var map=all.ToDictionary(f=>("",f.Field.Key),f=>f.Original.ToString(System.Globalization.CultureInfo.InvariantCulture));
                    if(ProfileCodec.Decode(psi,ProfileCodec.Encode(psi,map)).Count!=118)throw new InvalidDataException("Psi profile roundtrip failed.");
                    foreach(var test in new[]{(Id:"dzs",Key:"psi.dzs.ap",Value:12),(Id:"h7",Key:"psi.h7.cost",Value:22),(Id:"dxh",Key:"psi.dxh.cooldown",Value:3),(Id:"h7",Key:"psi.h7.coldMax",Value:20)})
                    {
                        form.TestControl("psi",test.Id,test.Key,test.Value);
                        if(ProfileCodec.Decode(psi,form.TestCollect()[psi.FileName])[("",test.Key)]!=test.Value.ToString())throw new InvalidDataException("Psi control did not serialize.");
                        form.TestControl("psi",test.Id,test.Key,null);
                        var reset=form.TestCollect()[psi.FileName];if(reset!=null&&ProfileCodec.Decode(psi,reset).ContainsKey(("",test.Key)))throw new InvalidDataException("Psi control reset failed.");
                    }
                    File.AppendAllText(args[2]+".counts","Psi abilities: 39; controls: 118"+Environment.NewLine);
                }
                if(MerchantReferences.Stores.Length>0)
                {
                    var merchants=Catalog.Panels.Single(p=>p.Id=="economy");
                    var all=MerchantReferences.Stores.SelectMany(r=>r.Fields()).ToArray();
                    var map=all.ToDictionary(f=>("",f.Field.Key),f=>f.Original.ToString(System.Globalization.CultureInfo.InvariantCulture));
                    if(ProfileCodec.Decode(merchants,ProfileCodec.Encode(merchants,map)).Count!=all.Length)throw new InvalidDataException("Merchant settings roundtrip failed.");
                    foreach(var test in new[]{(Id:"bigbret",Key:"merchant.bigbret.restock",Value:30),(Id:"xpbl/travelingmerchants/electronics",Key:"merchant.xpbl/travelingmerchants/electronics.buy",Value:80)})
                    {
                        form.TestControl("economy",test.Id,test.Key,test.Value);
                        if(ProfileCodec.Decode(merchants,form.TestCollect()[merchants.FileName])[("",test.Key)]!=test.Value.ToString())throw new InvalidDataException("Merchant control did not serialize.");
                        form.TestControl("economy",test.Id,test.Key,null);
                        var reset=form.TestCollect()[merchants.FileName];if(reset!=null&&ProfileCodec.Decode(merchants,reset).ContainsKey(("",test.Key)))throw new InvalidDataException("Merchant control reset failed.");
                    }
                    File.AppendAllText(args[2]+".counts","Native merchant stores: "+MerchantReferences.Stores.Length+"; controls: "+all.Length+Environment.NewLine);
                }
                store.CheckCurrent(before);
                File.WriteAllText(args[2],"PASS: supported executable, staged loader, unchanged profiles and controls exercised against the available local libraries.");
                return 0;
            }
            catch(Exception error){File.WriteAllText(args[2],error.ToString());return 1;}
        }
        if(args.Length==3&&args[0]=="--preview-page")
        {
            using var preview=new EditorForm();
            preview.OpenCopy(args[1]);preview.TestPreview(args[2]);return 0;
        }
        if(args.Length==3&&args[0] is "--preview-zones" or "--preview-progression" or "--preview-armor" or "--preview-items" or "--preview-loot" or "--preview-feats" or "--preview-psi" or "--preview-economy" or "--preview-gameplay" or "--preview-firearms" or "--preview-crafting")
        {
            Application.ThreadException+=(_,e)=>{File.WriteAllText(args[2]+"-error.txt",e.Exception.ToString());Environment.Exit(1);};
            try
            {
                using var preview=new EditorForm();
                preview.OpenCopy(args[1]);preview.TestPagePreview(args[0][10..],args[2]);return 0;
            }
            catch(Exception error){File.WriteAllText(args[2]+"-error.txt",error.ToString());return 1;}
        }
        using var editor=new EditorForm();
        if(args.Length==2&&args[0]=="--open-copy")
        {
            try{editor.OpenCopy(args[1]);}
            catch(Exception error){MessageBox.Show(error.Message,"Cannot open game copy",MessageBoxButtons.OK,MessageBoxIcon.Error);return 1;}
        }
        Application.Run(editor);return 0;
    }
}
