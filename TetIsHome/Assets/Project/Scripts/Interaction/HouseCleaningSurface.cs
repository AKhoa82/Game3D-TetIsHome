using UnityEngine;

/// <summary>Resolves stains currently on this table, including stains moved from another support.</summary>
[DisallowMultipleComponent]
public sealed class HouseCleaningSurface : MonoBehaviour
{
    [SerializeField] HouseCleaningSpot spot;
    HouseCleaningSpot[] candidates;
    Collider support;
    public HouseCleaningSpot Spot => spot;

    public bool Supports(HouseCleaningSpot candidate)
    {
        if (!isActiveAndEnabled || candidate == null || candidate.gameObject.scene != gameObject.scene ||
            !candidate.TryGetVisualBounds(out var stain)) return false;
        if (support == null) support = GetComponent<Collider>();
        if (support == null || !support.enabled || support.isTrigger) return false;
        var bounds = support.bounds; var center = stain.center;
        return center.x >= bounds.min.x - .08f && center.x <= bounds.max.x + .08f &&
            center.z >= bounds.min.z - .08f && center.z <= bounds.max.z + .08f &&
            center.y >= bounds.min.y - .1f && center.y <= bounds.max.y + .3f;
    }
    public bool TryResolve(Ray ray, out Vector3 point)
        => TryResolve(ray, out _, out point);

    public bool TryResolve(Ray ray, out HouseCleaningSpot resolved, out Vector3 point)
    {
        resolved = null; point = default; float nearest = float.PositiveInfinity;
        if (candidates == null) candidates = FindObjectsByType<HouseCleaningSpot>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        // Keep the serialized target for compatibility, but reject stale bindings after a stain moves.
        Consider(spot, ray, ref resolved, ref point, ref nearest);
        foreach (var candidate in candidates)
            if (candidate != spot && candidate != null && QuestManager.HouseSpotTool(candidate.SpotId) == "cleaning_cloth")
                Consider(candidate, ray, ref resolved, ref point, ref nearest);
        return resolved != null;
    }
    void Consider(HouseCleaningSpot candidate, Ray ray, ref HouseCleaningSpot resolved, ref Vector3 point, ref float nearest)
    {
        if (!Supports(candidate) || !candidate.TryGetVisualPoint(ray, out var hit)) return;
        float distance = (hit - ray.origin).sqrMagnitude;
        if (distance >= nearest) return;
        nearest = distance; resolved = candidate; point = hit;
    }
}
