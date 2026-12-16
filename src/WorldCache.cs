using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;

namespace ShoreSync;

internal static class WorldCache
{
    internal const int Side = 33, MaxZones = 8192;
    private const int Format = 2;

    // The caller clears all partially loaded zones on a read failure.
    internal static void Read(Stream input, Action<int, int, float[], byte[]> add)
    {
        using var gzip = new GZipStream(input, CompressionMode.Decompress, true);
        using var reader = new BinaryReader(gzip);
        int version = reader.ReadInt32();
        if (version != 1 && version != Format) throw new InvalidDataException("Unknown cache format.");
        int count = reader.ReadInt32();
        if (count < 0 || count > MaxZones) throw new InvalidDataException("Invalid zone count.");
        for (int i = 0; i < count; i++)
        {
            int x = reader.ReadInt32(), z = reader.ReadInt32();
            var values = new float[Side * Side];
            for (int j = 0; j < values.Length; j++) values[j] = reader.ReadInt16() / 20f;
            var scores = new byte[values.Length];
            if (version == Format)
            {
                for (int j = 0; j < scores.Length; j++)
                {
                    scores[j] = reader.ReadByte();
                    if (scores[j] > Coverage.Full) throw new InvalidDataException("Invalid coverage.");
                }
            }
            add(x, z, values, scores);
        }
        if (gzip.ReadByte() != -1) throw new InvalidDataException("Trailing zone data.");
    }

    internal static void Write<T>(Stream output, Dictionary<T, float[]> zones, Func<T,int> x, Func<T,int> z, Dictionary<T,byte[]> quality)
    {
        if (zones.Count > MaxZones) throw new InvalidDataException("Too many zones.");
        using var gzip = new GZipStream(output, CompressionLevel.Fastest, true);
        using var writer = new BinaryWriter(gzip);
        writer.Write(Format);
        writer.Write(zones.Count);
        foreach (var entry in zones)
        {
            writer.Write(x(entry.Key));
            writer.Write(z(entry.Key));
            if (entry.Value.Length != Side * Side) throw new InvalidDataException("Invalid zone dimensions.");
            foreach (float delta in entry.Value)
                writer.Write((short)Math.Max(short.MinValue, Math.Min(short.MaxValue, Math.Round(delta * 20f))));
            var scores = quality[entry.Key];
            if (scores.Length != Side * Side) throw new InvalidDataException("Invalid coverage length.");
            writer.Write(scores);
        }
    }
}
