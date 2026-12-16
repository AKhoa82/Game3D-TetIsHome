using UnityEngine;

namespace TetIsHome.FireEvacuation
{
    public sealed class FireSafeZone : MonoBehaviour
    {
        [Min(.2f)] public float radius = .65f;
        public bool Contains(Vector3 point)
        {
            Vector3 delta = transform.position - point;
            return Mathf.Abs(delta.y) < 1f && new Vector2(delta.x, delta.z).sqrMagnitude <= radius * radius;
        }
    }
}
