using System.Security.Cryptography;
namespace UnderrailBalance.Editor;
internal static class SetupSelfTest
{
    private static void Check(bool yes,string name){if(!yes)throw new InvalidOperationException(name);}
    internal static void Run(string verifiedArchive)
    {
        var root=Path.Combine(Path.GetTempPath(),"ube-setup-selftest-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var source=Path.Combine(root,"steamapps","common","Underrail");
            Directory.CreateDirectory(source);
            var manifest=Path.Combine(root,"steamapps","appmanifest_250520.acf");
            File.WriteAllText(manifest,"\"AppState\"\n{\n\"appid\" \"250520\"\n\"installdir\" \"Underrail\"\n\"buildid\" \"21973456\"\n}");
            var fake=Path.Combine(source,"underrail.exe");File.WriteAllText(fake,"Synthetic fixture; not a game.");
            string original=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(fake)));
            bool badBuild=false;try{GamePreparation.ValidateSource(source);}catch(InvalidDataException){badBuild=true;}
            Check(badBuild,"Unsupported build must be refused.");
            bool badSource=false;try{GamePreparation.ValidateSource(root);}catch(InvalidDataException){badSource=true;}
            Check(badSource,"Missing executable must be refused.");
            Check(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(fake)))==original,"Source changed.");
            var standalone=Path.Combine(root,"Standalone");
            Directory.CreateDirectory(standalone);
            File.Copy(fake,Path.Combine(standalone,"underrail.exe"));
            bool standaloneBuild=false;
            try{GamePreparation.ValidateSource(standalone);}catch(InvalidDataException e){standaloneBuild=e.Message.Contains("executable build");}
            Check(standaloneBuild,"Standalone install should reach executable verification.");
            string nested=Path.Combine(standalone,"data","fixture.txt");
            Directory.CreateDirectory(Path.GetDirectoryName(nested));File.WriteAllText(nested,"Synthetic data");
            var copy=Path.Combine(root,"copy");Directory.CreateDirectory(copy);
            var fixtureFiles=new DirectoryInfo(standalone).GetFiles("*",SearchOption.AllDirectories);
            GamePreparation.CopyFiles(standalone,copy,fixtureFiles,_=>{});
            Check(File.ReadAllText(Path.Combine(copy,"data","fixture.txt"))=="Synthetic data","Nested source file was not copied.");
            Check(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.Combine(copy,"underrail.exe"))))==original,"Copied source hash differs.");
            Check(File.ReadAllText(nested)=="Synthetic data","Original source data changed.");
            bool collision=false;try{GamePreparation.CopyFiles(standalone,copy,fixtureFiles,_=>{});}catch(IOException){collision=true;}
            Check(collision,"Copy overwrote an existing file.");
            bool overlap=false;try{GamePreparation.CopyFiles(standalone,Path.Combine(standalone,"copy"),fixtureFiles,_=>{});}catch(InvalidDataException){overlap=true;}
            Check(overlap,"Overlapping copy accepted.");
            var bad=Path.Combine(root,"bad.zip");File.WriteAllText(bad,"bad archive");
            var staged=Path.Combine(root,"staged");Directory.CreateDirectory(staged);
            var sentinel=Path.Combine(staged,"sentinel.txt");File.WriteAllText(sentinel,"unchanged");
            bool badArchive=false;try{GamePreparation.ExtractLoader(bad,staged);}catch(InvalidDataException){badArchive=true;}
            Check(badArchive&&Directory.GetFiles(staged).Length==1,"Invalid loader archive modified destination.");
            GamePreparation.ExtractLoader(verifiedArchive,staged);
            Check(File.ReadAllText(sentinel)=="unchanged","Existing staged data modified.");
            Check(File.Exists(Path.Combine(staged,"BepInEx","core","BepInEx.NET.Common.dll")),"Loader core not installed.");
            var launcher=File.ReadAllBytes(Path.Combine(staged,"BepInEx.NET.Framework.Launcher.exe"));
            int pe=BitConverter.ToInt32(launcher,0x3c);
            Check(BitConverter.ToUInt16(launcher,pe+4)==0x014c&&(launcher[pe+22]&0x20)!=0,"Wrong launcher architecture or flags.");
            bool noOverwrite=false;try{GamePreparation.ExtractLoader(verifiedArchive,staged);}catch(IOException){noOverwrite=true;}
            Check(noOverwrite,"Existing loader unexpectedly overwritten.");
            var oldPlugin=Path.Combine(staged,"old-plugin.dll");
            var newPlugin=Path.Combine(root,"new-plugin.dll");
            File.WriteAllText(oldPlugin,"old");File.WriteAllText(newPlugin,"new");
            bool blocked=false;
            try{GamePreparation.ReplacePlugin(newPlugin,oldPlugin,()=>throw new IOException("Game is running."));}
            catch(IOException){blocked=true;}
            Check(blocked&&File.ReadAllText(oldPlugin)=="old","Blocked update modified plugin.");
            Check(GamePreparation.ReplacePlugin(newPlugin,oldPlugin,()=>{}),"Update did not run.");
            Check(File.ReadAllText(oldPlugin)=="new"&&File.ReadAllText(oldPlugin+".previous")=="old","Update or backup contents differ.");
            Check(!GamePreparation.ReplacePlugin(newPlugin,oldPlugin,()=>{}),"Identical plugin unnecessarily replaced.");
            Check(File.ReadAllText(sentinel)=="unchanged","Update changed unrelated data.");

        }
        finally{Directory.Delete(root,true);}
    }
}
