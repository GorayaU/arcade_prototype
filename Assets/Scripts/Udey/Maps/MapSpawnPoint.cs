using UnityEngine;

/// <summary>
/// Drop empty GameObjects with this component inside a map prefab to mark where the
/// player may appear. MapRotator picks one at random.
///
/// Optional — with none in the prefab, MapRotator falls back to a random point on the
/// baked NavMesh. Placing a handful by hand is still better: a random NavMesh point can
/// put the player halfway up a staircase or wedged in a corridor, whereas you can put
/// these somewhere that reads as a starting position.
/// </summary>
public class MapSpawnPoint : MonoBehaviour
{
    [Tooltip("Turn off to keep the point in the prefab without it being chosen.")]
    [SerializeField] private bool active = true;

    [Tooltip("The player is dropped onto the NavMesh within this radius of the point, so a " +
             "marker left slightly above or inside the floor still works.")]
    [Min(0.5f)][SerializeField] private float sampleRadius = 3f;

    public bool IsActive => active;
    public float SampleRadius => sampleRadius;

#if UNITY_EDITOR
    private void OnDrawGizmos()
    {
        Gizmos.color = active ? new Color(0.3f, 1f, 0.5f, 0.9f) : new Color(0.5f, 0.5f, 0.5f, 0.5f);
        Gizmos.DrawWireSphere(transform.position + Vector3.up * 0.9f, 0.4f);
        Gizmos.DrawLine(transform.position, transform.position + Vector3.up * 1.8f);
        Gizmos.DrawRay(transform.position + Vector3.up * 0.9f, transform.forward * 1.5f);
    }
#endif
}
