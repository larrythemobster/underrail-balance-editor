using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace UnderrailBalance.Editor;

// Creates a new, independent copy of a supported, unmodified game installation.
// The storefront directory is never modified.
internal static class GamePreparation
{
    internal const string LoaderHash="6E9645C5B45D3F88770361AD0B23AD198730EE8B280D6CBA5F779FF951BE023A";
    internal const string LoaderUrl="https://github.com/BepInEx/BepInEx/releases/download/v6.0.0-pre.2/BepInEx-NET.Framework-net40-win-x86-6.0.0-pre.2.zip";
    internal const string PluginName="UnderrailBalance.Plugin.dll";
    internal static string Payload=>Path.Combine(AppContext.BaseDirectory,"payload",PluginName);

    internal static string Safe(string path)
    {
        if(string.IsNullOrWhiteSpace(path)||!Path.IsPathFullyQualified(path)||path.StartsWith(@"\\")||
            path.Split('\\','/').Any(p=>p==".."||p.EndsWith(' ')||p.EndsWith('.'))||
            path[2..].Contains(':')||path.IndexOfAny(['*','?'])>=0)
            throw new InvalidDataException("Choose an ordinary local folder.");
        string full=Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        for(string p=full;p!=null;p=Path.GetDirectoryName(p))
            if((Directory.Exists(p)||File.Exists(p))&&(File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0)
                throw new InvalidDataException("Linked folders are not supported: "+p);
        return full;
    }
    private static bool Within(string path,string root)=>path.Equals(root,StringComparison.OrdinalIgnoreCase)||path.StartsWith(root.TrimEnd('\\','/')+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase);
    private static string Hash(string path){using var stream=File.OpenRead(path);return Convert.ToHexString(SHA256.HashData(stream));}
    private static void Closed()
    {
        foreach(var name in new[]{"underrail","BepInEx.NET.Framework.Launcher"})
            foreach(var process in Process.GetProcessesByName(name))
                using(process)throw new InvalidOperationException("Close Underrail before preparing a game copy.");
    }
    internal static string Detect()
    {
        var roots=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            var steam=Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam")?.GetValue("SteamPath") as string;
            if(!string.IsNullOrWhiteSpace(steam))roots.Add(steam);
            var fallback=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),"Steam");
            if(Directory.Exists(fallback))roots.Add(fallback);
            foreach(var root in roots.ToArray())
            {
                string libraries=Path.Combine(root,"steamapps","libraryfolders.vdf");
                if(!File.Exists(libraries)||new FileInfo(libraries).Length>1048576)continue;
                foreach(Match m in Regex.Matches(File.ReadAllText(libraries),@"(?m)^\s*""path""\s+""([^""\r\n]+)"""))
                    roots.Add(m.Groups[1].Value.Replace(@"\\",@"\"));
            }
            foreach(var root in roots)
            {
                var manifest=Path.Combine(root,"steamapps","appmanifest_250520.acf");
                if(!File.Exists(manifest))continue;
                var name=ManifestValue(manifest,"installdir");
                if(name!=Path.GetFileName(name)||string.IsNullOrWhiteSpace(name))continue;
                var folder=Path.Combine(root,"steamapps","common",name);
                try{ValidateSource(folder);return folder;}catch{}
            }
        }catch{}
        // Other storefronts may place their installations outside a Steam library.
        // Offer a manual folder selection if no compatible install is registered.
        try
        {
            foreach(var view in new[]{RegistryView.Registry32,RegistryView.Registry64})
            using(var hive=RegistryKey.OpenBaseKey(RegistryHive.LocalMachine,view))
            using(var games=hive.OpenSubKey(@"SOFTWARE\GOG.com\Games"))
            {
                if(games==null)continue;
                foreach(string id in games.GetSubKeyNames())
                using(var entry=games.OpenSubKey(id))
                {
                    if(!string.Equals(entry?.GetValue("gameName") as string,"Underrail",StringComparison.OrdinalIgnoreCase))continue;
                    if(entry.GetValue("path") is string folder)
                        try{return ValidateSource(folder);}catch{}
                }
            }
        }catch{}
        return null;
    }
    private static string ManifestValue(string path,string key)
    {
        if(new FileInfo(path).Length>1048576)throw new InvalidDataException("Invalid Steam app manifest.");
        var text=File.ReadAllText(path);
        if(!Regex.IsMatch(text,@"(?is)^\s*""AppState""\s*\{"))throw new InvalidDataException("Invalid Steam app manifest.");
        var matches=Regex.Matches(text,@"(?im)^\s*"""+Regex.Escape(key)+@"""\s+""([^""\r\n]*)""\s*$");
        if(matches.Count!=1)throw new InvalidDataException("Invalid Steam manifest field: "+key);
        return matches[0].Groups[1].Value;
    }
    internal static string ValidateSource(string path)
    {
        string source=Safe(path);
        if(!Directory.Exists(source))throw new DirectoryNotFoundException("Select an installed Underrail game folder.");
        // Steam metadata is required for a Steam library, not for a separately installed copy.
        // Compatibility is always determined by the verified executable fingerprint.
        if(source.Split('\\','/').Any(p=>p.Equals("steamapps",StringComparison.OrdinalIgnoreCase)))
        {
            string common=Path.GetDirectoryName(source),steamapps=Path.GetDirectoryName(common);
            if(!string.Equals(Path.GetFileName(common),"common",StringComparison.OrdinalIgnoreCase)||
                !string.Equals(Path.GetFileName(steamapps),"steamapps",StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Select the original Underrail folder inside Steam's steamapps/common directory.");
            var manifest=Safe(Path.Combine(steamapps,"appmanifest_250520.acf"));
            if(!File.Exists(manifest)||ManifestValue(manifest,"appid")!="250520"||
                !string.Equals(ManifestValue(manifest,"installdir"),Path.GetFileName(source),StringComparison.OrdinalIgnoreCase)||
                !Regex.IsMatch(ManifestValue(manifest,"buildid"),@"^\d+$"))
                throw new InvalidDataException("Steam does not identify this folder as an Underrail installation.");
        }
        foreach(var entry in new DirectoryInfo(source).EnumerateFileSystemInfos())ValidateEntry(entry);
        var exe=Safe(Path.Combine(source,"underrail.exe"));
        if(!File.Exists(exe)||Hash(exe)!=ProfileStore.SupportedHash)
            throw new InvalidDataException("This executable build is not supported. No files were changed. Steam ownership alone does not determine compatibility.");
        return source;
    }
    private static IEnumerable<FileInfo> Files(string root)
    {
        foreach(var directory in new DirectoryInfo(root).EnumerateDirectories())
        {
            ValidateEntry(directory);
            foreach(var file in Files(directory.FullName))yield return file;
        }
        foreach(var file in new DirectoryInfo(root).EnumerateFiles()){ValidateEntry(file);yield return file;}
    }
    private static void ValidateEntry(FileSystemInfo item)
    {
        if((item.Attributes&FileAttributes.ReparsePoint)!=0||
            Regex.IsMatch(item.Name,@"(?i)(fitgirl|tenoke|codex|plaza|goldberg|steam_emu|repack)")||
            new[]{"BepInEx","BepInEx.NET.Framework.Launcher.exe","winhttp.dll","doorstop_config.ini"}.Contains(item.Name,StringComparer.OrdinalIgnoreCase))
            throw new InvalidDataException("Source contains a linked file, unsupported distribution marker or existing loader: "+item.Name);
    }
    private static void ValidatePayload()
    {
        var manifest=Payload+".sha256";
        if(!File.Exists(Payload)||!File.Exists(manifest))throw new InvalidDataException("This editor build has no installation payload. Use the complete release package.");
        if(!Regex.IsMatch(File.ReadAllText(manifest).Trim(),@"^[0-9A-Fa-f]{64}$")||
            !Hash(Payload).Equals(File.ReadAllText(manifest).Trim(),StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Installation payload integrity check failed.");
    }
    // Update only the verified plugin in an already prepared, closed copy.
    internal static bool UpdatePreparedPlugin(ProfileStore store)
    {
        store.ValidateTarget();store.EnsureClosed();ValidatePayload();
        var destination=Safe(Path.Combine(store.Root,"BepInEx","plugins",PluginName));
        return ReplacePlugin(Payload,destination,store.EnsureClosed);
    }
    internal static bool ReplacePlugin(string source,string destination,Action ensureClosed)
    {
        source=Safe(source);destination=Safe(destination);
        if(Hash(destination)==Hash(source))return false;
        var temporary=Safe(destination+"."+Guid.NewGuid().ToString("N")+".tmp");
        var backup=Safe(destination+".previous");
        try
        {
            File.Copy(source,temporary,false);
            if(Hash(temporary)!=Hash(source))throw new IOException("Plugin copy verification failed.");
            ensureClosed();
            File.Replace(temporary,destination,backup);
            return true;
        }
        finally{if(File.Exists(temporary))File.Delete(temporary);}
    }
    internal static void ExtractLoader(string archive,string destination)
    {
        if(Hash(archive)!=LoaderHash)throw new InvalidDataException("The official loader download did not match its pinned checksum.");
        // ExtractToDirectory rejects paths escaping the destination; no existing files are overwritten.
        ZipFile.ExtractToDirectory(archive,destination);
        var launcher=Safe(Path.Combine(destination,"BepInEx.NET.Framework.Launcher.exe"));
        var core=Safe(Path.Combine(destination,"BepInEx","core"));
        if(!File.Exists(launcher)||!File.Exists(Path.Combine(core,"BepInEx.NET.Common.dll")))throw new InvalidDataException("Unexpected loader layout.");
        byte[] image=File.ReadAllBytes(launcher);
        if(image.Length<64||BitConverter.ToUInt16(image,0)!=0x5a4d)throw new InvalidDataException("Expected a Windows launcher.");
        int pe=BitConverter.ToInt32(image,0x3c);
        if(pe<64||pe>image.Length-26||BitConverter.ToUInt32(image,pe)!=0x4550||
            BitConverter.ToUInt16(image,pe+4)!=0x014c||BitConverter.ToUInt16(image,pe+24)!=0x010b)
            throw new InvalidDataException("Expected the pinned x86 launcher.");
        image[pe+22]|=0x20; // Match the existing, tested staging script's launcher setting.
        File.WriteAllBytes(launcher,image);
    }
    internal static void CopyFiles(string source,string staged,FileInfo[] files,Action<string> progress)
    {
        source=Safe(source);staged=Safe(staged);
        if(Within(staged,source)||Within(source,staged))throw new InvalidDataException("Copy source and destination overlap.");
        int done=0;
        foreach(var file in files)
        {
            ValidateEntry(file);
            string original=Safe(file.FullName);
            if(!Within(original,source))throw new InvalidDataException("Unexpected source file.");
            string target=Safe(Path.Combine(staged,Path.GetRelativePath(source,original)));
            if(!Within(target,staged))throw new InvalidDataException("Unexpected destination file.");
            Directory.CreateDirectory(Path.GetDirectoryName(target));File.Copy(original,target,false);
            if(++done%100==0)progress("Copying game files: "+done+" / "+files.Length);
        }
    }
    internal static string Prepare(string input,string output,Action<string> progress)
    {
        Closed();ValidatePayload();
        string source=ValidateSource(input),destination=Safe(output);
        if(File.Exists(destination)||Directory.Exists(destination)||!Directory.Exists(Path.GetDirectoryName(destination))||
            Within(destination,source)||Within(source,destination)||Within(destination,AppContext.BaseDirectory.TrimEnd('\\','/'))||
            destination.Split('\\','/').Any(p=>p.Equals("steamapps",StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException("Choose a new folder outside the original game installation, Steam and the editor. Its parent folder must exist.");
        progress("Checking the original game files...");
        var files=Files(source).ToArray();
        var drive=new DriveInfo(Path.GetPathRoot(destination));
        if(drive.AvailableFreeSpace<files.Sum(f=>f.Length)+150L*1024*1024)throw new IOException("Not enough free space for a separate game copy.");
        string temp=Path.Combine(Path.GetDirectoryName(destination),".ube-prepare-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        try
        {
            string archive=Path.Combine(temp,"loader.zip"),staged=Path.Combine(temp,"game");
            Directory.CreateDirectory(staged);
            progress("Downloading the pinned game loader...");
            using(var http=new HttpClient{Timeout=TimeSpan.FromMinutes(5)})
            using(var response=http.GetAsync(LoaderUrl,HttpCompletionOption.ResponseHeadersRead).GetAwaiter().GetResult())
            {
                response.EnsureSuccessStatusCode();
                using var from=response.Content.ReadAsStream();
                using var to=File.Create(archive);byte[] buffer=new byte[65536];long total=0;
                int count;while((count=from.Read(buffer,0,buffer.Length))!=0)
                {
                    total+=count;if(total>32L*1024*1024)throw new InvalidDataException("Loader download exceeds the expected size.");
                    to.Write(buffer,0,count);
                }
            }
            if(Hash(archive)!=LoaderHash)throw new InvalidDataException("The loader download failed its integrity check.");
            progress("Copying game files. The original installation remains unchanged...");
            CopyFiles(source,staged,files,progress);
            if(Hash(Path.Combine(staged,"underrail.exe"))!=ProfileStore.SupportedHash)throw new InvalidDataException("The game changed during copying.");
            progress("Installing the verified loader and balance plugin...");
            ExtractLoader(archive,staged);
            var plugins=Path.Combine(staged,"BepInEx","plugins");var config=Path.Combine(staged,"BepInEx","config");
            Directory.CreateDirectory(plugins);Directory.CreateDirectory(config);
            File.Copy(Payload,Path.Combine(plugins,PluginName),false);
            File.WriteAllText(Path.Combine(config,"BepInEx.cfg"),"[Preloader.Entrypoint]\r\nAssembly = underrail.exe\r\n");
            new ProfileStore(staged).ValidateTarget();
            Closed();Directory.Move(staged,destination);
            File.Delete(archive);Directory.Delete(temp);
            return destination;
        }
        catch(Exception error)
        {
            // Do not recursively delete a directory after a failed copy. The unique staging path is reported.
            throw new IOException(error.Message+"\nIncomplete setup files (safe to remove after closing setup): "+temp,error);
        }
    }
}
