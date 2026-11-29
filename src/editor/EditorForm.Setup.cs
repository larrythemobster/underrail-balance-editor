namespace UnderrailBalance.Editor;
internal sealed partial class EditorForm
{
    private async void PrepareGame()
    {
        if(dirty&&!Discard())return;
        try
        {
            if(!File.Exists(GamePreparation.Payload))throw new InvalidDataException("Use the complete release package to prepare a new game copy.");
            using var source=new FolderBrowserDialog{Description="Select the original Underrail installation",UseDescriptionForTitle=true,SelectedPath=GamePreparation.Detect()??""};
            if(source.ShowDialog(this)!=DialogResult.OK)return;
            var original=GamePreparation.ValidateSource(source.SelectedPath);
            using var destination=new FolderBrowserDialog{Description="Choose the parent folder for a separate Underrail Balance game copy",UseDescriptionForTitle=true,SelectedPath=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)};
            if(destination.ShowDialog(this)!=DialogResult.OK)return;
            var path=Path.Combine(destination.SelectedPath,"Underrail Balance Game");
            if(MessageBox.Show(this,"Create a separate game copy at:\n"+path+"\n\nThe original game installation is unchanged. The game may share your normal save directory. No game will launch automatically.","Prepare game",MessageBoxButtons.OKCancel,MessageBoxIcon.Information)!=DialogResult.OK)return;
            Enabled=false;
            try
            {
                var progress=new Progress<string>(s=>status.Text=s);
                var prepared=await Task.Run(()=>GamePreparation.Prepare(original,path,((IProgress<string>)progress).Report));
                LoadStore(new ProfileStore(prepared));
                status.Text="Game copy prepared. Start with changes once, then reload settings to populate the original catalogs.";
                MessageBox.Show(this,"Your separate game copy is ready. Choose Play with changes with no custom settings, wait for the main menu, close the game, then Reload settings. This creates the original item, weapon, crafting, feat, psi and merchant lists.","Setup complete",MessageBoxButtons.OK,MessageBoxIcon.Information);
            }
            finally{Enabled=true;}
        }
        catch(Exception error)
        {
            status.Text="Setup failed: "+error.Message;
            MessageBox.Show(this,error.Message,"Could not prepare game",MessageBoxButtons.OK,MessageBoxIcon.Error);
        }
    }
}
