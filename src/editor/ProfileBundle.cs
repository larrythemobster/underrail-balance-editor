using System.Text.Json;
using System.Text;

namespace UnderrailBalance.Editor;

internal static class ProfileBundle
{
    internal const int MaximumBytes=1024*1024;
    internal static byte[] Encode(Dictionary<string,byte[]> profiles)
    {
        using var buffer=new MemoryStream();
        using(var writer=new Utf8JsonWriter(buffer,new JsonWriterOptions{Indented=true}))
        {
            writer.WriteStartObject();writer.WriteNumber("schemaVersion",1);
            writer.WritePropertyName("profiles");writer.WriteStartObject();
            foreach(var spec in Catalog.Panels)
            {
                var bytes=profiles[spec.FileName];
                if(bytes==null){writer.WriteNull(spec.Id);continue;}
                var normalized=ProfileCodec.Encode(spec,ProfileCodec.Decode(spec,bytes));
                writer.WriteString(spec.Id,Encoding.UTF8.GetString(normalized));
            }
            writer.WriteEndObject();writer.WriteEndObject();
        }
        return buffer.ToArray();
    }
    internal static Dictionary<string,byte[]> Decode(byte[] bytes)
    {
        if(bytes.Length>MaximumBytes)throw new InvalidDataException("The preset exceeds 1 MiB.");
        using var doc=JsonDocument.Parse(bytes,new JsonDocumentOptions{MaxDepth=4});
        var root=doc.RootElement;
        if(root.ValueKind!=JsonValueKind.Object)throw new InvalidDataException("Expected a profile bundle object.");
        var keys=new HashSet<string>(StringComparer.Ordinal);
        foreach(var prop in root.EnumerateObject())
            if((prop.Name!="schemaVersion"&&prop.Name!="profiles")||!keys.Add(prop.Name))throw new InvalidDataException("Unexpected or duplicate bundle property.");
        if(keys.Count!=2||root.GetProperty("schemaVersion").ValueKind!=JsonValueKind.Number||!root.GetProperty("schemaVersion").TryGetInt32(out var version)||version!=1)
            throw new InvalidDataException("Expected profile bundle schemaVersion 1.");
        var entries=root.GetProperty("profiles");
        if(entries.ValueKind!=JsonValueKind.Object)throw new InvalidDataException("Expected profiles object.");
        var result=new Dictionary<string,byte[]>(StringComparer.Ordinal);
        foreach(var prop in entries.EnumerateObject())
        {
            var spec=Catalog.Panels.SingleOrDefault(p=>p.Id==prop.Name);
            if(spec==null||result.ContainsKey(spec.FileName))throw new InvalidDataException("Unknown or duplicate profile: "+prop.Name);
            byte[] value=null;
            if(prop.Value.ValueKind!=JsonValueKind.Null)
            {
                if(prop.Value.ValueKind!=JsonValueKind.String)throw new InvalidDataException("Invalid profile: "+prop.Name);
                value=Encoding.UTF8.GetBytes(prop.Value.GetString());
                ProfileCodec.Decode(spec,value);
            }
            result.Add(spec.FileName,value);
        }
        foreach(var panel in Catalog.Panels)
        {
            if(result.ContainsKey(panel.FileName))continue;
            if(panel.Id is not ("progression" or "items" or "gameplay" or "psi" or "zones"))throw new InvalidDataException("Preset is missing "+panel.Title+" settings.");
            result.Add(panel.FileName,null);
        }
        return result;
    }
}
