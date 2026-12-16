using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using BepInEx;
using HarmonyLib;
using UnityEngine;

namespace ShoreSync;

[BepInPlugin(Id, "ShoreSync Water", "0.3.3")]
public sealed class WaterRefresh : BaseUnityPlugin
{
    private const string Id = "rug243.shoresync.water";
    private static WaterRefresh active;
    private readonly Dictionary<Heightmap, List<WaterVolume>> byTerrain =
        new Dictionary<Heightmap, List<WaterVolume>>();
    private readonly ConditionalWeakTable<WaterVolume, object> started =
        new ConditionalWeakTable<WaterVolume, object>();
    private static readonly object StartedMarker = new object();

    private Harmony harmony;
    private FieldInfo terrainOf;
    private FieldInfo depthsOf;
    private FieldInfo uniformOf;
    private FieldInfo forcedOf;
    private FieldInfo surfaceOf;
    private MethodInfo detect;
    private MethodInfo material;
    private int reports;

    private void Awake()
    {
        if (!Config.Bind("Water", "Enabled", true,
            "Refresh physical and rendered water depths after terrain rebuilds.").Value)
            return;

        try
        {
            terrainOf = AccessTools.Field(typeof(WaterVolume), "m_heightmap");
            depthsOf = AccessTools.Field(typeof(WaterVolume), "m_normalizedDepth");
            uniformOf = AccessTools.Field(typeof(WaterVolume), "m_oneDepth");
            forcedOf = AccessTools.Field(typeof(WaterVolume), "m_forceDepth");
            surfaceOf = AccessTools.Field(typeof(WaterVolume), "m_waterSurface");
            detect = AccessTools.Method(typeof(WaterVolume), "DetectWaterDepth");
            material = AccessTools.Method(typeof(WaterVolume), "SetupMaterial");
            if (detect == null || material == null || terrainOf == null || depthsOf == null || uniformOf == null || forcedOf == null || surfaceOf == null)
                throw new MissingMethodException("Valheim water depth methods");
            harmony = new Harmony(Id);
            Hook(typeof(WaterVolume), "Start", "WaterStarted");
            Hook(typeof(WaterVolume), "OnEnable", "WaterEnabled");
            Hook(typeof(WaterVolume), "OnDisable", "WaterDisabled");
            Hook(typeof(Heightmap), "UpdateCornerDepths", "CornersRebuilt");
            active = this;
            Logger.LogInfo("ShoreSync water refresh ready. Updates are event-driven.");
        }
        catch (Exception error)
        {
            active = null;
            if (harmony != null) harmony.UnpatchSelf();
            Logger.LogWarning("ShoreSync water refresh could not start: " + error);
        }
    }

    private void Hook(Type type, string original, string patch)
    {
        var target = AccessTools.Method(type, original);
        if (target == null) throw new MissingMethodException(type.Name, original);
        harmony.Patch(target, postfix: new HarmonyMethod(typeof(WaterRefresh), patch));
    }

    private static void WaterStarted(WaterVolume __instance)
    {
        var plugin = active;
        if (plugin == null) return;
        plugin.started.GetValue(__instance, _ => StartedMarker);
        plugin.Register(__instance);
    }

    private static void WaterEnabled(WaterVolume __instance)
    {
        var plugin = active;
        object marker;
        if (plugin == null || !plugin.started.TryGetValue(__instance, out marker)) return;
        var terrain = plugin.Register(__instance);
        if (terrain != null) plugin.RefreshTerrain(terrain);
    }

    private static void WaterDisabled(WaterVolume __instance)
    {
        var plugin = active;
        if (plugin == null) return;
        var terrain = plugin.terrainOf.GetValue(__instance) as Heightmap;
        List<WaterVolume> volumes;
        if (ReferenceEquals(terrain, null) || !plugin.byTerrain.TryGetValue(terrain, out volumes)) return;
        volumes.Remove(__instance);
        if (volumes.Count == 0) plugin.byTerrain.Remove(terrain);
    }

    private Heightmap Register(WaterVolume water)
    {
        var terrain = terrainOf.GetValue(water) as Heightmap;
        if (terrain == null || (float)forcedOf.GetValue(water) >= 0f || (MeshRenderer)surfaceOf.GetValue(water) == null) return null;
        List<WaterVolume> volumes;
        if (!byTerrain.TryGetValue(terrain, out volumes))
        {
            volumes = new List<WaterVolume>(1);
            byTerrain.Add(terrain, volumes);
        }
        if (!volumes.Contains(water)) volumes.Add(water);
        return terrain;
    }

    private static void CornersRebuilt(Heightmap __instance)
    {
        if (active != null) active.RefreshTerrain(__instance);
    }

    private void RefreshTerrain(Heightmap terrain)
    {
        List<WaterVolume> volumes;
        if (!byTerrain.TryGetValue(terrain, out volumes)) return;
        var source = terrain.GetOceanDepth();
        try
        {
            foreach (var water in volumes)
            {
                if (water == null || !water.isActiveAndEnabled || (float)forcedOf.GetValue(water) >= 0f) continue;
                var cached = (float[])depthsOf.GetValue(water);
                if (!TerrainRules.DepthChanged(source, cached)) continue;
                string before = reports < 12 ? Format(cached) : null;
                uniformOf.SetValue(water, -1f);
                detect.Invoke(water, null);
                material.Invoke(water, null);
                if (before != null)
                {
                    reports++;
                    Logger.LogInfo(string.Format(CultureInfo.InvariantCulture,
                        "Refreshed water at {0}: {1} -> {2}", water.transform.position, before, Format(cached)));
                }
            }
        }
        catch (Exception error)
        {
            active = null;
            byTerrain.Clear();
            Logger.LogWarning("ShoreSync water refresh stopped: " + error);
        }
    }

    private static string Format(float[] values)
    {
        return string.Format(CultureInfo.InvariantCulture, "{0:F4}|{1:F4}|{2:F4}|{3:F4}",
            values[0], values[1], values[2], values[3]);
    }

    private void OnDestroy()
    {
        if (active == this) active = null;
        if (harmony != null) harmony.UnpatchSelf();
        byTerrain.Clear();
    }
}
