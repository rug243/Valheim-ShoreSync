using System;

namespace ShoreSync;

internal enum ZoneAction { Ignore, Store, Remove }

internal static class TerrainRules
{
    // Match Valheim 1.0.32 near zones. Outgoing heightmaps can outlive
    // the modifiers that made the last complete measurement authoritative.
    internal static bool InRange(int dx, int dz, int radius, bool classic)
    {
        if (radius < 0 || Math.Abs(dx) > radius || Math.Abs(dz) > radius) return false;
        if (classic) return true;
        double limit = radius + 0.5;
        return (double)dx * dx + (double)dz * dz < limit * limit;
    }

    internal static ZoneAction Compare(float[] values, float[] old, int count)
    {
        bool differs = false, changed = false;
        for (int i = 0; i < values.Length; i++)
        {
            if (Math.Abs(values[i]) >= 0.15f) differs = true;
            if (old != null && Math.Abs(values[i] - old[i]) >= 0.10f) changed = true;
        }
        if (!differs) return old == null ? ZoneAction.Ignore : ZoneAction.Remove;
        if (old == null ? count >= WorldCache.MaxZones : !changed) return ZoneAction.Ignore;
        return ZoneAction.Store;
    }

    internal static bool DepthChanged(float[] source, float[] cached)
    {
        if (source == null || cached == null || source.Length < 4 || cached.Length < 4) return false;
        bool changed = false;
        for (int i = 0; i < 4; i++)
        {
            if (float.IsNaN(source[i]) || float.IsInfinity(source[i]) ||
                float.IsNaN(cached[i]) || float.IsInfinity(cached[i])) return false;
            float depth = Math.Max(0f, Math.Min(1f, source[i] / 10f));
            if (Math.Abs(depth - cached[i]) > 0.00001f) changed = true;
        }
        return changed;
    }
}
