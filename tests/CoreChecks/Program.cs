using ShoreSync;
using System.IO.Compression;
using static ShoreSync.ZoneAction;

int passed = 0;
void Check(bool ok, string name)
{
    if (!ok) throw new Exception(name);
    passed++;
}
Check(TerrainRules.InRange(2, -1, 2, false), "forge eastern tile");
Check(!TerrainRules.InRange(3, -1, 2, false), "outgoing east after retreat");
Check(!TerrainRules.InRange(-2, -2, 2, false), "round corner excluded");
Check(TerrainRules.InRange(-2, -2, 2, true), "classic square corner");
Check(!TerrainRules.InRange(0, 3, 2, true), "classic north outside");
Check(TerrainRules.InRange(0, 0, 0, false), "center");
var flat = new float[1089];
var raised = new float[1089];
raised[1088] = .15f;
Check(TerrainRules.Compare(flat, null, 0) == Ignore, "flat");
Check(TerrainRules.Compare(raised, null, 0) == Store, "threshold");
Check(TerrainRules.Compare(flat, raised, 1) == Remove, "restored ground");
Check(TerrainRules.Compare(raised, raised, 1) == Ignore, "same zone");
Check(TerrainRules.Compare(raised, null, 8192) == Ignore, "capacity");
var changed = (float[])raised.Clone();
changed[1] = -.05f;
Check(TerrainRules.Compare(changed, raised, 1) == Ignore, "jitter");
changed[1] = -.1f;
Check(TerrainRules.Compare(changed, raised, 8192) == Store, "update at capacity");
var depths = new float[]{-1, 0, 5, 11};
var cached = new float[]{0, 0, .5f, 1};
Check(!TerrainRules.DepthChanged(depths, cached), "clamping");
Check(!TerrainRules.DepthChanged(null, cached), "missing depths");
Check(!TerrainRules.DepthChanged(depths, new float[3]), "short cache");
var random = new Random(4553);
for (int i = 0; i < 10000; i++)
{
    bool expected = false;
    for (int j = 0; j < 4; j++)
    {
        depths[j] = random.Next(-50, 151) / 10f;
        cached[j] = Math.Clamp(depths[j] / 10f, 0, 1) + (i % 2 == 0 && j == i % 7 ? .001f : .000001f);
        expected |= Math.Abs(Math.Clamp(depths[j] / 10f, 0, 1) - cached[j]) > .00001f;
    }
    Check(TerrainRules.DepthChanged(depths, cached) == expected, "four corner comparison");
}
depths[3] = float.NaN;
Check(!TerrainRules.DepthChanged(depths, cached), "invalid input");
var zones = new Dictionary<(int x,int z),float[]> { [(-2,4)] = changed, [(7,-1)] = raised };
using var stream = new MemoryStream();
WorldCache.Write(stream, zones, k => k.x, k => k.z, zones.ToDictionary(p=>p.Key,p=>new byte[1089]));
stream.Position = 0;
var read = new Dictionary<(int,int),float[]>();
WorldCache.Read(stream, (x,z,v,q) => read.Add((x,z),v));
Check(read.Count == 2 && zones.All(p => read[p.Key].SequenceEqual(p.Value)), "round trip");
foreach (var (version, count) in new[]{(3,0),(2,1),(1,-1),(1,8193),(1,1)})
{
    using var buffer = new MemoryStream();
    using (var zip = new GZipStream(buffer, CompressionMode.Compress, true))
    using (var writer = new BinaryWriter(zip)) { writer.Write(version); writer.Write(count); }
    buffer.Position = 0;
    try { WorldCache.Read(buffer, (_,_,_,_) => {}); throw new Exception("Bad cache accepted"); }
    catch (Exception e) when (e is InvalidDataException or EndOfStreamException) { passed++; }
}
CoverageChecks.Run(Check);
Console.WriteLine($"PASS {passed} terrain, depth and cache assertions");
