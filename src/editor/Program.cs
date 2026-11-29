namespace UnderrailBalance.Editor;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        if(args.Length==2&&args[0]=="--self-test")
        {
            try{SelfTest.Run();File.WriteAllText(args[1],"PASS: shared parsers, profile and preset roundtrip, backup/restore, stale-write protection, actual settings controls, weapon scope switching and six-page form.");return 0;}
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
                store.CheckCurrent(before);
                File.WriteAllText(args[2],"PASS: supported executable, staged loader, six profile pages, exact existing profile roundtrip; no writes.");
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
