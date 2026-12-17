using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>Places each ingredient on the mat in order, then displays finished cakes beside it.</summary>
[RequireComponent(typeof(BoxCollider))]
public class BanhChungWorkstation : Interactable
{
    private const string SaveKey = "banh_chung_workstation";
    private const float CookingMinutes = 12f * 60f;
    public const string InPotEvent = "banh_vao_noi";
    public const string FireEvent = "da_nhom_lua";
    public const string RetrievedEvent = "banh_da_vot";
    private const string WrappedTrustKey = "noi_banh:goi_du_5";
    private const string FireTrustKey = "noi_banh:nhom_lua";
    private const string RetrievedTrustKey = "noi_banh:vot_du_5";
    private const float BiteInterval = 4f;
    private const float LeaveGrace = 8f;
    private const float LeaveDistance = 3f;
    private const int PartialCake = -2;

    [Serializable]
    private class CakeSaveData { public int id; public int damage; public int location; }

    [Serializable]
    private class WorkSaveData
    {
        public int version = 3;
        public int step;
        // Kept for saves written before individual cakes had damage states.
        public int finished;
        public int partialDamage;
        public List<CakeSaveData> cakes = new List<CakeSaveData>();
        public int nextCakeId = 1;
        public bool fireLit;
        public float fireStartedAt;
    }

    [SerializeField] private WovenMatSeat seat;
    [SerializeField] private GameObject leafPrefab;
    [SerializeField] private GameObject ricePrefab;
    [SerializeField] private GameObject beanPrefab;
    [SerializeField] private GameObject porkPrefab;
    [SerializeField] private GameObject finishedCakePrefab;

