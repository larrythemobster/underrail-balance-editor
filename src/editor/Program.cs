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
                store.CheckCurrent(before);
                File.WriteAllText(args[2],"PASS: supported executable, staged loader, five settings pages, exact existing profile roundtrip, named/variant controls; no writes.");
                return 0;
            }
            catch(Exception error){File.WriteAllText(args[2],error.ToString());return 1;}
        }
        if(args.Length==3&&args[0]=="--preview-page")
        {
            using var preview=new EditorForm();
            preview.OpenCopy(args[1]);preview.TestPreview(args[2]);return 0;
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
