using UnityEngine;

/// <summary>Maps a table's existing oversized solid collider to a stain only when the camera aims at that stain.</summary>
[DisallowMultipleComponent]
public sealed class HouseCleaningSurface : MonoBehaviour
{
    [SerializeField] HouseCleaningSpot spot;
    public HouseCleaningSpot Spot => spot;
    public bool TryResolve(Ray ray, out Vector3 point)
    {
        point = default;
        return spot != null && spot.TryGetVisualPoint(ray, out point);
    }
}
