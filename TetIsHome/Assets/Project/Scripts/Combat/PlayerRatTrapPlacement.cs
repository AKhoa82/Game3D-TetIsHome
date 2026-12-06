using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

[DisallowMultipleComponent]
public class PlayerRatTrapPlacement : MonoBehaviour
{
    [SerializeField] private RatTrap trapPrefab;
    [SerializeField] private HouseRatAI ratPrefab;
    [Header("Placement")]
    [SerializeField, Min(.5f)] private float placeDistance = 1.5f;
    [SerializeField, Min(.5f)] private float retrieveDistance = 2.5f;
    [SerializeField, Min(.05f)] private float navMeshSnapDistance = .4f;
    [SerializeField, Range(0f, 30f)] private float maxGroundAngle = 12f;
    [SerializeField, Min(.005f)] private float maxGroundVariation = .015f;
    private RatTrap activeTrap;
    private CharacterController controller;
    private PlayerMovement movement;
    private void Awake() { controller = GetComponent<CharacterController>(); movement = GetComponent<PlayerMovement>(); }
    private void OnEnable() => SceneManager.activeSceneChanged += OnSceneChanged;
    private void OnDisable() { SceneManager.activeSceneChanged -= OnSceneChanged; ClearTrap(); }
    private void OnSceneChanged(Scene previous, Scene next) => ClearTrap();
    private void ClearTrap()
    {
        if (activeTrap != null) { activeTrap.gameObject.SetActive(false); Destroy(activeTrap.gameObject); }
        activeTrap = null;
    }
    private void Update()
    {
        if (GameSession.Instance.Health <= 0 || SceneManager.GetActiveScene().name != "02_House") { ClearTrap(); return; }
        if (UIState.BlocksGameplayInput || Cursor.lockState != CursorLockMode.Locked ||
            movement == null || !movement.isActiveAndEnabled || movement.IsMovementLocked ||
            controller == null || !controller.enabled) return;
        if (Keyboard.current == null || !Keyboard.current.tKey.wasPressedThisFrame) return;
        if (activeTrap == null) PlaceTrap(); else RetrieveTrap();
    }
    private void PlaceTrap()
    {
        if (trapPrefab == null || ratPrefab == null || trapPrefab.SolidCollider == null) { Debug.LogWarning("Bẫy chưa được cấu hình bằng Rat Trap Setup.", this); return; }
        if (!controller.isGrounded) return;
        var ratAgent = ratPrefab.GetComponent<NavMeshAgent>(); if (ratAgent == null) return;
        int mask = ~LayerMask.GetMask("Player");
        Vector3 target = transform.position + transform.forward * placeDistance;
        if (!Physics.Raycast(target + Vector3.up, Vector3.down, out var floor, 2.5f, mask, QueryTriggerInteraction.Ignore)) return;
        if (Vector3.Angle(floor.normal, Vector3.up) > maxGroundAngle) return;
        var filter = new NavMeshQueryFilter { agentTypeID = ratAgent.agentTypeID, areaMask = ratAgent.areaMask };
        if (!NavMesh.SamplePosition(floor.point, out var nav, navMeshSnapDistance, filter) ||
            Mathf.Abs(nav.position.y - floor.point.y) > .12f) return;
        // Raycast again after NavMesh snap: never place at the height of a different floor.
        if (!Physics.Raycast(nav.position + Vector3.up*.5f, Vector3.down, out floor, 1f, mask, QueryTriggerInteraction.Ignore)) return;
        Quaternion rotation = Quaternion.Euler(0, transform.eulerAngles.y, 0);
        Bounds b = trapPrefab.CageBounds;
        if (b.size.sqrMagnitude < .001f) return;
        Vector3 position = floor.point - Vector3.up*b.min.y;
        Vector3 reachOrigin = controller.bounds.center;
        if (Physics.Linecast(reachOrigin, position + rotation*b.center, mask, QueryTriggerInteraction.Ignore)) return;
        // Support the complete footprint, not just its centre; reject ledges and steep steps.
        float highest = floor.point.y, lowest = floor.point.y;
        for (int x = -1; x <= 1; x += 2) for (int z = -1; z <= 1; z += 2)
        {
            var corner = position + rotation*(b.center + new Vector3(b.extents.x*x, -b.extents.y, b.extents.z*z));
            if (!Physics.Raycast(corner+Vector3.up*.4f, Vector3.down, out var support, .8f, mask, QueryTriggerInteraction.Ignore) ||
                Vector3.Angle(support.normal,Vector3.up) > maxGroundAngle ||
                !NavMesh.SamplePosition(support.point,out var cornerNav,.12f,filter) || Mathf.Abs(cornerNav.position.y-support.point.y) > .12f) return;
            highest = Mathf.Max(highest, support.point.y); lowest = Mathf.Min(lowest,support.point.y);
        }
        if (highest-lowest > maxGroundVariation) { Debug.Log("Mặt đất chưa đủ phẳng để đặt lồng.", this); return; }
        position.y += highest-floor.point.y + .003f;
        // Leave room for both the cage and its outward opening door, including the player.
        var clear = b; clear.Expand(new Vector3(.06f,.01f,.06f));
        clear.Encapsulate(new Vector3(b.center.x, b.center.y, b.min.z - .24f));
        var extents=clear.extents; extents.y=Mathf.Max(.01f,extents.y-.025f);
        var hits = Physics.OverlapBox(position + rotation*(clear.center+Vector3.up*.025f), extents, rotation, ~0, QueryTriggerInteraction.Ignore);
        foreach(var hit in hits)
        {
            // Ground contact is below this raised query. Ignore only the actual support;
            // walls, player, rats and other traps remain blockers.
            if(hit == floor.collider && hit.bounds.max.y <= highest+.025f) continue;
            Debug.Log("Không đủ chỗ đặt và mở cửa lồng.",this); return;
        }
        // The doorway must itself be reachable with the rat's agent settings.
        var entrance = position + rotation*new Vector3(b.center.x, b.min.y, b.min.z-.08f);
        if (!NavMesh.SamplePosition(entrance,out var approach,.18f,filter)) return;
        var path=new NavMeshPath();
        if(!NavMesh.CalculatePath(approach.position,nav.position,filter,path) || path.status!=NavMeshPathStatus.PathComplete) return;
        activeTrap=Instantiate(trapPrefab,position,rotation);
        SceneManager.MoveGameObjectToScene(activeTrap.gameObject,gameObject.scene);
    }
    private void RetrieveTrap()
    {
        Vector3 target=activeTrap.transform.TransformPoint(activeTrap.CageBounds.center);
        if(Vector3.Distance(controller.bounds.center,target)>retrieveDistance) { Debug.Log("Hãy lại gần bẫy để thu hồi!",this); return; }
        if(Physics.Linecast(controller.bounds.center,target, out var hit, ~LayerMask.GetMask("Player"),QueryTriggerInteraction.Ignore) && !hit.transform.IsChildOf(activeTrap.transform)) return;
        ClearTrap();
    }
}
