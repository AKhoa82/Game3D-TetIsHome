using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Nhiem vu phu "Gio quyt bi do" (SideQuests.TraiCayQuest): rai qua quyt quanh chi ban trai cay o MapCho.
/// Tu tao luc chay (khong sua Scene). So qua = 5 - so quyt dang co trong tui, nen ra vao map khong nhat du duoc.
/// Moi qua la mot FallenFruitPickup (phim F nhu nhat do thuong).
/// </summary>
public class FallenFruitSpawner : MonoBehaviour
{
    private const string MarketScene = "MapCho";
    private const string SellerId = "nguoi_ban_trai_cay";
    private const float MinRadius = 1.6f;
    private const float MaxRadius = 4.2f;
    private const float MinSpacing = 0.9f;

    private static FallenFruitSpawner instance;
    private readonly List<GameObject> fruits = new List<GameObject>();
    private QuestManager hooked;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
        HandleSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single || scene.name != MarketScene || instance != null)
            return;

        var go = new GameObject("Side Quest - Fallen Fruit");
        SceneManager.MoveGameObjectToScene(go, scene);
        go.AddComponent<FallenFruitSpawner>();
    }

    private void Awake()
    {
        instance = this;
    }

    private void Start()
    {
        hooked = QuestManager.Instance;
        hooked.OnChanged += Refresh;
        Refresh();
    }

    private void OnDestroy()
    {
        if (hooked != null)
            hooked.OnChanged -= Refresh;
        if (instance == this)
            instance = null;
    }

    /// <summary>Con can nhat bao nhieu qua (0 = khong lam nhiem vu / da du).</summary>
    public static int NeededFruits()
    {
        var quests = QuestManager.Instance;
        var p = quests.Get(SideQuests.TraiCayQuest);
        if (p == null || p.State != QuestState.Active || p.ObjectiveCount == 0 || p.IsObjectiveDone(0))
            return 0;
        return Mathf.Max(0, SideQuests.TraiCayCount - InventoryManager.Instance.Count(SideQuests.TraiCayItem));
    }

    private void Refresh()
    {
        fruits.RemoveAll(f => f == null);
        int needed = NeededFruits();

        // Het viec: don qua con lai
        if (needed == 0)
        {
            foreach (var fruit in fruits)
                Destroy(fruit);
            fruits.Clear();
            return;
        }

        if (fruits.Count >= needed)
            return;

        var seller = FindSeller();
        if (seller == null)
        {
            Debug.LogWarning("[SideQuest] Khong tim thay chi ban trai cay (" + SellerId + ") trong MapCho.");
            return;
        }

        foreach (var point in FindSpots(seller.transform, needed - fruits.Count))
            fruits.Add(FallenFruitPickup.Create(point, transform));
    }

    private static NPCController FindSeller()
    {
        foreach (var npc in FindObjectsByType<NPCController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (npc.NpcId == SellerId)
                return npc;
        }
        return null;
    }

    /// <summary>Diem tren mat dat quanh nguoi ban: khong nam tren mai / mat sap, khong ket trong do vat.</summary>
    private List<Vector3> FindSpots(Transform seller, int count)
    {
        var spots = new List<Vector3>();
        foreach (var fruit in fruits)
            spots.Add(fruit.transform.position);
        int existing = spots.Count;

        var random = new System.Random(2026);
        float footY = seller.position.y;
        for (int attempt = 0; attempt < 300 && spots.Count - existing < count; attempt++)
        {
            float angle = (float)random.NextDouble() * Mathf.PI * 2f;
            float radius = Mathf.Lerp(MinRadius, MaxRadius, (float)random.NextDouble());
            Vector3 probe = seller.position + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;

            if (!TryGround(probe, footY, out Vector3 ground) || !IsClear(ground))
                continue;

            bool farEnough = true;
            foreach (var other in spots)
                farEnough &= (other - ground).sqrMagnitude >= MinSpacing * MinSpacing;
            if (farEnough)
                spots.Add(ground);
        }

        if (spots.Count - existing < count)
            Debug.LogWarning("[SideQuest] Chi dat duoc " + (spots.Count - existing) + "/" + count + " qua quyt quanh sap trai cay.");
        return spots.GetRange(existing, spots.Count - existing);
    }

    /// <summary>Mat dat that: diem trung ngang chan nguoi ban (bo qua mai che, mat sap, ban).</summary>
    private static bool TryGround(Vector3 probe, float footY, out Vector3 ground)
    {
        ground = default;
        var hits = Physics.RaycastAll(new Vector3(probe.x, footY + 2.5f, probe.z), Vector3.down, 5f,
            ~0, QueryTriggerInteraction.Ignore);
        float best = float.MinValue;
        foreach (var hit in hits)
        {
            if (Mathf.Abs(hit.point.y - footY) > 0.45f || hit.point.y <= best)
                continue;
            if (hit.collider.GetComponentInParent<NPCController>() != null ||
                hit.collider.GetComponentInParent<PlayerMovement>() != null)
                continue;
            best = hit.point.y;
            ground = hit.point;
        }
        return best > float.MinValue;
    }

    /// <summary>Khong co do vat / nguoi cho qua nam (chi cham mat dat).</summary>
    private static bool IsClear(Vector3 ground)
    {
        var overlaps = Physics.OverlapCapsule(ground + Vector3.up * 0.35f, ground + Vector3.up * 1.4f, 0.35f,
            ~0, QueryTriggerInteraction.Ignore);
        foreach (var col in overlaps)
        {
            // Mat dat / duong (dinh collider ngang mat dat) thi khong tinh la vat can
            if (col is TerrainCollider || col.bounds.max.y <= ground.y + 0.2f)
                continue;
            return false;
        }
        return true;
    }
}
