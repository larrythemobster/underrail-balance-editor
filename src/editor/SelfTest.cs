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
            store=new ProfileStore(root,true);
            var original=store.Snapshot();
            var changed=new Dictionary<string,byte[]>();
            foreach(var panel in Catalog.Panels)
            {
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
            var exported=ProfileBundle.Encode(changed);
            var bundle=ProfileBundle.Decode(exported);
            foreach(var pair in changed)Check(ProfileStore.Equal(bundle[pair.Key],pair.Value),"Preset roundtrip "+pair.Key);
            var progression=Catalog.Panels.Single(p=>p.Id=="progression");
            var previousPreset=System.Text.Json.Nodes.JsonNode.Parse(exported);
            previousPreset["profiles"].AsObject().Remove(progression.Id);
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
                form.CreateControl();form.TestPages();
                foreach(var pair in form.TestCollect())Check(ProfileStore.Equal(pair.Value,changed[pair.Key]),"Form roundtrip "+pair.Key);
                form.TestControl("economy","","buyPricePercent",75);
                var edited=form.TestCollect();
                var economy=Catalog.Panels.Single(p=>p.Id=="economy");
                Check(ProfileCodec.Decode(economy,edited[economy.FileName])[("","buyPricePercent")]=="75","Edited control serialized");
                form.TestControl("progression","","startingSkills",144);
                form.TestControl("progression","","featInterval",null);
                var awards=ProfileCodec.Decode(progression,form.TestCollect()[progression.FileName]);
                Check(awards[("","startingSkills")]=="144"&&!awards.ContainsKey(("","featInterval")),"Progression edit and reset");
                form.TestControl("firearms","category:pistol","damagePercent",125);
                form.TestControl("firearms","subtype:Pistol_5","damagePercent",null);
                form.TestControl("firearms","model:Hawker","baseAttackAp",7);
                var firearms=Catalog.Panels.Single(p=>p.Id=="firearms");
                var rules=ProfileCodec.Decode(firearms,form.TestCollect()[firearms.FileName]);
                Check(rules[("category:pistol","damagePercent")]=="125"&&!rules.ContainsKey(("subtype:Pistol_5","damagePercent"))&&rules[("model:Hawker","baseAttackAp")]=="7","Category/model controls and default reset");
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