    private BoxCollider targetCollider;
    private WorkSaveData state = new WorkSaveData();
    private GameObject visuals;
    private Transform ratTarget;
    private HouseRatAI attacker;
    private int attackedCake = -1;
    private PlayerSeating playerSeating;
    private float awaySince = -1f;
    private float nextThreatScan;
    private float warningUntil;
    private GUIStyle warningStyle;
    private AudioSource warningAudio;
    private static AudioClip warningClip;
    private static BanhChungWorkstation current;
    private static WorkSaveData cachedState;
    private static float cachedUntil;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        current = null;
        cachedState = null;
        cachedUntil = 0f;
    }

    public int CurrentStep => state.step;
    public int FinishedCakes => CountIntact(state);
    public GameObject FinishedCakePrefab => finishedCakePrefab;
    public static bool IsHoldingCake => GetHeldIndex(LoadState()) >= 0;
    public static int CakesInPot => CountAt(LoadState(), 2);
    public static int CakesRetrieved => CountAt(LoadState(), 3);
    public static bool FireLit => LoadState().fireLit;
    public static bool CakesCooked => IsCooked(LoadState());
    public static float CookingRemainingMinutes => RemainingMinutes(LoadState());
    public bool HasSpoiledCakes => state.cakes.Exists(cake => cake != null && cake.damage >= 3);
    public static bool AnyCakeAtRisk => current != null && current.isActiveAndEnabled &&
        (current.state.step > 0 || CountAt(current.state, 0) > 0) &&
        current.FinishedCakes < BanhChungRecipe.CakesForQuest &&
        QuestManager.Instance.IsActive(WovenMatQuestState.QuestId);

    private void Awake()
    {
        current = this;
        targetCollider = GetComponent<BoxCollider>();
        targetCollider.isTrigger = false;
        targetCollider.enabled = false;
        state = LoadState(true);
    }

    private void Start()
    {
        playerSeating = FindFirstObjectByType<PlayerSeating>();
        var marker = new GameObject("RatCakeTarget");
        marker.transform.SetParent(transform, false);
        ratTarget = marker.transform;
        warningAudio = gameObject.AddComponent<AudioSource>();
        warningAudio.spatialBlend = 0f;
        warningAudio.playOnAwake = false;
        RebuildVisuals();
        if (QuestManager.Instance.IsActive(WovenMatQuestState.QuestId) &&
            FinishedCakes == BanhChungRecipe.CakesForQuest)
            SaveWork(state, WrappedTrustKey, 5, "Gói đủ 5 bánh chưng");
        SyncQuestProgress();
    }

    private void Update()
    {
        bool available = QuestManager.Instance.IsActive(WovenMatQuestState.QuestId) &&
            IngredientSetPickup.IsPlaced && seat != null && seat.IsOccupied &&
            FinishedCakes < BanhChungRecipe.CakesForQuest &&
            (state.step == BanhChungRecipe.StepItems.Length ||
             BanhIngredientCarry.ItemId != null);
        targetCollider.enabled = available;
        TickRatThreat();
    }

    public override string GetPrompt()
    {
        if (state.step == BanhChungRecipe.StepItems.Length)
            return "Gói bánh";
        return "Đặt nguyên liệu";
    }

    public override void Interact(GameObject player)
    {
        if (!isActiveAndEnabled || player == null || seat == null ||
            !QuestManager.Instance.IsActive(WovenMatQuestState.QuestId) ||
            !seat.IsOccupiedBy(player.GetComponent<PlayerSeating>()) ||
            !IngredientSetPickup.IsPlaced ||
            FinishedCakes >= BanhChungRecipe.CakesForQuest)
            return;

        if (state.step == BanhChungRecipe.StepItems.Length)
            WrapCake();
        else
            PlaceNextIngredient();
    }

    private void PlaceNextIngredient()
    {
        string itemId = BanhIngredientCarry.ItemId;
        if (itemId == null)
            return;

        bool correct = itemId == BanhChungRecipe.StepItems[state.step];
        var next = CopyState();
        if (correct) next.step++;
        bool placed = BanhIngredientCarry.TryPlace(SaveFileWrite.Create(SaveKey, next));
        if (placed) state = next;
        if (placed)
        {
            InventoryUI.Instance?.ClearHeldIngredient();
            if (correct)
            {
                RebuildVisuals();
                SyncQuestProgress();
            }
            else
            {
                InventoryUI.Instance?.ShowToast(null,
                    "<color=#FF8C73>Sai thứ tự, nguyên liệu sai đã mất. Hãy xem lại cách làm</color>");
            }
        }
    }

    private void WrapCake()
    {
        if (state.cakes.Count >= BanhChungRecipe.CakesForQuest)
        {
            InventoryUI.Instance?.ShowToast(null, "Bỏ bánh hỏng phía sau trước khi gói tiếp");
            return;
        }
        var next = CopyState();
        next.step = 0;
        next.partialDamage = 0;
        next.cakes.Add(new CakeSaveData { id = next.nextCakeId++ });
        next.finished = CountIntact(next);
        if (!SaveWork(next, CountIntact(next) == BanhChungRecipe.CakesForQuest
                ? WrappedTrustKey : null, 5, "Gói đủ 5 bánh chưng"))
            return;

        state = next;
        RebuildVisuals();
        SyncQuestProgress();
        InventoryUI.Instance?.ShowToast(null,
            $"Đã gói {FinishedCakes}/{BanhChungRecipe.CakesForQuest} bánh chưng còn nguyên");
    }

    private void SyncQuestProgress()
    {
        SyncQuestProgressFor(state);
    }

    private static void SyncQuestProgressFor(WorkSaveData value)
    {
        var quest = QuestManager.Instance.Get(WovenMatQuestState.QuestId);
        if (quest == null || quest.State != QuestState.Active)
            return;
        for (int i = 0; i < quest.ObjectiveCount; i++)
        {
            var objective = quest.Quest.objectives[i];
            if (objective.type != ObjectiveType.Custom)
                continue;
            if (objective.targetId == BanhChungRecipe.LeafPlacedEvent)
            {
                QuestManager.Instance.SetCustomObjectiveProgress(WovenMatQuestState.QuestId,
                    BanhChungRecipe.LeafPlacedEvent,
                    value.cakes.Count > 0 || value.step > 0 ? 1 : 0);
                continue;
            }
            int progress;
            if (objective.targetId == BanhChungRecipe.WrappedEvent) progress = CountIntact(value);
            else if (objective.targetId == InPotEvent) progress = CountAt(value, 2) + CountAt(value, 3);
            else if (objective.targetId == FireEvent) progress = value.fireLit ? 1 : 0;
            else if (objective.targetId == RetrievedEvent) progress = CountAt(value, 3);
            else continue;
            QuestManager.Instance.SetCustomObjectiveProgress(WovenMatQuestState.QuestId,
                objective.targetId, progress);
        }
    }

    private void RebuildVisuals()
    {
        if (visuals != null)
            Destroy(visuals);

        var mat = seat != null ? seat.transform : transform.parent;
        if (mat == null)
            return;
        float surfaceY = seat != null ? seat.SurfaceY : mat.position.y;
        visuals = new GameObject("BanhChungVisuals");
        visuals.transform.SetParent(mat.parent, false);
        visuals.transform.SetPositionAndRotation(
            new Vector3(mat.position.x, surfaceY, mat.position.z), mat.rotation);

        for (int i = 0; i < state.cakes.Count; i++)
            AddFinishedCake(i);
        for (int i = 0; i < state.step; i++)
            AddIngredientVisual(i);
    }

    private void AddIngredientVisual(int step)
    {
        GameObject prefab = step < 2 ? leafPrefab :
            step == 2 || step == 7 ? ricePrefab :
            step == 3 || step == 6 ? beanPrefab : porkPrefab;
        if (prefab == null)
            return;

        var piece = Instantiate(prefab, visuals.transform);
        piece.name = "Layer_" + (step + 1) + "_" + BanhChungRecipe.StepItems[step];
        Vector3 position;
        float angle = 0f;
        switch (step)
        {
            // The leaf mesh center is 0.033 m ahead of its prefab origin.
            // Offset both origins so their centers overlap at right angles.
            case 0: position = new Vector3(0.48f, 0.003f, -0.033f); break;
            case 1: position = new Vector3(0.447f, 0.007f, 0f); angle = 90f; break;
            // Each later layer sinks slightly into the one below it.
            case 2: position = new Vector3(0.48f, 0.018f, 0f); break;
            case 3: position = new Vector3(0.48f, 0.044f, 0f); break;
            case 4: position = new Vector3(0.43f, 0.078f, 0f); break;
            case 5: position = new Vector3(0.53f, 0.078f, 0f); break;
            case 6: position = new Vector3(0.48f, 0.086f, 0f); break;
            default: position = new Vector3(0.48f, 0.112f, 0f); break;
        }
        piece.transform.localPosition = position;
        piece.transform.localRotation = Quaternion.Euler(0f, angle, 0f);
        foreach (var collider in piece.GetComponentsInChildren<Collider>(true))
            collider.enabled = false;
        foreach (var interaction in piece.GetComponentsInChildren<Interactable>(true))
            interaction.enabled = false;
    }

    private void AddFinishedCake(int index)
    {
        if (finishedCakePrefab == null || state.cakes[index].location != 0)
            return;
        var cake = Instantiate(finishedCakePrefab, visuals.transform, false);
        int damage = state.cakes[index].damage;
        cake.name = damage == 3 ? "BanhChung_Spoiled_" + (index + 1) :
            "BanhChung_Finished_" + (index + 1);
        cake.transform.localPosition = CakePosition(index);
        cake.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
        foreach (var collider in cake.GetComponentsInChildren<Collider>(true))
            collider.enabled = false;
        if (damage > 0)
        {
            var color = damage == 1 ? new Color(0.69f, 0.62f, 0.36f) :
                damage == 2 ? new Color(0.51f, 0.40f, 0.23f) :
                new Color(0.28f, 0.20f, 0.13f);
            var block = new MaterialPropertyBlock();
            foreach (var renderer in cake.GetComponentsInChildren<Renderer>(true))
            {
                renderer.GetPropertyBlock(block);
                block.SetColor("_BaseColor", color);
                block.SetColor("_Color", color);
                renderer.SetPropertyBlock(block);
            }
        }
        if (damage == 3)
        {
            var bounds = GetVisualBounds(cake);
            // Unity components can compare equal to null even when their C#
            // wrapper is non-null; ?? does not use Unity's null comparison.
            var collider = cake.GetComponent<BoxCollider>();
            if (collider == null)
                collider = cake.AddComponent<BoxCollider>();
            if (collider == null)
            {
                Debug.LogError("Không tạo được BoxCollider cho bánh chưng hỏng.", cake);
                return;
            }
            collider.center = cake.transform.InverseTransformPoint(bounds.center);
            collider.size = new Vector3(Mathf.Max(0.22f, bounds.size.x),
                Mathf.Max(0.15f, bounds.size.y), Mathf.Max(0.22f, bounds.size.z));
            collider.enabled = true;
            cake.AddComponent<SpoiledCakeDiscard>().Initialize(this, index);
        }
        else
        {
            var bounds = GetVisualBounds(cake);
            var collider = cake.GetComponent<BoxCollider>();
            if (collider == null) collider = cake.AddComponent<BoxCollider>();
            collider.center = cake.transform.InverseTransformPoint(bounds.center);
            collider.size = new Vector3(Mathf.Max(0.22f, bounds.size.x),
                Mathf.Max(0.15f, bounds.size.y), Mathf.Max(0.22f, bounds.size.z));
            collider.enabled = true;
            cake.AddComponent<BanhCakePickup>().Initialize(state.cakes[index].id);
        }
    }

    private static Vector3 CakePosition(int index) =>
        new Vector3(-0.94f - (index / 3) * 0.22f, 0.02f,
            ((index % 3) - 1) * 0.42f);

    private static Bounds GetVisualBounds(GameObject root)
    {
        var renderers = root.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0) return new Bounds(root.transform.position, Vector3.one * 0.25f);
        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
        return bounds;
    }

    private WorkSaveData CopyState()
    {
        var copy = new WorkSaveData
        {
            step = state.step,
            finished = state.finished,
            partialDamage = state.partialDamage,
            nextCakeId = state.nextCakeId,
            fireLit = state.fireLit,
            fireStartedAt = state.fireStartedAt
        };
        foreach (var cake in state.cakes)
            copy.cakes.Add(new CakeSaveData { id = cake.id, damage = cake.damage, location = cake.location });
        return copy;
    }

    public SaveFileWrite CreateRolledWrite()
    {
        var next = CopyState();
        next.step = 0;
        next.partialDamage = 0;
        next.cakes.RemoveAll(cake => cake == null || cake.damage >= 3);
        next.finished = CountIntact(next);
        return SaveFileWrite.Create(SaveKey, next);
    }

    public void CompleteRoll()
    {
        StopRatAttack();
        state.step = 0;
        state.partialDamage = 0;
        state.cakes.RemoveAll(cake => cake == null || cake.damage >= 3);
        state.finished = CountIntact(state);
        cachedState = Copy(state);
        cachedUntil = Time.unscaledTime + 0.25f;
        SyncQuestProgress();
    }

    // Finished cakes remain in the courtyard after the mat is carried away.
    public static GameObject CreateStoredCakeDisplay(GameObject matPrefab, Transform parent,
        Vector3 origin, Quaternion rotation)
    {
        var template = matPrefab != null ? matPrefab.GetComponentInChildren<BanhChungWorkstation>(true) : null;
        if (template == null || template.finishedCakePrefab == null ||
            !SaveSystem.TryLoad(SaveKey, out WorkSaveData saved)) return null;
        int count = saved.version == 1 ? Mathf.Clamp(saved.finished, 0, BanhChungRecipe.CakesForQuest) :
            saved.cakes != null ? Mathf.Min(saved.cakes.Count, BanhChungRecipe.CakesForQuest) : 0;
        if (count == 0) return null;
        var root = new GameObject("BanhChungFinishedWhileMatStored");
        root.transform.SetParent(parent, false);
        root.transform.SetPositionAndRotation(origin, rotation);
        for (int i = 0; i < count; i++)
        {
            int damage = saved.version == 1 ? 0 : Mathf.Clamp(saved.cakes[i]?.damage ?? 0, 0, 3);
            if (damage >= 3 || (saved.version >= 3 && saved.cakes[i].location != 0)) continue;
            var cake = Instantiate(template.finishedCakePrefab, root.transform, false);
            cake.name = "BanhChung_Finished_" + (i + 1);
            cake.transform.localPosition = CakePosition(i);
            cake.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
            foreach (var collider in cake.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            var bounds = GetVisualBounds(cake);
            var pickupCollider = cake.GetComponent<BoxCollider>();
            if (pickupCollider == null) pickupCollider = cake.AddComponent<BoxCollider>();
            pickupCollider.center = cake.transform.InverseTransformPoint(bounds.center);
            pickupCollider.size = new Vector3(Mathf.Max(0.22f, bounds.size.x),
                Mathf.Max(0.15f, bounds.size.y), Mathf.Max(0.22f, bounds.size.z));
            pickupCollider.enabled = true;
            cake.AddComponent<BanhCakePickup>().Initialize(saved.version >= 3 && saved.cakes[i].id > 0
                ? saved.cakes[i].id : i + 1);
            if (damage == 0) continue;
            var tint = damage == 1 ? new Color(0.69f, 0.62f, 0.36f) :
                new Color(0.51f, 0.40f, 0.23f);
            var block = new MaterialPropertyBlock();
            foreach (var renderer in cake.GetComponentsInChildren<Renderer>(true))
            {
                renderer.GetPropertyBlock(block);
                block.SetColor("_BaseColor", tint);
                block.SetColor("_Color", tint);
                renderer.SetPropertyBlock(block);
            }
        }
        return root;
    }

    private static int CountIntact(WorkSaveData value)
    {
        int count = 0;
        if (value.cakes != null)
            foreach (var cake in value.cakes)
                if (cake != null && cake.damage < 3) count++;
        return count;
    }

    public static void SyncFromSavedState() => SyncQuestProgressFor(LoadState());

    public static void ReturnHeldToMatOnLoad()
    {
        LoadState(true);
        BanhCakeHandVisual.ClearOnPlayer();
    }

    private static int CountAt(WorkSaveData value, int location)
    {
        int count = 0;
        foreach (var cake in value.cakes)
            if (cake != null && cake.damage < 3 && cake.location == location) count++;
        return count;
    }

    private static int GetHeldIndex(WorkSaveData value)
    {
        for (int i = 0; i < value.cakes.Count; i++)
            if (value.cakes[i] != null && value.cakes[i].location == 1) return i;
        return -1;
    }

    private static WorkSaveData LoadState(bool returnHeld = false)
    {
        if (!returnHeld && current != null && current.state != null)
            return Copy(current.state);
        if (!returnHeld && cachedState != null && Time.unscaledTime < cachedUntil)
            return Copy(cachedState);
        var result = new WorkSaveData();
        if (!SaveSystem.TryLoad(SaveKey, out WorkSaveData saved) || saved == null)
        {
            cachedState = Copy(result);
            cachedUntil = Time.unscaledTime + 0.25f;
            return result;
        }
        result.step = Mathf.Clamp(saved.step, 0, BanhChungRecipe.StepItems.Length);
        result.partialDamage = Mathf.Clamp(saved.partialDamage, 0, 2);
        result.fireLit = saved.version >= 3 && saved.fireLit;
        result.fireStartedAt = saved.fireStartedAt;
        if (saved.version == 1)
        {
            for (int i = 0; i < Mathf.Clamp(saved.finished, 0, BanhChungRecipe.CakesForQuest); i++)
                result.cakes.Add(new CakeSaveData { id = i + 1 });
        }
        else if (saved.cakes != null)
        {
            for (int i = 0; i < Mathf.Min(saved.cakes.Count, BanhChungRecipe.CakesForQuest); i++)
            {
                var cake = saved.cakes[i];
                result.cakes.Add(new CakeSaveData
                {
                    id = saved.version >= 3 && cake != null && cake.id > 0 ? cake.id : i + 1,
                    damage = Mathf.Clamp(cake?.damage ?? 0, 0, 3),
                    location = saved.version >= 3 ? Mathf.Clamp(cake?.location ?? 0, 0, 3) : 0
                });
            }
        }
        result.nextCakeId = Mathf.Max(1, saved.version >= 3 ? saved.nextCakeId : 1);
        foreach (var cake in result.cakes)
            result.nextCakeId = Mathf.Max(result.nextCakeId, cake.id + 1);
        if (returnHeld)
        {
            bool changed = false;
            foreach (var cake in result.cakes)
                if (cake.location == 1) { cake.location = 0; changed = true; }
            if (changed) SaveSystem.Save(SaveKey, result);
        }
        result.finished = CountIntact(result);
        cachedState = Copy(result);
        cachedUntil = Time.unscaledTime + 0.25f;
        return result;
    }

    private static WorkSaveData Copy(WorkSaveData value)
    {
        var copy = new WorkSaveData
        {
            step = value.step, partialDamage = value.partialDamage,
            finished = value.finished, nextCakeId = value.nextCakeId,
            fireLit = value.fireLit,
            fireStartedAt = value.fireStartedAt
        };
        foreach (var cake in value.cakes)
            copy.cakes.Add(new CakeSaveData { id = cake.id, damage = cake.damage, location = cake.location });
        return copy;
    }

    private static bool SaveWork(WorkSaveData next, string trustKey = null,
        int trustAmount = 0, string trustReason = null)
    {
        var trust = VillageTrustManager.Instance;
        VillageTrustSaveData trustData = null;
        bool award = !string.IsNullOrEmpty(trustKey) && !trust.HasAwarded(trustKey);
        bool saved;
        if (award)
        {
            trustData = trust.CreateEventSaveData((trustKey, trustAmount, trustReason));
            saved = SaveSystem.SaveBatch(SaveFileWrite.Create(SaveKey, next),
                SaveFileWrite.Create(VillageTrustManager.SaveKey, trustData));
        }
        else saved = SaveSystem.Save(SaveKey, next);
        if (!saved) return false;
        cachedState = Copy(next);
        cachedUntil = Time.unscaledTime + 0.25f;
        if (award) trust.ApplyCommittedEventSaveData(trustData, trustReason);
        return true;
    }

    private static void ApplyState(WorkSaveData next)
    {
        if (current != null)
        {
            current.StopRatAttack();
            current.state = next;
            current.RebuildVisuals();
        }
        SyncQuestProgressFor(next);
    }

    public static bool TryTakeCake(int cakeId, GameObject player, GameObject model)
    {
        if (player == null || player.GetComponent<PlayerSeating>()?.IsSitting == true ||
            !QuestManager.Instance.IsActive(WovenMatQuestState.QuestId) ||
            BanhIngredientCarry.ItemId != null || WovenMatQuestState.IsCarried ||
            IngredientSetPickup.IsCarried)
            return false;
        var state = LoadState();
        int index = state.cakes.FindIndex(cake => cake != null && cake.id == cakeId);
        if (GetHeldIndex(state) >= 0 || index < 0 ||
            state.cakes[index].damage >= 3 || state.cakes[index].location != 0)
            return false;
        state.cakes[index].location = 1;
        if (!SaveWork(state)) return false;
        BanhCakeHandVisual.ShowOnPlayer(model);
        ApplyState(state);
        return true;
    }

    public static bool TryReturnCake()
    {
        var state = LoadState();
        int index = GetHeldIndex(state);
        if (index < 0) return false;
        state.cakes[index].location = 0;
        if (!SaveWork(state)) return false;
        BanhCakeHandVisual.ClearOnPlayer();
        ApplyState(state);
        return true;
    }

    public static bool TryPlaceInPot()
    {
        if (!QuestManager.Instance.IsActive(WovenMatQuestState.QuestId)) return false;
        var state = LoadState();
        int index = GetHeldIndex(state);
        if (index < 0 || state.fireLit || CountAt(state, 2) >= BanhChungRecipe.CakesForQuest)
            return false;
        state.cakes[index].location = 2;
        if (!SaveWork(state)) return false;
        BanhCakeHandVisual.ClearOnPlayer();
        ApplyState(state);
        return true;
    }

    public static bool TryLightFire()
    {
        if (!QuestManager.Instance.IsActive(WovenMatQuestState.QuestId)) return false;
        var state = LoadState();
        if (state.fireLit || CountAt(state, 2) != BanhChungRecipe.CakesForQuest ||
            GetHeldIndex(state) >= 0) return false;
        state.fireLit = true;
        state.fireStartedAt = DayNightManager.Instance.Day * DayNightManager.MinutesPerDay +
            DayNightManager.Instance.Minutes;
        if (!SaveWork(state, FireTrustKey, 5, "Nhóm lửa luộc bánh chưng")) return false;
        ApplyState(state);
        return true;
    }

    private static float RemainingMinutes(WorkSaveData value)
    {
        if (!value.fireLit) return CookingMinutes;
        float now = DayNightManager.Instance.Day * DayNightManager.MinutesPerDay +
            DayNightManager.Instance.Minutes;
        return Mathf.Max(0f, value.fireStartedAt + CookingMinutes - now);
    }

    private static bool IsCooked(WorkSaveData value) => value.fireLit && RemainingMinutes(value) <= 0f;

    public static bool TryRetrieveCake()
    {
        if (!QuestManager.Instance.IsActive(WovenMatQuestState.QuestId)) return false;
        var state = LoadState();
        if (!IsCooked(state)) return false;
        int index = state.cakes.FindIndex(cake => cake != null && cake.location == 2);
        if (index < 0) return false;
        state.cakes[index].location = 3;
        bool final = CountAt(state, 3) == BanhChungRecipe.CakesForQuest;
        if (!SaveWork(state, final ? RetrievedTrustKey : null, 10,
                "Vớt đủ 5 bánh chưng đã chín")) return false;
        ApplyState(state);
        return true;
    }

    public void DiscardSpoiledCake(int index)
    {
        if (index < 0 || index >= state.cakes.Count || state.cakes[index].damage < 3)
            return;
        var next = CopyState();
        next.cakes.RemoveAt(index);
        next.finished = CountIntact(next);
        if (!SaveSystem.Save(SaveKey, next)) return;
        StopRatAttack();
        state = next;
        RebuildVisuals();
        InventoryUI.Instance?.ShowToast(null, "Đã bỏ bánh hỏng. Cần gói bù một bánh.");
    }

    private void TickRatThreat()
    {
        if (Time.time < nextThreatScan) return;
        nextThreatScan = Time.time + 0.5f;

        if (!IngredientSetPickup.IsPlaced || seat == null || visuals == null ||
            !QuestManager.Instance.IsActive(WovenMatQuestState.QuestId) ||
            FinishedCakes >= BanhChungRecipe.CakesForQuest)
        {
            awaySince = -1f;
            StopRatAttack();
            return;
        }

        if (playerSeating == null)
            playerSeating = FindFirstObjectByType<PlayerSeating>();
        bool playerAway = playerSeating != null && !seat.IsOccupied &&
            Vector3.Distance(playerSeating.transform.position, seat.transform.position) > LeaveDistance;
        if (!playerAway)
            awaySince = -1f;
        else if (awaySince < 0f)
            awaySince = Time.time;

        int target = -1;
        for (int i = 0; i < state.cakes.Count; i++)
        {
            if (state.cakes[i].damage >= 3 || state.cakes[i].location != 0) continue;
            if (target < 0 || state.cakes[i].damage > state.cakes[target].damage)
                target = i;
        }
        if (target < 0 && state.step > 0 && playerAway &&
            Time.time - awaySince >= LeaveGrace)
            target = PartialCake;
        if (target == -1)
        {
            StopRatAttack();
            return;
        }

        if (attacker != null && attacker.IsSabotaging && attackedCake == target)
            return;
        StopRatAttack();

        Vector3 local = target == PartialCake ? new Vector3(1.35f, 0f, 0f) :
            CakePosition(target) + new Vector3(-0.4f, 0f, 0f);
        Vector3 approach = visuals.transform.TransformPoint(local);
        if (!NavMesh.SamplePosition(approach, out NavMeshHit hit, 1.5f, NavMesh.AllAreas))
            return;
        ratTarget.position = hit.position;

        HouseRatAI nearest = null;
        float nearestDistance = 15f * 15f;
        foreach (var rat in FindObjectsByType<HouseRatAI>(FindObjectsSortMode.None))
        {
            if (rat.State == HouseRatAI.RatState.Flee ||
                rat.State == HouseRatAI.RatState.Captured) continue;
            float distance = (rat.transform.position - ratTarget.position).sqrMagnitude;
            if (distance >= nearestDistance) continue;
            nearest = rat;
            nearestDistance = distance;
        }
        if (nearest == null || !nearest.BeginSabotage(ratTarget, BiteInterval)) return;
        attacker = nearest;
        attackedCake = target;
        attacker.CakeBitten += OnRatBite;
    }

    private void OnRatBite()
    {
        if (attackedCake == PartialCake)
        {
            if (state.step == 0) { StopRatAttack(); return; }
            var next = CopyState();
            next.partialDamage++;
            bool ruined = next.partialDamage >= 3;
            if (ruined)
            {
                next.step = 0;
                next.partialDamage = 0;
            }
            if (!SaveSystem.Save(SaveKey, next)) return;
            state = next;
            warningUntil = Time.time + 3f;
            PlayWarning();
            if (ruined)
            {
                StopRatAttack();
                RebuildVisuals();
                InventoryUI.Instance?.ShowToast(null,
                    "Chuột đã phá bánh đang gói. Nguyên liệu đã đặt bị mất, hãy làm lại.");
            }
            else
                InventoryUI.Instance?.ShowToast(null,
                    "Chuột đang gặm bánh trên chiếu! Hãy quay lại đuổi chuột.");
            return;
        }

        if (attackedCake < 0 || attackedCake >= state.cakes.Count ||
            state.cakes[attackedCake].damage >= 3)
        {
            StopRatAttack();
            return;
        }
        var damaged = CopyState();
        damaged.cakes[attackedCake].damage++;
        bool spoiled = damaged.cakes[attackedCake].damage == 3;
        damaged.finished = CountIntact(damaged);
        if (!SaveSystem.Save(SaveKey, damaged)) return;
        state = damaged;
        warningUntil = Time.time + 3f;
        PlayWarning();
        RebuildVisuals();
        if (spoiled)
        {
            StopRatAttack();
            SyncQuestProgress();
            InventoryUI.Instance?.ShowToast(null,
                "Bánh đã bị chuột gặm hỏng! Bỏ bánh hỏng rồi gói bù một bánh.");
        }
        else
            InventoryUI.Instance?.ShowToast(null,
                "Chuột đang gặm bánh sau lưng! Đứng dậy đuổi chuột.");
    }

    private void StopRatAttack()
    {
        if (attacker != null)
        {
            attacker.CakeBitten -= OnRatBite;
            attacker.CancelSabotage();
        }
        attacker = null;
        attackedCake = -1;
    }

    private void PlayWarning()
    {
        if (warningAudio == null) return;
        if (warningClip == null)
        {
            const int rate = 22050;
            float[] samples = new float[rate / 4];
            for (int i = 0; i < samples.Length; i++)
            {
                float t = (float)i / rate;
                float envelope = Mathf.Sin(Mathf.PI * i / samples.Length);
                samples[i] = Mathf.Sin(2f * Mathf.PI * (680f * t + 900f * t * t)) *
                    envelope * 0.12f;
            }
            warningClip = AudioClip.Create("RatWarning", samples.Length, 1, rate, false);
            warningClip.SetData(samples, 0);
        }
        warningAudio.PlayOneShot(warningClip);
    }

    private void OnGUI()
    {
        if (!Application.isPlaying ||
            (attacker == null && Time.time >= warningUntil)) return;
        if (warningStyle == null)
        {
            warningStyle = new GUIStyle(GUI.skin.box)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 20,
                fontStyle = FontStyle.Bold,
                wordWrap = true
            };
            warningStyle.normal.textColor = Color.white;
        }
        float width = Mathf.Min(Screen.width - 24f, 580f);
        string message = seat != null && seat.IsOccupied ?
            "CHUỘT ĐANG GẶM BÁNH SAU LƯNG! NHẤN G ĐỂ ĐỨNG DẬY" :
            "CHUỘT ĐANG GẶM BÁNH Ở CHIẾU!";
        GUI.Box(new Rect((Screen.width - width) * 0.5f, 74f, width, 54f),
            message, warningStyle);
    }

    private void OnDestroy()
    {
        StopRatAttack();
        if (current == this) current = null;
        if (visuals != null)
            Destroy(visuals);
    }

    private void OnDisable() => StopRatAttack();
}

/// <summary>Lets the player clear a ruined cake from the mat and free its slot.</summary>
public class SpoiledCakeDiscard : Interactable
{
    private BanhChungWorkstation workstation;
    private int cakeIndex;

    public void Initialize(BanhChungWorkstation owner, int index)
    {
        workstation = owner;
        cakeIndex = index;
    }

    public override string GetPrompt() => "Bỏ bánh chưng hỏng";

    public override void Interact(GameObject player)
    {
        if (player != null && workstation != null)
            workstation.DiscardSpoiledCake(cakeIndex);
    }
}
