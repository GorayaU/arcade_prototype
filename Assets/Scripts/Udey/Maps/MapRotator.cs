using System;
using System.Collections;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Events;
using Unity.AI.Navigation;

/// <summary>
/// Rotates the arena every few waves: picks a new map from the pool, swaps the geometry,
/// rebuilds the NavMesh over it, and drops the player somewhere random on the new layout.
///
/// Put it on the GameManager next to WaveManager, and give it a Map Root — an empty
/// GameObject with a NavMeshSurface set to collect Children. Map prefabs are instantiated
/// under that root, so one surface serves every arena and nothing else in the scene is
/// disturbed. The player, HUD, wave manager and score all survive the swap untouched.
///
/// The swap happens between waves: it raises WaveManager.HoldBetweenWaves so the next
/// wave cannot start while the floor is missing.
/// </summary>
[DefaultExecutionOrder(-50)]
public class MapRotator : MonoBehaviour
{
    [Header("Maps")]
    [SerializeField] private MapPool pool;

    [Tooltip("Empty GameObject with a NavMeshSurface, Collect Objects = Children. " +
             "Map prefabs are spawned as its children.")]
    [SerializeField] private Transform mapRoot;

    [Tooltip("The surface rebuilt after each swap. Found on Map Root if left empty.")]
    [SerializeField] private NavMeshSurface navMeshSurface;

    [Header("When to rotate")]
    [Tooltip("Swap the arena after this many waves. 3 means after waves 3, 6, 9…")]
    [Min(1)][SerializeField] private int wavesPerMap = 3;

    [Tooltip("Load a map from the pool when the scene starts. Turn off if you have a map " +
             "placed in the scene by hand and only want it to rotate later.")]
    [SerializeField] private bool loadMapOnStart = true;

    [Header("Timing")]
    [Tooltip("Seconds held before the old map is torn down — room for a fade-out.")]
    [Min(0f)][SerializeField] private float fadeOutTime = 0.75f;

    [Tooltip("Seconds held after the player lands, before waves resume.")]
    [Min(0f)][SerializeField] private float fadeInTime = 0.5f;

    [Header("Cleanup")]
    [Tooltip("Destroy ammo pickups left on the floor. Off means free ammo carried between " +
             "arenas, which quietly undoes the drop economy.")]
    [SerializeField] private bool clearPickupsOnSwap = true;

    [Header("Player placement")]
    [Tooltip("Rotate the player to face the middle of the new arena instead of keeping " +
             "the spawn point's rotation.")]
    [SerializeField] private bool faceArenaCentre = true;

    [Header("Hooks")]
    [Tooltip("Fires before the old map is destroyed. Hook a screen fade here.")]
    public UnityEvent onSwapStarted;

    [Tooltip("Fires once the player is standing on the new map.")]
    public UnityEvent onSwapFinished;

    /// <summary>(display name of the map just loaded)</summary>
    public event Action<string> OnMapLoaded;

    public string CurrentMapName { get; private set; } = "";
    public bool IsSwapping { get; private set; }

    private WaveManager waveManager;
    private GameObject currentInstance;
    private GameObject currentPrefab;

    private void Awake()
    {
        if (mapRoot == null)
        {
            Debug.LogError("[MapRotator] No Map Root assigned. Make an empty GameObject with " +
                           "a NavMeshSurface on it and drag it in.", this);
            enabled = false;
            return;
        }

        if (navMeshSurface == null) navMeshSurface = mapRoot.GetComponent<NavMeshSurface>();

        if (navMeshSurface == null)
        {
            Debug.LogError("[MapRotator] Map Root has no NavMeshSurface. Add one and set " +
                           "Collect Objects to Children.", this);
            enabled = false;
            return;
        }

        if (pool == null || !pool.HasAnyUsable)
        {
            Debug.LogError("[MapRotator] Map Pool is missing or has no usable entries.", this);
            enabled = false;
        }
    }

    private void Start()
    {
        waveManager = FindFirstObjectByType<WaveManager>();

        if (waveManager != null) waveManager.OnWaveCleared += HandleWaveCleared;
        else Debug.LogWarning("[MapRotator] No WaveManager found — maps will never rotate.", this);

        if (loadMapOnStart) SwapNow();
    }

    private void OnDestroy()
    {
        if (waveManager != null) waveManager.OnWaveCleared -= HandleWaveCleared;
    }

    // ---------------------------------------------------------------- triggering

    private void HandleWaveCleared(int waveNumber)
    {
        if (wavesPerMap <= 0 || waveNumber % wavesPerMap != 0) return;
        SwapNow();
    }

    /// <summary>Forces a swap right now. Safe to call from a button while testing.</summary>
    public void SwapNow()
    {
        if (IsSwapping) return;
        StartCoroutine(SwapRoutine());
    }

