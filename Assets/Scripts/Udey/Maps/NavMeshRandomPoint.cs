using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Picks a uniformly random point on the baked NavMesh.
///
/// It walks the NavMesh triangulation and picks a triangle weighted by area, rather than
/// throwing darts at a bounding box and hoping. Rejection sampling a box falls apart on
/// the shapes that matter here — a corridor map is mostly empty space, so most darts miss
/// and the few that land cluster in whichever room happens to be widest.
///
/// Call Invalidate() after rebuilding the NavMesh or it will keep using the old arena.
/// </summary>
public static class NavMeshRandomPoint
{
    private static NavMeshTriangulation triangulation;
    private static float[] cumulativeArea;
    private static float totalArea;
    private static bool cached;

    /// <summary>Call after NavMeshSurface.BuildNavMesh(), before asking for points.</summary>
    public static void Invalidate()
    {
        cached = false;
        cumulativeArea = null;
        totalArea = 0f;
    }

    /// <summary>A random point lying on the NavMesh. False if nothing is baked.</summary>
    public static bool TryGet(out Vector3 result)
    {
        result = Vector3.zero;
        if (!EnsureCache()) return false;

        int triangle = PickTriangleByArea();
        if (triangle < 0) return false;

        Vector3 a = triangulation.vertices[triangulation.indices[triangle * 3]];
        Vector3 b = triangulation.vertices[triangulation.indices[triangle * 3 + 1]];
        Vector3 c = triangulation.vertices[triangulation.indices[triangle * 3 + 2]];

        // Uniform barycentric sample. Folding u + v > 1 back across the diagonal keeps
        // the distribution even instead of bunching toward one corner.
        float u = Random.value;
        float v = Random.value;
        if (u + v > 1f)
        {
            u = 1f - u;
            v = 1f - v;
        }

        Vector3 point = a + u * (b - a) + v * (c - a);

        // Snap it properly onto the surface so the player isn't left a few cm inside geometry.
        if (NavMesh.SamplePosition(point, out NavMeshHit hit, 2f, NavMesh.AllAreas))
        {
            result = hit.position;
            return true;
        }

        result = point;
        return true;
    }

    /// <summary>
    /// A random point at least <paramref name="minDistance"/> from <paramref name="from"/>.
    /// Falls back to any point rather than failing, because a map too small to satisfy the
    /// distance should still spawn the player somewhere.
    /// </summary>
    public static bool TryGetFarFrom(Vector3 from, float minDistance, out Vector3 result, int attempts = 24)
    {
        result = Vector3.zero;
        if (!EnsureCache()) return false;

        float minSqr = minDistance * minDistance;
        Vector3 best = Vector3.zero;
        float bestSqr = -1f;
        bool any = false;

        for (int i = 0; i < attempts; i++)
        {
            if (!TryGet(out Vector3 candidate)) continue;
            any = true;

            Vector3 delta = candidate - from;
            delta.y = 0f;
            float sqr = delta.sqrMagnitude;

            if (sqr >= minSqr)
            {
                result = candidate;
                return true;
            }

            if (sqr > bestSqr)
            {
                bestSqr = sqr;
                best = candidate;
            }
        }

        // Nothing far enough — hand back the furthest we saw.
        result = best;
        return any;
    }

    // ---------------------------------------------------------------- internals

    private static bool EnsureCache()
    {
        if (cached && cumulativeArea != null) return totalArea > 0f;

        triangulation = NavMesh.CalculateTriangulation();
        cached = true;

        int triangleCount = triangulation.indices.Length / 3;
        if (triangleCount <= 0)
        {
            cumulativeArea = null;
            totalArea = 0f;
            return false;
        }

        cumulativeArea = new float[triangleCount];
        totalArea = 0f;

        for (int i = 0; i < triangleCount; i++)
        {
            Vector3 a = triangulation.vertices[triangulation.indices[i * 3]];
            Vector3 b = triangulation.vertices[triangulation.indices[i * 3 + 1]];
            Vector3 c = triangulation.vertices[triangulation.indices[i * 3 + 2]];

            totalArea += Vector3.Cross(b - a, c - a).magnitude * 0.5f;
            cumulativeArea[i] = totalArea;
        }

        return totalArea > 0f;
    }

    private static int PickTriangleByArea()
    {
        if (cumulativeArea == null || totalArea <= 0f) return -1;

        float roll = Random.value * totalArea;

        // Binary search the running total.
        int low = 0;
        int high = cumulativeArea.Length - 1;

        while (low < high)
        {
            int mid = (low + high) / 2;
            if (cumulativeArea[mid] < roll) low = mid + 1;
            else high = mid;
        }

        return low;
    }
}
