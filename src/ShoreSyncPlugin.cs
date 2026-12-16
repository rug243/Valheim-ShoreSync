using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;
using HarmonyLib;
using UnityEngine;

namespace ShoreSync;

[BepInPlugin(Id, "ShoreSync", "0.3.3")]
[BepInDependency(LivingMapId)]
public sealed class ShoreSyncPlugin : BaseUnityPlugin
{
    private const string Id = "rug243.shoresync";
    private const string LivingMapId = "j1ga.livingmap";
    private const int Side = WorldCache.Side;
    private const int Spacing = 2;
    private const int HalfZone = 32;

    private const int SamplesPerFrame = 40;
    private const int RestoredZonesPerFrame = 4;
    private const double MillisecondsPerFrame = 0.45;
    private const float ScanInterval = 4f;

    private sealed class Zone
    {
        public Heightmap Map;
        public Vector3 Center;
        public float[] Base;
        public float[] Delta;
        public int Cursor;
        public int Mask;
    }

    private readonly TerrainStore<Vector2Int> store = new TerrainStore<Vector2Int>(
        (key, x, z) => new Vector2Int(key.x + x, key.y + z));
    private Dictionary<Vector2Int, float[]> corrections => store.Values;
    private readonly Dictionary<Vector2Int, Zone> loaded = new Dictionary<Vector2Int, Zone>();
    private readonly Queue<Zone> pending = new Queue<Zone>();
    private readonly Queue<Vector2Int> restore = new Queue<Vector2Int>();
    private readonly Stopwatch budget = new Stopwatch();
    private Zone current;
    private BaseUnityPlugin livingMap;
    private MethodInfo storeZone;
    private Harmony harmony;
    private long worldUid;
    private int worldSeed;
    private string cachePath;
    private float nextScan;
    private Vector2Int origin;
    private int radius = -1;
    private bool classic;

    private bool InRange(Vector2Int key) =>
        TerrainRules.InRange(key.x - origin.x, key.y - origin.y, radius, classic);

    private void CheckSamplingArea(float now)
    {
        var reference = ZoneSystem.GetZone(ZNet.instance.GetReferencePosition());
        var distance = ZNet.instance.GetSyncedSimulationDistance();
        var center = new Vector2Int(reference.x, reference.y);
        if (center == origin && radius == distance.NearSimulationDistance && classic == distance.IsClassic) return;
        origin = center;
        radius = distance.NearSimulationDistance;
        classic = distance.IsClassic;
        // Never mix samples from two different sets of active modifiers.
        current = null;
        pending.Clear();
        nextScan = now + ScanInterval;
    }
    private float nextSave;
    private bool dirty;
    private bool submitting;
    private int sessionUpdates;
    private static ShoreSyncPlugin instance;

    private void Awake()
    {
        if (!Config.Bind("Map", "Enabled", true, "Measure nearby terrain for LivingMap. Restart after changing.").Value)
        {
            enabled = false;
            return;
        }
        instance = this;
        if (!Chainloader.PluginInfos.ContainsKey(LivingMapId) ||
            Chainloader.PluginInfos[LivingMapId].Metadata.Version.ToString() != "0.19.2")
        {
            Logger.LogWarning("ShoreSync requires LivingMap 0.19.2.");
            enabled = false;
            return;
        }
        livingMap = Chainloader.PluginInfos[LivingMapId].Instance;
        if (livingMap == null) { enabled = false; Logger.LogWarning("LivingMap unavailable."); return; }
        storeZone = AccessTools.Method(livingMap.GetType(), "StoreHeightZone",
            new[] { typeof(Vector3), typeof(int), typeof(float), typeof(float[]) });
        if (storeZone == null)
        {
            enabled = false;
            Logger.LogWarning("Living Map height integration was not found.");
            return;
        }
        try
        {
            harmony = new Harmony(Id);
            harmony.Patch(storeZone, prefix: new HarmonyMethod(typeof(ShoreSyncPlugin), "PreferMeasuredZone"));
        }
        catch (Exception error)
        {
            enabled = false;
            instance = null;
            harmony?.UnpatchSelf();
            Logger.LogWarning("ShoreSync map integration disabled: " + error.Message);
            return;
        }
        Logger.LogInfo("ShoreSync sampler ready (40 samples or 0.45 ms per frame).");
    }

    private static bool PreferMeasuredZone(Vector3 __0)
    {
        var plugin = instance;
        return plugin == null || plugin.submitting || ZNet.World == null ||
            ZNet.World.m_uid != plugin.worldUid || ZNet.World.m_seed != plugin.worldSeed || !plugin.corrections.ContainsKey(Key(__0));
    }