    private IEnumerator SwapRoutine()
    {
        IsSwapping = true;

        // Stop the wave loop rolling into the next wave while there is no floor.
        if (waveManager != null) waveManager.HoldBetweenWaves = true;

        onSwapStarted?.Invoke();

        if (fadeOutTime > 0f) yield return new WaitForSeconds(fadeOutTime);

        MapPool.Entry entry = pool.Pick(currentPrefab);
        if (entry == null)
        {
            Debug.LogError("[MapRotator] Pool returned nothing. Check that at least one " +
                           "entry has a prefab and a weight above zero.", this);
            Release();
            yield break;
        }

        TearDownCurrentMap();

        currentInstance = Instantiate(entry.prefab, mapRoot);
        currentInstance.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        currentPrefab = entry.prefab;
        CurrentMapName = string.IsNullOrWhiteSpace(entry.displayName) ? entry.prefab.name : entry.displayName;

        // One frame so the instance's own Awake/Start and any ProBuilder rebuild finish
        // before the surface is measured.
        yield return null;

        navMeshSurface.BuildNavMesh();
        NavMeshRandomPoint.Invalidate();

        if (entry.overrideSpawnDistances && waveManager != null)
        {
            waveManager.SetSpawnDistances(entry.minSpawnDistance, entry.maxSpawnDistance);
        }

        PlacePlayer();

        OnMapLoaded?.Invoke(CurrentMapName);
        onSwapFinished?.Invoke();

        if (fadeInTime > 0f) yield return new WaitForSeconds(fadeInTime);

        Release();
    }

    private void Release()
    {
        if (waveManager != null) waveManager.HoldBetweenWaves = false;
        IsSwapping = false;
    }

    // ---------------------------------------------------------------- teardown

    private void TearDownCurrentMap()
    {
        if (clearPickupsOnSwap)
        {
            foreach (AmmoPickup pickup in FindObjectsByType<AmmoPickup>(FindObjectsSortMode.None))
            {
                if (pickup != null) Destroy(pickup.gameObject);
            }
        }

        // Destroy every child rather than just our own instance, so a map placed in the
        // scene by hand is cleaned up on the first swap too.
        for (int i = mapRoot.childCount - 1; i >= 0; i--)
        {
            Destroy(mapRoot.GetChild(i).gameObject);
        }

        currentInstance = null;

        // Destroy is deferred to end of frame, so clear the old NavMesh explicitly or the
        // rebuild can pick up geometry that is on its way out.
        navMeshSurface.RemoveData();
    }

    // ---------------------------------------------------------------- player placement

    private void PlacePlayer()
    {
        PlayerRig player = PlayerRig.Instance;
        if (player == null)
        {
            Debug.LogWarning("[MapRotator] No PlayerRig in the scene — nothing to move.", this);
            return;
        }

        if (!TryGetSpawn(out Vector3 position, out Quaternion rotation))
        {
            Debug.LogError($"[MapRotator] Couldn't find anywhere to put the player on " +
                           $"'{CurrentMapName}'. Does the prefab's geometry have colliders, and " +
                           "is it on a layer the NavMeshSurface includes?", this);
            return;
        }

        MovePlayer(player.transform, position, rotation);
    }

    private bool TryGetSpawn(out Vector3 position, out Quaternion rotation)
    {
        position = Vector3.zero;
        rotation = Quaternion.identity;

        // Hand-placed points win when the prefab has them.
        if (currentInstance != null)
        {
            MapSpawnPoint[] points = currentInstance.GetComponentsInChildren<MapSpawnPoint>();
            int usable = 0;
            for (int i = 0; i < points.Length; i++) if (points[i].IsActive) usable++;

            if (usable > 0)
            {
                int target = UnityEngine.Random.Range(0, usable);
                for (int i = 0; i < points.Length; i++)
                {
                    if (!points[i].IsActive) continue;
                    if (target-- > 0) continue;

                    MapSpawnPoint chosen = points[i];
                    rotation = chosen.transform.rotation;

                    if (NavMesh.SamplePosition(chosen.transform.position, out NavMeshHit hit,
                                               chosen.SampleRadius, NavMesh.AllAreas))
                    {
                        position = hit.position;
                        return true;
                    }

                    // Marker is off the mesh — fall through to a random point rather than
                    // dropping the player into the void.
                    Debug.LogWarning($"[MapRotator] Spawn point '{chosen.name}' is not within " +
                                     $"{chosen.SampleRadius}m of the NavMesh. Using a random point.", chosen);
                    break;
                }
            }
        }

        if (!NavMeshRandomPoint.TryGet(out position)) return false;

        if (faceArenaCentre)
        {
            Vector3 toCentre = mapRoot.position - position;
            toCentre.y = 0f;
            if (toCentre.sqrMagnitude > 0.01f) rotation = Quaternion.LookRotation(toCentre.normalized, Vector3.up);
        }

        return true;
    }

    /// <summary>
    /// A CharacterController overwrites transform changes made while it is enabled, so it
    /// has to be switched off around the teleport or the player snaps back.
    /// </summary>
    private void MovePlayer(Transform player, Vector3 position, Quaternion rotation)
    {
        CharacterController controller = player.GetComponent<CharacterController>();
        bool wasEnabled = controller != null && controller.enabled;

        if (wasEnabled) controller.enabled = false;

        // Lift slightly so the capsule is not half-sunk into the floor on arrival.
        player.SetPositionAndRotation(position + Vector3.up * 0.1f, rotation);

        if (wasEnabled) controller.enabled = true;
    }

#if UNITY_EDITOR
    [ContextMenu("Swap Map Now")]
    private void EditorSwap()
    {
        if (Application.isPlaying) SwapNow();
        else Debug.Log("[MapRotator] Only works in play mode.");
    }
#endif
}
