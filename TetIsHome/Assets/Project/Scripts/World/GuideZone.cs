using UnityEngine;

/// <summary>
/// Vung hinh hop dung de phat hien Player di vao (khong dung Collider,
/// nen khong chan camera va khong can Rigidbody). Lop cha cua TutorialTrigger / StoryTrigger.
/// </summary>
public abstract class GuideZone : MonoBehaviour
{
    [Header("Vung kich hoat")]
    [SerializeField] protected Vector3 size = new Vector3(10f, 6f, 6f);

    protected Transform player;

    public Vector3 Size
    {
        get => size;
        set => size = value;
    }

    protected virtual void Start()
    {
        FindPlayer();
    }

    protected bool FindPlayer()
    {
        if (player != null)
            return true;

        var movement = FindFirstObjectByType<PlayerMovement>();
        if (movement != null)
            player = movement.transform;

        return player != null;
    }

    protected bool PlayerInside()
    {
        if (!FindPlayer())
            return false;

        Vector3 local = Quaternion.Inverse(transform.rotation) * (player.position - transform.position);
        return Mathf.Abs(local.x) <= size.x * 0.5f
               && Mathf.Abs(local.y) <= size.y * 0.5f
               && Mathf.Abs(local.z) <= size.z * 0.5f;
    }

    protected float HorizontalDistanceToPlayer()
    {
        if (!FindPlayer())
            return float.MaxValue;

        Vector3 delta = player.position - transform.position;
        delta.y = 0f;
        return delta.magnitude;
    }

    protected virtual Color GizmoColor => new Color(1f, 0.8f, 0.2f, 0.25f);

    private void OnDrawGizmos()
    {
        Gizmos.matrix = Matrix4x4.TRS(transform.position, transform.rotation, Vector3.one);
        Gizmos.color = GizmoColor;
        Gizmos.DrawCube(Vector3.zero, size);
        Gizmos.color = new Color(GizmoColor.r, GizmoColor.g, GizmoColor.b, 1f);
        Gizmos.DrawWireCube(Vector3.zero, size);
    }
}
