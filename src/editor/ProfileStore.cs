using System.Diagnostics;
using System.Security.Cryptography;
using UnderrailBalance.Plugin;

namespace UnderrailBalance.Editor;

internal sealed class ProfileStore
{
    internal const string SupportedHash="C76248FF1082CE852FBCEC25349CD2E15A80696BCEE3F1B7E1D74BB19DAA8A7C";
    internal static readonly string[] Names=Catalog.Panels.Select(p=>p.FileName).Concat(new[]{"underrailbalance.pistol.cfg","underrailbalance.weapon.cfg"}).ToArray();
    internal string Root {get;}
    internal string Config {get;}
    internal string BackupRoot {get;}
    private readonly bool testOnly;
    internal ProfileStore(string root,bool testOnly=false)
    {
        this.testOnly=testOnly;
        Root=Safe(root);
        Config=Safe(Path.Combine(Root,"BepInEx","config"));
        BackupRoot=Safe(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"UnderrailBalanceEditor","profile-backups",Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(Root.ToUpperInvariant())))[..16]));
        ValidateTarget();
    }
    internal static string Safe(string path)
    {
        if(!Path.IsPathFullyQualified(path)||path.StartsWith(@"\\")||path.Split('\\','/').Any(p=>p==".."||p.EndsWith(' ')||p.EndsWith('.')))
            throw new InvalidDataException("Use a normal local absolute path.");
        string full=Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        for(var p=full;p!=null;p=Path.GetDirectoryName(p))
            if((File.Exists(p)||Directory.Exists(p))&&(File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0)
                throw new InvalidDataException("Reparse point not allowed: "+p);
        return full;
    }
    internal void ValidateTarget()
    {
        Safe(Root);Safe(Config);
        if(!Directory.Exists(Config))throw new DirectoryNotFoundException("Select an already staged modded game copy (BepInEx/config missing).");
        if(testOnly)return;
        if(Root.Split(Path.DirectorySeparatorChar).Any(x=>x.Equals("steamapps",StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException("Select a separate prepared working copy, not the Steam installation.");
        foreach(var name in new[]{"underrail.exe","BepInEx.NET.Framework.Launcher.exe","BepInEx/plugins/UnderrailBalance.Plugin.dll"})
            if(!File.Exists(Safe(Path.Combine(Root,name))))throw new FileNotFoundException("Prepared copy missing "+name);
        using var exe=File.OpenRead(Path.Combine(Root,"underrail.exe"));
        if(Convert.ToHexString(SHA256.HashData(exe))!=SupportedHash)throw new InvalidDataException("Unsupported game executable. No changes made.");
    }
    internal void EnsureClosed()
    {
        if(testOnly)return;
        foreach(var name in new[]{"underrail","BepInEx.NET.Framework.Launcher"})
            foreach(var p in Process.GetProcessesByName(name))
                using(p)throw new InvalidOperationException("Close Underrail and its modded launcher before writing profiles.");
    }
    internal byte[] ReadBalanceReference()
    {
        var path=Safe(Path.Combine(Config,"underrailbalance.balance-catalog.json"));
        if(!File.Exists(path))return null;
        if(new FileInfo(path).Length>1048576)throw new InvalidDataException("Balance reference is too large.");
        return File.ReadAllBytes(path);
    }
    internal byte[] ReadWeaponReference()
    {
        var path=Safe(Path.Combine(Config,"underrailbalance.weapon-catalog.json"));
        if(!File.Exists(path))return null;
        if(new FileInfo(path).Length>524288)throw new InvalidDataException("Weapon reference is too large.");
        return File.ReadAllBytes(path);
    }
    internal byte[] ReadMerchantReference()
    {
        var path=Safe(Path.Combine(Config,"underrailbalance.merchant-catalog-v2.json"));
        if(!File.Exists(path))return null;
        if(new FileInfo(path).Length>65536)throw new InvalidDataException("The merchant list is too large.");
        return File.ReadAllBytes(path);
    }
    internal byte[] ReadPsiReference()
    {
        var path=Safe(Path.Combine(Config,"underrailbalance.psi-catalog.json"));
        if(!File.Exists(path))return null;
        if(new FileInfo(path).Length>65536)throw new InvalidDataException("The psionics list is too large.");
        return File.ReadAllBytes(path);
    }
    internal byte[] ReadItemReference()
    {
        var path=Safe(Path.Combine(Config,ItemReferences.FileName));
        if(!File.Exists(path))return null;
        if(new FileInfo(path).Length>1048576)throw new InvalidDataException("The item list is too large.");
        return File.ReadAllBytes(path);
    }
    internal Dictionary<string,byte[]> Snapshot()
    {
        ValidateTarget();
        return Names.ToDictionary(n=>n,n=>{
            var path=Safe(Path.Combine(Config,n));
            if(!File.Exists(path))return null;
            int limit=n switch{ItemSettings.FileName=>ItemSettings.MaximumProfileBytes,ZoneSettings.FileName=>ZoneSettings.MaximumBytes,"underrailbalance.economy.cfg"=>65536,_=>32768};
            if(new FileInfo(path).Length>limit)throw new InvalidDataException("Unexpected oversized profile: "+n);
            return File.ReadAllBytes(path);
        },StringComparer.Ordinal);
    }
    internal static bool Equal(byte[] a,byte[] b)=>a==null?b==null:b!=null&&a.SequenceEqual(b);
    private static void RequireEqual(Dictionary<string,byte[]> expected,Dictionary<string,byte[]> actual)
    {
        foreach(var n in Names)if(!Equal(expected[n],actual[n]))throw new IOException("Profile changed externally: "+n+". Reload before applying.");
    }
    private void Write(string name,byte[] bytes)
    {
        if(!Names.Contains(name))throw new InvalidDataException("Unexpected profile filename.");
        var dest=Safe(Path.Combine(Config,name));
        if(bytes==null){if(File.Exists(dest))File.Delete(dest);return;}
        var tmp=Path.Combine(Config,".ube-"+Guid.NewGuid().ToString("N")+".tmp");
        try {using(var stream=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){stream.Write(bytes);stream.Flush(true);}File.Move(tmp,dest,true);}
        finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
    internal void CheckCurrent(Dictionary<string,byte[]> expected)=>RequireEqual(expected,Snapshot());
    internal string Apply(Dictionary<string,byte[]> expected,Dictionary<string,byte[]> changes)
    {
        using var mutex=new Mutex(false,@"Local\UnderrailBalanceEditor-"+Path.GetFileName(BackupRoot));
        bool acquired=false;
        try
        {
            try{acquired=mutex.WaitOne(TimeSpan.FromSeconds(5));}
            catch(AbandonedMutexException){acquired=true;}
            if(!acquired)throw new IOException("Another editor is applying changes to this game copy.");
            return ApplyLocked(expected,changes);
        }
        finally{if(acquired)mutex.ReleaseMutex();}
    }
    private string ApplyLocked(Dictionary<string,byte[]> expected,Dictionary<string,byte[]> changes)
    {
        ValidateTarget();EnsureClosed();
        foreach(var pair in changes)
        {
            if(!Names.Contains(pair.Key))throw new InvalidDataException("Unknown profile.");
            var spec=Catalog.Panels.SingleOrDefault(p=>p.FileName==pair.Key);
            if(spec!=null&&pair.Value!=null)ProfileCodec.Decode(spec,pair.Value);
        }
        var before=Snapshot();RequireEqual(expected,before);
        var changed=changes.Where(p=>!Equal(before[p.Key],p.Value)).ToArray();
        if(changed.Length==0)return null;
        Directory.CreateDirectory(Safe(BackupRoot));
        var backup=Safe(Path.Combine(BackupRoot,DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N")[..8]));
        Directory.CreateDirectory(backup);
        foreach(var n in Names)if(before[n]!=null)File.WriteAllBytes(Path.Combine(backup,n),before[n]);
        File.WriteAllText(Path.Combine(backup,"snapshot.complete"),"Underrail Balance Editor snapshot v1");
        var written=new List<string>();
        try
        {
            foreach(var pair in changed){written.Add(pair.Key);Write(pair.Key,pair.Value);}
        }
        catch(Exception error)
        {
            var failures=new List<string>();
            foreach(var n in written.AsEnumerable().Reverse())try{Write(n,before[n]);}catch(Exception restore){failures.Add(n+": "+restore.Message);}
            throw new IOException("Apply failed. Backup: "+backup+(failures.Count==0?" (rollback completed).":" Rollback failed: "+string.Join("; ",failures)),error);
        }
        return backup;
    }
    internal string[] Backups()=>Directory.Exists(BackupRoot)?Directory.GetDirectories(Safe(BackupRoot)).Where(d=>File.Exists(Path.Combine(Safe(d),"snapshot.complete"))).OrderByDescending(x=>x).ToArray():[];
    internal Dictionary<string,byte[]> ReadBackup(string directory)
    {
        var path=Safe(directory);
        if(!Backups().Contains(path,StringComparer.OrdinalIgnoreCase))throw new InvalidDataException("Not a complete backup for this copy.");
        return Names.ToDictionary(n=>n,n=>File.Exists(Safe(Path.Combine(path,n)))?File.ReadAllBytes(Path.Combine(path,n)):null,StringComparer.Ordinal);
    }
}