    private static Vector2Int Key(Vector3 center)
    {
        return new Vector2Int(Mathf.RoundToInt(center.x / 64f), Mathf.RoundToInt(center.z / 64f));
    }

    private void LateUpdate()
    {
        var world = ZNet.World;
        if (world == null || Player.m_localPlayer == null || WorldGenerator.instance == null)
        {
            if (cachePath != null) ResetWorld();
            return;
        }

        try
        {
            if (cachePath == null || worldUid != world.m_uid || worldSeed != world.m_seed) OpenWorld(world);
            float now = Time.unscaledTime;
            if (ZNet.instance == null) return;
            CheckSamplingArea(now);
            if (restore.Count != 0) RestoreCachedZones();
            else if (now >= nextScan && current == null && pending.Count == 0)
            {
                nextScan = now + ScanInterval;
                QueueNearby();
            }
            if (restore.Count == 0) Step();
            if (dirty && now >= nextSave)
            {
                nextSave = now + 15f;
                Save();
            }
        }
        catch (Exception error)
        {
            Logger.LogWarning("Live terrain scan stopped: " + error);
            if (harmony != null) harmony.UnpatchSelf();
            enabled = false;
        }
    }

    private void QueueNearby()
    {
        var player = Player.m_localPlayer.transform.position;
        var seen = new HashSet<Vector2Int>();
        var ordered = new List<Zone>();
        foreach (var map in Heightmap.GetAllHeightmaps())
        {
            if (map == null || map.IsDistantLod) continue;
            Vector3 center = map.transform.position;
            if (Mathf.Abs(center.x - player.x) > 192f || Mathf.Abs(center.z - player.z) > 192f) continue;
            var key = Key(center);
            if (!InRange(key) || !seen.Add(key)) continue;
            Zone zone;
            if (!loaded.TryGetValue(key, out zone) || zone.Map != map)
            {
                zone = new Zone { Map = map, Center = center };
                loaded[key] = zone;
            }
            ordered.Add(zone);
        }
        var old = new List<Vector2Int>(loaded.Keys);
        foreach (var key in old) if (!seen.Contains(key)) loaded.Remove(key);
        ordered.Sort((a, b) => (a.Center - player).sqrMagnitude.CompareTo((b.Center - player).sqrMagnitude));
        foreach (var zone in ordered) pending.Enqueue(zone);
    }

    private void RestoreCachedZones()
    {
        budget.Restart();
        for (int count = 0; count < RestoredZonesPerFrame && restore.Count != 0; count++)
        {
            if (count > 0 && budget.Elapsed.TotalMilliseconds >= MillisecondsPerFrame) break;
            var key = restore.Dequeue();
            Submit(new Vector3(key.x * 64f, 0f, key.y * 64f), corrections[key]);
        }
        if (restore.Count == 0)
            Logger.LogInfo("Restored " + corrections.Count + " cached terrain zones before live sampling.");
    }
    private void Step()
    {
        budget.Restart();
        for (int count = 0; count < SamplesPerFrame && budget.Elapsed.TotalMilliseconds < MillisecondsPerFrame; count++)
        {
            if (current == null)
            {
                if (pending.Count == 0) break;
                current = pending.Dequeue();
                current.Delta = new float[Side * Side];
                current.Cursor = 0;
                current.Mask = Neighbours(Key(current.Center));
            }
            if (current.Map == null || !current.Map.isActiveAndEnabled || current.Map.HaveQueuedRebuild())
            {
                current = null;
                continue;
            }
            if (!Sample(current))
            {
                current = null;
                continue;
            }
            if (current.Cursor == Side * Side)
            {
                Commit(current);
                current = null;
            }
        }
    }

    private static bool Sample(Zone zone)
    {
        int index = zone.Cursor;
        var point = zone.Center + new Vector3(index % Side * Spacing - HalfZone, 0f,
            index / Side * Spacing - HalfZone);
        float height;
        if (!zone.Map.GetWorldHeight(point, out height) || float.IsNaN(height) || float.IsInfinity(height))
            return false;
        if (zone.Base == null)
        {
            zone.Base = new float[Side * Side];
            for (int i = 0; i < zone.Base.Length; i++) zone.Base[i] = float.NaN;
        }
        if (float.IsNaN(zone.Base[index]))
        {
            var generator = WorldGenerator.instance;
            var biome = generator.GetBiome(point.x, point.z, 0.02f, false);
            Color mask;
            zone.Base[index] = generator.GetBiomeHeight(biome, point.x, point.z, out mask, false, true);
        }
        float delta = height - zone.Base[index];
        if (float.IsNaN(delta) || float.IsInfinity(delta)) return false;
        zone.Delta[index] = Mathf.Round(delta * 20f) / 20f;
        zone.Cursor++;
        return true;
    }

