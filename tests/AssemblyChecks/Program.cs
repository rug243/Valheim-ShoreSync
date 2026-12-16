using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Security.Cryptography;

// Inspect metadata only. Never load or execute the supplied plugin.
var file = args.Length == 0 ? typeof(Program).Assembly.Location : args[0];
using var stream = File.OpenRead(file);
var hash = Convert.ToHexString(SHA256.HashData(stream));
stream.Position = 0;
using var pe = new PEReader(stream);
var flags = pe.PEHeaders.CorHeader?.Flags ?? throw new InvalidDataException("Missing CLI");
if (!flags.HasFlag(CorFlags.ILOnly) || flags.HasFlag(CorFlags.Requires32Bit)
    || pe.PEHeaders.CoffHeader.Machine != Machine.I386)
    throw new InvalidDataException("Expected AnyCPU IL");
var md = pe.GetMetadataReader();
var plugins = new List<string>();
var dependencies = new List<string>();
foreach (var handle in md.CustomAttributes)
{
    var attr = md.GetCustomAttribute(handle);
    if (attr.Constructor.Kind != HandleKind.MemberReference) continue;
    var parent = md.GetMemberReference((MemberReferenceHandle)attr.Constructor).Parent;
    if (parent.Kind != HandleKind.TypeReference) continue;
    var type = md.GetTypeReference((TypeReferenceHandle)parent);
    if (md.GetString(type.Namespace) != "BepInEx") continue;
    var blob = md.GetBlobReader(attr.Value);
    if (blob.ReadUInt16() != 1) throw new InvalidDataException();
    switch (md.GetString(type.Name))
    {
        case "BepInPlugin":
            var id = blob.ReadSerializedString();
            var name = blob.ReadSerializedString();
            var version = blob.ReadSerializedString();
            plugins.Add($"{id}@{version}");
            Console.WriteLine($"{name} {version}");
            break;
        case "BepInDependency":
            dependencies.Add(blob.ReadSerializedString()!);
            break;
    }
}
Console.WriteLine($"AnyCPU {hash} dependencies: {string.Join(", ", dependencies)}");
if (args.Length == 3 && args[1] == "--release")
{
    var version = args[2];
    var assembly = md.GetAssemblyDefinition();
    if (md.GetString(assembly.Name) != "ShoreSync" || assembly.Version.ToString(3) != version ||
        !plugins.Order(StringComparer.Ordinal).SequenceEqual(new[]{
            $"rug243.shoresync.water@{version}", $"rug243.shoresync@{version}"}) ||
        !dependencies.SequenceEqual(new[]{"j1ga.livingmap"}))
        throw new InvalidDataException("Unexpected release assembly, plugins or dependencies");
}
if (args.Contains("--api"))
{
    var game = md.GetString(md.GetAssemblyDefinition().Name) == "assembly_valheim";
    var required = game
        ? new[] { "WaterVolume.m_heightmap", "WaterVolume.m_normalizedDepth", "WaterVolume.m_oneDepth",
            "WaterVolume.m_forceDepth", "WaterVolume.m_waterSurface", "WaterVolume.DetectWaterDepth",
            "WaterVolume.SetupMaterial", "WaterVolume.Start", "WaterVolume.OnEnable",
            "WaterVolume.OnDisable", "Heightmap.UpdateCornerDepths" }
        : new[] { "StoreHeightZone" };
    var names = new HashSet<string>();
    foreach (var h in md.TypeDefinitions)
    {
        var type = md.GetTypeDefinition(h);
        var prefix = game ? md.GetString(type.Name) + "." : "";
        foreach (var f in type.GetFields()) names.Add(prefix + md.GetString(md.GetFieldDefinition(f).Name));
        foreach (var m in type.GetMethods())
        {
            var method = md.GetMethodDefinition(m);
            var name = md.GetString(method.Name);
            if (!game && name == "StoreHeightZone")
            {
                var sig = md.GetBlobReader(method.Signature);
                sig.ReadSignatureHeader();
                if (sig.ReadCompressedInteger() != 4) continue;
            }
            names.Add(prefix + name);
        }
    }
    if (!game && !plugins.Contains("j1ga.livingmap@0.19.2")) throw new InvalidDataException("LivingMap version");
    foreach (var item in required)
        if (!names.Contains(item)) throw new MissingMemberException(item);
    Console.WriteLine($"PASS {required.Length} reflection targets");
}
