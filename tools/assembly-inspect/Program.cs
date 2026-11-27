using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

return Run(args);

static int Run(string[] args)
{
    if (args.Length != 1 && (args.Length != 3 || args[1] != "--match"))
    {
        Console.Error.WriteLine("Usage: AssemblyInspect <assembly-path> [--match <regex>]");
        return 2;
    }

    try
    {
        Regex? match = args.Length == 3
            ? new Regex(args[2], RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100))
            : null;
        using var stream = new FileStream(args[0], FileMode.Open, FileAccess.Read, FileShare.Read);
        long size = stream.Length;
        string hash = Convert.ToHexStringLower(SHA256.HashData(stream));
        stream.Position = 0;
        using var pe = new PEReader(stream, PEStreamOptions.LeaveOpen);
        var headers = pe.PEHeaders;
        var peHeader = headers.PEHeader ?? throw new BadImageFormatException("File is not a PE image.");
        foreach (var section in headers.SectionHeaders)
        {
            if (section.PointerToRawData < 0 || section.SizeOfRawData < 0 ||
                (long)section.PointerToRawData + section.SizeOfRawData > size)
                throw new BadImageFormatException("A PE section extends beyond the file.");
        }

        var cor = headers.CorHeader;
        if (cor is not null && !pe.HasMetadata)
            throw new BadImageFormatException("The CLR header does not contain valid metadata.");

        object? metadata = null;
        object? clr = null;
        if (cor is not null)
        {
            var flags = cor.Flags;
            // ECMA-335: required alone means required, both bits mean preferred.
            var bitness = flags & (CorFlags.Requires32Bit | CorFlags.Prefers32Bit);
            clr = new
            {
                flags = flags.ToString(),
                flagsValue = (uint)flags,
                ilOnly = (flags & CorFlags.ILOnly) != 0,
                requires32Bit = bitness == CorFlags.Requires32Bit,
                prefers32Bit = bitness == (CorFlags.Requires32Bit | CorFlags.Prefers32Bit)
            };
            MetadataReader reader = pe.GetMetadataReader();
            ModuleDefinition module = reader.GetModuleDefinition();
            object? assembly = null;
            string? framework = null;
            if (reader.IsAssembly)
            {
                AssemblyDefinition definition = reader.GetAssemblyDefinition();
                assembly = new { name = reader.GetString(definition.Name), version = definition.Version.ToString() };
                framework = GetTargetFramework(reader, definition);
            }

            var references = reader.AssemblyReferences.Select(handle =>
            {
                AssemblyReference reference = reader.GetAssemblyReference(handle);
                return new
                {
                    name = reader.GetString(reference.Name),
                    version = reference.Version.ToString(),
                    culture = reference.Culture.IsNil ? null : reader.GetString(reference.Culture),
                    publicKeyOrToken = Hex(reader.GetBlobBytes(reference.PublicKeyOrToken)),
                    flags = reference.Flags.ToString()
                };
            }).ToArray();

            var candidates = match is null ? null : FindCandidates(pe, reader, match);
            metadata = new
            {
                version = reader.MetadataVersion,
                targetFramework = framework,
                assembly,
                moduleName = reader.GetString(module.Name),
                mvid = reader.GetGuid(module.Mvid).ToString("D"),
                references,
                candidates
            };
        }

        var result = new
        {
            sha256 = hash,
            size,
            pe = new { machine = headers.CoffHeader.Machine.ToString(), magic = peHeader.Magic.ToString() },
            managed = cor is not null,
            clr,
            metadata
        };
        Console.WriteLine(JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true }));
        return 0;
    }
    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or BadImageFormatException
        or ArgumentException or InvalidOperationException or OverflowException or RegexMatchTimeoutException
        or NotSupportedException)
    {
        Console.Error.WriteLine($"AssemblyInspect: {ex.Message}");
        return 1;
    }
}