    private int Neighbours(Vector2Int key)
    {
        int mask = 0;
        for (int z = -1; z <= 1; z++)
        for (int x = -1; x <= 1; x++)
        {
            if (x == 0 && z == 0) continue;
            var near = new Vector2Int(key.x + x, key.y + z);
            if (loaded.TryGetValue(near, out var zone) && zone.Map != null &&
                zone.Map.isActiveAndEnabled && !zone.Map.HaveQueuedRebuild())
                mask |= Coverage.Bit(x, z);
        }
        return mask;
    }

    private void Publish(Vector2Int key, float[] values) =>
        Submit(new Vector3(key.x * 64f, 0f, key.y * 64f), values);

    private void Commit(Zone zone)
    {
        var key = Key(zone.Center);
        if (zone.Mask != Neighbours(key)) return;
        if (!store.Merge(key, zone.Delta, Coverage.Scores(zone.Mask), Publish)) return;
        dirty = true;
        sessionUpdates++;
        if (sessionUpdates == 1 || sessionUpdates % 20 == 0)
            Logger.LogInfo("Measured terrain updates this session: " + sessionUpdates + "; cached zones: " + corrections.Count);
    }

    private void Submit(Vector3 center, float[] delta)
    {
        submitting = true;
        try { storeZone.Invoke(livingMap, new object[] { center, Side, (float)Spacing, delta }); }
        finally { submitting = false; }
    }

    private void OpenWorld(World world)
    {
        ResetWorld();
        worldUid = world.m_uid;
        worldSeed = world.m_seed;
        cachePath = Path.Combine(Paths.ConfigPath, "ShoreSync",
            worldUid.ToString() + "-" + world.m_seed.ToString() + ".bin.gz");
        nextSave = Time.unscaledTime + 15f;
        var legacy = cachePath;
        cachePath = legacy.Substring(0, legacy.Length - ".bin.gz".Length) + ".v2.bin.gz";
        var input = File.Exists(cachePath) ? cachePath : legacy;
        if (!File.Exists(input)) return;
        try
        {
            using (var file = File.OpenRead(input))
                WorldCache.Read(file, (x, z, values, scores) =>
                {
                    var key = new Vector2Int(x,z);
                    if (corrections.ContainsKey(key)) throw new InvalidDataException("Duplicate zone.");
                    store.Merge(key, values, scores, (k,v) => { }, true);
                });
            dirty = input == legacy;
            var position = Player.m_localPlayer.transform.position;
            var cached = new List<Vector2Int>(corrections.Keys);
            cached.Sort((a, b) =>
            {
                float aDistance = (new Vector2(a.x * 64f, a.y * 64f) - new Vector2(position.x, position.z)).sqrMagnitude;
                float bDistance = (new Vector2(b.x * 64f, b.y * 64f) - new Vector2(position.x, position.z)).sqrMagnitude;
                return aDistance.CompareTo(bDistance);
            });
            foreach (var key in cached) restore.Enqueue(key);
            Logger.LogInfo("Loaded " + corrections.Count + " previously measured terrain zones.");
        }
        catch (Exception error)
        {
            store.Clear();
            restore.Clear();
            Logger.LogWarning("Ignored unreadable terrain cache: " + error.Message);
        }
    }

    private void Save()
    {
        if (!dirty || string.IsNullOrEmpty(cachePath)) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(cachePath));
            string staging = cachePath + ".tmp";
            using (var file = File.Create(staging))
                WorldCache.Write(file, corrections, key => key.x, key => key.y, store.Quality);
            if (File.Exists(cachePath)) File.Replace(staging, cachePath, null);
            else File.Move(staging, cachePath);
            dirty = false;
        }
        catch (Exception error) { Logger.LogWarning("Could not save terrain cache: " + error.Message); }
    }

    private void ResetWorld()
    {
        Save();
        worldUid = 0;
        cachePath = null;
        dirty = false;
        store.Clear();
        loaded.Clear();
        pending.Clear();
        restore.Clear();
        current = null;
        radius = -1;
        nextScan = 0f;
        sessionUpdates = 0;
    }

    private void OnDestroy()
    {
        Save();
        if (harmony != null) harmony.UnpatchSelf();
        instance = null;
    }
}
