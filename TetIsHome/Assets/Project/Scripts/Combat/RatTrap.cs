using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(BoxCollider), typeof(Rigidbody))]
public class RatTrap : MonoBehaviour
{
    [Header("Measured cage geometry (trap local space)")]
    [SerializeField] private Bounds cageBounds;
    [SerializeField] private Bounds captureBounds;
    [SerializeField] private BoxCollider solidCollider;
    [SerializeField] private float entranceZ;
    [SerializeField] private float entranceCenterX;
    [SerializeField] private float entranceWidth;
    [SerializeField] private float captureFloorY;
    [Header("Side hinged gate")]
    [SerializeField] private Transform gate;
    [SerializeField] private Vector3 gateOpenEuler = new Vector3(0f, 100f, 0f);
    [SerializeField, Min(.05f)] private float gateCloseDuration = .35f;

    private readonly Collider[] captureCandidates = new Collider[32];
    private readonly Dictionary<HouseRatAI,Vector3> previousCenters = new Dictionary<HouseRatAI,Vector3>();
    private BoxCollider detectionTrigger;
    private Quaternion closedRotation, openedRotation;
    private float closeProgress;
    private bool hasCaughtRat;
    public bool HasCaughtRat => hasCaughtRat;
    public Bounds CageBounds => cageBounds;
    public BoxCollider SolidCollider => solidCollider;
    public Bounds CaptureBounds => captureBounds;