static object[] FindCandidates(PEReader pe, MetadataReader reader, Regex match)
{
    var candidates = new List<object>();
    foreach (TypeDefinitionHandle typeHandle in reader.TypeDefinitions)
    {
        TypeDefinition type = reader.GetTypeDefinition(typeHandle);
        string name = TypeName(reader, typeHandle);
        bool typeMatches = match.IsMatch(name);
        var methods = new List<object>();
        foreach (MethodDefinitionHandle methodHandle in type.GetMethods())
        {
            MethodDefinition method = reader.GetMethodDefinition(methodHandle);
            string methodName = reader.GetString(method.Name);
            if (!typeMatches && !match.IsMatch(name + "::" + methodName))
                continue;

            string? ilHash = null;
            if (method.RelativeVirtualAddress != 0 &&
                (method.ImplAttributes & MethodImplAttributes.CodeTypeMask) == MethodImplAttributes.IL)
            {
                byte[] il = pe.GetMethodBody(method.RelativeVirtualAddress).GetILBytes()
                    ?? throw new BadImageFormatException("Method body has no IL bytes.");
                ilHash = Hex(SHA256.HashData(il));
            }
            methods.Add(new
            {
                name = methodName,
                token = Token(methodHandle),
                signature = Hex(reader.GetBlobBytes(method.Signature)),
                ilSha256 = ilHash
            });
        }
        if (typeMatches || methods.Count != 0)
            candidates.Add(new { name, token = Token(typeHandle), methods });
    }
    return candidates.ToArray();
}

static string TypeName(MetadataReader reader, TypeDefinitionHandle handle)
{
    var type = reader.GetTypeDefinition(handle);
    if (type.GetDeclaringType().IsNil)
        return QualifiedName(reader, type);

    var names = new Stack<string>();
    var visited = new HashSet<TypeDefinitionHandle>();
    while (!handle.IsNil)
    {
        if (!visited.Add(handle))
            throw new BadImageFormatException("Cyclic nested type metadata.");
        type = reader.GetTypeDefinition(handle);
        names.Push(QualifiedName(reader, type));
        handle = type.GetDeclaringType();
    }
    return string.Join("+", names);
}

static string QualifiedName(MetadataReader reader, TypeDefinition type)
{
    string name = reader.GetString(type.Name);
    return type.Namespace.IsNil ? name : reader.GetString(type.Namespace) + "." + name;
}

static string? GetTargetFramework(MetadataReader reader, AssemblyDefinition assembly)
{
    foreach (CustomAttributeHandle handle in assembly.GetCustomAttributes())
    {
        CustomAttribute attribute = reader.GetCustomAttribute(handle);
        EntityHandle parent;
        string constructor;
        if (attribute.Constructor.Kind == HandleKind.MemberReference)
        {
            var member = reader.GetMemberReference((MemberReferenceHandle)attribute.Constructor);
            parent = member.Parent;
            constructor = reader.GetString(member.Name);
        }
        else if (attribute.Constructor.Kind == HandleKind.MethodDefinition)
        {
            var method = reader.GetMethodDefinition((MethodDefinitionHandle)attribute.Constructor);
            parent = method.GetDeclaringType();
            constructor = reader.GetString(method.Name);
        }
        else continue;

        string? ns = null, name = null;
        if (parent.Kind == HandleKind.TypeReference)
        {
            var type = reader.GetTypeReference((TypeReferenceHandle)parent);
            ns = reader.GetString(type.Namespace);
            name = reader.GetString(type.Name);
        }
        else if (parent.Kind == HandleKind.TypeDefinition)
        {
            var type = reader.GetTypeDefinition((TypeDefinitionHandle)parent);
            ns = reader.GetString(type.Namespace);
            name = reader.GetString(type.Name);
        }
        if (constructor != ".ctor" || ns != "System.Runtime.Versioning" || name != "TargetFrameworkAttribute")
            continue;

        BlobReader blob = reader.GetBlobReader(attribute.Value);
        if (blob.ReadUInt16() != 1)
            throw new BadImageFormatException("Invalid TargetFrameworkAttribute prolog.");
        string? value = blob.ReadSerializedString();
        _ = blob.ReadUInt16(); // Number of named arguments; the fixed string is all we need.
        return value;
    }
    return null;
}

static string Token(EntityHandle handle) => $"0x{MetadataTokens.GetToken(handle):X8}";
static string Hex(byte[] bytes) => Convert.ToHexStringLower(bytes);
