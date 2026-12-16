using System;
using System.Collections.Generic;

namespace ShoreSync;

// Each grid is 64 m wide and adjacent grids share their outermost row/column.
// A score of zero means a pre-0.3.2 measurement of unknown quality.
internal static class Coverage
{
    internal const int Side = WorldCache.Side, Last = Side - 1, Count = Side * Side;
    internal const byte Full = 241;
    private static readonly Dictionary<int, byte[]> tables = new Dictionary<int, byte[]>();

    private static readonly byte[] Rank = { 0,1,2,5,3,6,7,11,4,8,9,12,10,13,14,15 };

    internal static int Bit(int x, int z) => 1 << (x + 1 + 3 * (z + 1));

    // Called on the main thread. At most 256 distinct neighbourhoods.
    internal static byte[] Scores(int mask)
    {
        mask &= 511 ^ Bit(0,0);
        if (tables.TryGetValue(mask, out var table)) return table;
        table = new byte[Count];
        for (int i = 0; i < Count; i++)
        {
            int best = 32 * 32;
            for (int z = -1; z <= 1; z++)
            for (int x = -1; x <= 1; x++)
            {
                if ((x == 0 && z == 0) || (mask & Bit(x,z)) != 0) continue;
                int dx = Math.Max(0, Math.Abs(i % Side * 2 - 32 - x * 64) - 32);
                int dz = Math.Max(0, Math.Abs(i / Side * 2 - 32 - z * 64) - 32);
                best = Math.Min(best, dx * dx + dz * dz);
            }
            if (best >= 32 * 32) { table[i] = Full; continue; }

            // At most four tiles intersect a 32 m neighbourhood. Use their
            // absolute SW/SE/NW/NE order so both owners of a seam agree.
            // Rank nearest missing terrain in 2 m bands, then favour more
            // loaded quadrants. A stable mask breaks otherwise equal ties
            // without consulting height, player direction or visit order.
            int west = i % Side < 16 ? -1 : 0;
            int south = i / Side < 16 ? -1 : 0;
            int quadrants = 0;
            for (int j = 0; j < 4; j++)
                if (((mask | Bit(0,0)) & Bit(west + j % 2, south + j / 2)) != 0)
                    quadrants |= 1 << j;
            table[i] = (byte)(15 * (int)(Math.Sqrt(best) / 2) + Rank[quadrants]);
        }
        tables.Add(mask, table);
        return table;
    }
}

internal sealed class TerrainStore<T> where T : struct
{
    internal readonly Dictionary<T,float[]> Values = new Dictionary<T,float[]>();
    internal readonly Dictionary<T,byte[]> Quality = new Dictionary<T,byte[]>();
    private readonly Func<T,int,int,T> offset;

    internal TerrainStore(Func<T,int,int,T> offset) { this.offset = offset; }
    internal void Clear() { Values.Clear(); Quality.Clear(); }

    // Only replace arrays, never mutate an array already submitted to a map worker.
    // Each boundary point has up to three other owners. Resolve them before publish.
    internal bool Merge(T key, float[] sample, byte[] quality, Action<T,float[]> publish, bool importing = false)
    {
        const int side = Coverage.Side, end = Coverage.Last;
        bool exists = Values.TryGetValue(key, out var old);
        if (!exists && Values.Count >= WorldCache.MaxZones) return false;
        var scores = (byte[])quality.Clone();
        if (exists)
        {
            var previous = Quality[key];
            for (int i = 0; i < sample.Length; i++)
            {
                if (scores[i] > previous[i] || scores[i] == Coverage.Full) continue;
                scores[i] = previous[i];
                sample[i] = old[i];
            }
        }
        // First take stronger (or equally provisional) measurements from neighbours.
        // On the second pass propagate the winner, including diagonal corners.
        bool dirty = false;
        for (int pass = 0; pass < 2; pass++)
        for (int dz = -1; dz <= 1; dz++)
        for (int dx = -1; dx <= 1; dx++)
        {
            if (dx == 0 && dz == 0) continue;
            var other = offset(key, dx, dz);
            if (!Values.TryGetValue(other, out var adjacent)) continue;
            var adjacentScores = Quality[other];
            float[] copy = null;
            for (int z = dz > 0 ? end : 0; z <= (dz < 0 ? 0 : end); z++)
            for (int x = dx > 0 ? end : 0; x <= (dx < 0 ? 0 : end); x++)
            {
                int i = x + side * z, j = i - end * (dx + side * dz);
                if (pass == 0)
                {
                    if (adjacentScores[j] > scores[i] ||
                        (adjacentScores[j] == scores[i] && (scores[i] < Coverage.Full || importing)))
                    {
                        sample[i] = adjacent[j];
                        scores[i] = adjacentScores[j];
                    }
                }
                else
                {
                    if (adjacentScores[j] != scores[i]) { adjacentScores[j] = scores[i]; dirty = true; }
                    if (adjacent[j] == sample[i]) continue;
                    if (copy == null) copy = (float[])adjacent.Clone();
                    copy[j] = sample[i];
                }
            }
            if (copy != null)
            {
                Values[other] = copy;
                publish(other, copy);
                dirty = true;
            }
        }
        var action = TerrainRules.Compare(sample, old, Values.Count);
        if (action == ZoneAction.Remove && !importing)
        {
            Values.Remove(key);
            Quality.Remove(key);
            publish(key, null);
            return true;
        }
        if (!exists && action == ZoneAction.Ignore && !importing) return dirty;
        bool changed = !exists;
        for (int i = 0; exists && i < sample.Length; i++)
        {
            if (scores[i] != Quality[key][i]) dirty = true;
            if (old[i] != sample[i]) changed = true;
        }
        if (changed || dirty) Quality[key] = scores;
        if (changed) { Values[key] = sample; publish(key, sample); }
        return changed || dirty;
    }
}
