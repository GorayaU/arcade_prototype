using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The set of arenas the run can rotate through. Create via Assets > Create > Game > Map Pool.
///
/// Each entry is a PREFAB, not a scene. Scenes can't be swapped under a running game without
/// tearing down the player, the wave manager and the HUD with them, so the greybox layouts
/// get turned into prefabs and instantiated under one persistent root instead.
/// </summary>
[CreateAssetMenu(fileName = "MapPool", menuName = "Game/Map Pool")]
public class MapPool : ScriptableObject
{
    [Serializable]
    public class Entry
    {
        [Tooltip("The arena prefab: geometry and colliders only. No camera, no directional " +
                 "light, no player — those live in the gameplay scene and must not be duplicated.")]
        public GameObject prefab;

        [Tooltip("Shown on the 'now entering' banner, if you have one.")]
        public string displayName = "Arena";

        [Tooltip("Relative chance of being picked. 0 disables the map without deleting it.")]
        [Min(0f)] public float weight = 1f;

        [Header("Spawn ring override")]
        [Tooltip("Tick if this arena is a different size to the default and needs its own " +
                 "enemy spawn distances. The defaults suit a very large arena.")]
        public bool overrideSpawnDistances = false;

        [Min(1f)] public float minSpawnDistance = 12f;
        [Min(2f)] public float maxSpawnDistance = 30f;
    }

    public List<Entry> maps = new List<Entry>();

    [Tooltip("Never pick the arena that is already loaded, unless it's the only one with weight.")]
    public bool avoidImmediateRepeat = true;

    public bool HasAnyUsable
    {
        get
        {
            for (int i = 0; i < maps.Count; i++)
            {
                if (maps[i] != null && maps[i].prefab != null && maps[i].weight > 0f) return true;
            }
            return false;
        }
    }

    /// <summary>
    /// Weighted random pick. Pass the prefab currently loaded to avoid repeating it;
    /// if that leaves nothing to choose from, the exclusion is ignored rather than
    /// returning null and stalling the run.
    /// </summary>
    public Entry Pick(GameObject currentlyLoaded)
    {
        Entry picked = PickFrom(currentlyLoaded);
        if (picked != null) return picked;

        // Only one usable map, or every other one is weight 0 — repeat rather than stall.
        return PickFrom(null);
    }

    private Entry PickFrom(GameObject exclude)
    {
        float total = 0f;

        for (int i = 0; i < maps.Count; i++)
        {
            Entry e = maps[i];
            if (!IsUsable(e)) continue;
            if (avoidImmediateRepeat && exclude != null && e.prefab == exclude) continue;
            total += e.weight;
        }

        if (total <= 0f) return null;

        float roll = UnityEngine.Random.value * total;

        for (int i = 0; i < maps.Count; i++)
        {
            Entry e = maps[i];
            if (!IsUsable(e)) continue;
            if (avoidImmediateRepeat && exclude != null && e.prefab == exclude) continue;

            roll -= e.weight;
            if (roll <= 0f) return e;
        }

        // Floating point landed past the end — hand back the last usable entry.
        for (int i = maps.Count - 1; i >= 0; i--)
        {
            Entry e = maps[i];
            if (IsUsable(e) && !(avoidImmediateRepeat && exclude != null && e.prefab == exclude)) return e;
        }

        return null;
    }

    private static bool IsUsable(Entry e) => e != null && e.prefab != null && e.weight > 0f;
}