    private void Awake()
    {
        detectionTrigger = GetComponent<BoxCollider>();
        if (gate == null) return;
        closedRotation = gate.localRotation;
        openedRotation = closedRotation * Quaternion.Euler(gateOpenEuler);
        gate.localRotation = openedRotation;
    }
    private void Update()
    {
        if (!hasCaughtRat || gate == null) return;
        closeProgress = Mathf.Clamp01(closeProgress + Time.deltaTime / Mathf.Max(.05f, gateCloseDuration));
        gate.localRotation = Quaternion.Slerp(openedRotation, closedRotation, Mathf.SmoothStep(0f, 1f, closeProgress));
    }
    private void OnTriggerEnter(Collider other) => TryCatchRat(other);
    private void OnTriggerStay(Collider other) => TryCatchRat(other);
    private void FixedUpdate()
    {
        if (hasCaughtRat) return;
        // NavMeshAgent rats have no dynamic Rigidbody. Use a geometric query as well
        // as trigger callbacks, independent of compound-collider collision filtering.
        if (detectionTrigger == null) return;
        int count = Physics.OverlapBoxNonAlloc(transform.TransformPoint(detectionTrigger.center),
            Vector3.Scale(detectionTrigger.size*.5f, transform.lossyScale), captureCandidates,
            transform.rotation, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count && !hasCaughtRat; i++) TryCatchRat(captureCandidates[i]);
    }
    private void TryCatchRat(Collider other)
    {
        if (hasCaughtRat || other.isTrigger) return;
        var rat = other.GetComponentInParent<HouseRatAI>();
        if (rat == null || rat.State == HouseRatAI.RatState.Captured ||
            !rat.TryGetComponent<EnemyHealth>(out var health) || health.IsDead) return;
        // The rat can approach obliquely while chasing the player. Do not require an
        // earlier frame in a narrow doorway strip: the entire body being inside is
        // the capture condition, regardless of its route into the cage.
        var body = rat.GetComponent<BoxCollider>();
        if (body == null) return;
        var center = transform.InverseTransformPoint(body.transform.TransformPoint(body.center));
        bool hadPrevious = previousCenters.TryGetValue(rat,out var previous);
        previousCenters[rat] = center;
        if (!IsBodyInside(body))
        {
            // Agent movement is updated per rendered frame. A fast rat may skip the
            // short interval in which its whole body fits; test that swept interval.
            if (!hadPrevious || !TryStopInside(body, previous, center)) return;
        }
        other = body;
        hasCaughtRat = true;
        rat.Capture();
        if (rat == null) return;
        var agent = rat.GetComponent<NavMeshAgent>();
        if (agent != null) agent.enabled = false;
        // The rendered cage has its own thin floor above the terrain.
        float bottom = float.PositiveInfinity;
        var box = other as BoxCollider;
        if (box != null) for(int x=-1;x<=1;x+=2) for(int y=-1;y<=1;y+=2) for(int z=-1;z<=1;z+=2)
            bottom = Mathf.Min(bottom, transform.InverseTransformPoint(box.transform.TransformPoint(box.center + Vector3.Scale(box.size*.5f,new Vector3(x,y,z)))).y);
        if (!float.IsPositiveInfinity(bottom)) rat.transform.position += transform.up*Mathf.Max(0,captureFloorY+.002f-bottom);
        foreach (var c in rat.GetComponentsInChildren<Collider>()) c.enabled = false;
        foreach (var canvas in rat.GetComponentsInChildren<Canvas>()) canvas.gameObject.SetActive(false);
        foreach (var animator in rat.GetComponentsInChildren<Animator>()) animator.enabled = false;
        rat.enabled = false;
        // Retain the real rat and its material until retrieval; encounter ignores captured rats.
        rat.transform.SetParent(transform, true);
        Debug.Log("[RatTrap] Đã bắt được chuột!", this);
        if (Application.isPlaying && InventoryUI.Instance != null)
            InventoryUI.Instance.ShowToast(null, "Đã bắt được chuột! Nhấn T gần lồng để thu hồi bẫy.");
    }
    private bool TryStopInside(BoxCollider body,Vector3 previous,Vector3 center)
    {
        Vector3 delta=center-previous;
        if(delta.sqrMagnitude<.000001f || delta.sqrMagnitude>.36f) return false;
        var extents=Vector3.zero;
        for(int x=-1;x<=1;x+=2)for(int y=-1;y<=1;y+=2)for(int z=-1;z<=1;z+=2)
        {
            var p=transform.InverseTransformPoint(body.transform.TransformPoint(body.center+Vector3.Scale(body.size*.5f,new Vector3(x,y,z))));
            var d=p-center;extents=Vector3.Max(extents,new Vector3(Mathf.Abs(d.x),Mathf.Abs(d.y),Mathf.Abs(d.z)));
        }
        var size=captureBounds.size-2*extents-Vector3.one*.004f;
        if(size.x<=0 || size.y<=0 || size.z<=0) return false;
        var safeCenters=new Bounds(captureBounds.center,size);
        var ray=new Ray(previous,delta.normalized);
        if(!safeCenters.IntersectRay(ray,out float distance) || distance>delta.magnitude) return false;
        var target=ray.GetPoint(Mathf.Min(distance+.001f,delta.magnitude));
        var oldPosition=body.transform.position;
        body.transform.position+=transform.TransformVector(target-center);
        if(IsBodyInside(body)) return true;
        body.transform.position=oldPosition;return false;
    }
    private bool IsBodyInside(Collider collider)
    {
        var box = collider as BoxCollider;
        Bounds body = box != null ? new Bounds(box.center, box.size) : collider.bounds;
        for (int x = -1; x <= 1; x += 2) for (int y = -1; y <= 1; y += 2) for (int z = -1; z <= 1; z += 2)
        {
            Vector3 corner = body.center + Vector3.Scale(body.extents, new Vector3(x,y,z));
            Vector3 point = transform.InverseTransformPoint(box != null ? box.transform.TransformPoint(corner) : corner);
            if (!captureBounds.Contains(point)) return false;
        }
        return true;
    }
    private void OnDrawGizmosSelected()
    {
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = Color.yellow; Gizmos.DrawWireCube(captureBounds.center, captureBounds.size);
        Gizmos.color = Color.cyan;
        Gizmos.DrawLine(new Vector3(entranceCenterX - entranceWidth*.5f, captureBounds.min.y, entranceZ), new Vector3(entranceCenterX + entranceWidth*.5f, captureBounds.min.y, entranceZ));
    }
}
