using System.Buffers;
using System.Buffers.Binary;
using System.Formats.Nrbf;
using System.IO.Compression;
using UnderrailBalance.Plugin;

namespace UnderrailBalance.Editor;

internal record ZoneArea(string Id,string Name,string Region,int Control);

internal static class ZoneReferences
{
    internal static ZoneArea[] Load(string root)
    {
        var maps=Path.Combine(root,"data","maps");
        var folder=ProfileStore.Safe(Path.Combine(maps,"locale","static"));
        if(!Directory.Exists(folder))return [];
        // Read records, never instantiate serialized game types in the editor.
        using var world=Open(ProfileStore.Safe(Path.Combine(maps,"world","southunderrail.world")));
        var descriptor=NrbfDecoder.DecodeClassRecord(world);
        var count=descriptor.GetInt32("WM:L:Count");
        if(count is <1 or >4096)throw new InvalidDataException("Unexpected world size.");
        var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var areas=new List<ZoneArea>(count);
        var buffer=ArrayPool<byte>.Shared.Rent(2*1024*1024);
        try
        {
            for(int i=0;i<count;i++)
            {
                var row=descriptor.GetClassRecord("WM:L:"+i);
                var id=row?.GetString("LD1:I")??throw new InvalidDataException("Missing locale ID.");
                if(!ZoneSettings.IsKey("zone."+id.ToLowerInvariant()))throw new InvalidDataException("Invalid world locale ID.");
                var file=Path.Combine(folder,id+".uz");
                if(!seen.Add(id)||!File.Exists(file))continue;
                if((File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException("Linked map file: "+id);
                var name=row.GetString("LD1:N")??id;
                var region=name.Split(" - ",2)[0];
                name+=id.ToLowerInvariant() switch
                {
                    "jye1"=>" (main level)","jye2"=>" (lower prison)","jye3"=>" (elevator access)",_=>""
                };
                using var map=Open(file);
                areas.Add(new(id,name,region,ReadLevel(map,buffer)));
            }
        }
        finally{ArrayPool<byte>.Shared.Return(buffer);}
        return areas.OrderBy(a=>a.Region).ThenBy(a=>a.Name).ThenBy(a=>a.Id).ToArray();
    }

    private static GZipStream Open(string path)
    {
        var file=File.OpenRead(path);
        file.Position=24;
        return new GZipStream(file,CompressionMode.Decompress);
    }

    // In this build the root property name occurs within 49 KiB. Only zones
    // with a security list need the later faction record, before 1.4 MiB.
    private static int ReadLevel(Stream map,byte[] buffer)
    {
        int count=map.ReadAtLeast(buffer.AsSpan(0,65536),65536,false);
        if(buffer.AsSpan(0,count).IndexOf("ZoneSecuritySettings"u8)<0)return 0;
        count+=map.ReadAtLeast(buffer.AsSpan(count),buffer.Length-count,false);
        var bytes=buffer.AsSpan(0,count);
        if(bytes.IndexOf("Z0:F:Count\0\u0008\u0002\0\0\0\0\0\0\0"u8)>=0)return 0;
        // The supported maps have one root faction entry, with a string or null ID.
        int entry=bytes.IndexOf("FZ0:F\u0005FZ0:L"u8);
        if(entry>=0)
        {
            ReadOnlySpan<byte> field="\u0003eZ0\u0001\0\0\0\u0007value__\0\u0008\u0002\0\0\0"u8;
            var record=bytes[entry..];
            int offset=record.IndexOf(field);
            if(offset is >=0 and <128&&record.Length>=offset+field.Length+4)
            {
                int level=BinaryPrimitives.ReadInt32LittleEndian(record[(offset+field.Length)..]);
                if((uint)level<ZoneSettings.Levels.Length)return level;
            }
        }
        throw new InvalidDataException("Unrecognized zone security record.");
    }
}
