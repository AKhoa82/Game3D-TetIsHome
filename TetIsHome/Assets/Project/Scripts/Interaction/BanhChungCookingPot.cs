using UnityEngine;

/// <summary>Cooking interaction on the existing courtyard wood stove.</summary>
public class BanhChungCookingPot : Interactable
{
    private Transform visualRoot;
    private GameObject fire;
    private GameObject steam;
    private GameObject cakePrefab;
    private GameObject cakes;
    private GameObject retrievedCakes;
    private int shownCakeCount = -1;
    private int shownRetrievedCount = -1;
    private float nextRefresh;
    private bool wasCooked;

    public static void AttachToStove(MatPlacementSpot mat)
    {
        if (mat == null || FindFirstObjectByType<BanhChungCookingPot>() != null) return;
        var decorate = GameObject.Find("Decorate");
        var stove = decorate != null ? decorate.transform.Find("BepCui") : null;
        if (stove == null)
        {
            Debug.LogError("Không tìm thấy Decorate/BepCui trong scene 02_House.");
            return;
        }
        var stoveCollider = stove.GetComponent<Collider>();
        if (stoveCollider == null || !stoveCollider.enabled)
        {
            Debug.LogError("BepCui cần Collider để người chơi tương tác.", stove);
            return;
        }
        var pot = stove.gameObject.AddComponent<BanhChungCookingPot>();
        pot.cakePrefab = mat.FinishedCakePrefab;
        var anchor = new GameObject("BanhChungCookingVisuals");
        anchor.transform.SetParent(decorate.transform, false);
        anchor.transform.SetPositionAndRotation(
            new Vector3(stoveCollider.bounds.center.x, stoveCollider.bounds.max.y + 0.03f,
                stoveCollider.bounds.center.z), stove.rotation);
        pot.visualRoot = anchor.transform;
        pot.BuildVisuals(stoveCollider.bounds);
    }

    private void BuildVisuals(Bounds stoveBounds)
    {
        // Keep the existing BepCui mesh and pot. Add only cooking state visuals,
        // aligned to the wood opening near the stove base.
        Vector3 flamePosition = new Vector3(0f,
            Mathf.Max(0.12f, stoveBounds.min.y - transform.position.y + 0.12f), 0f);
        fire = AddPart("LuaBanhChung", PrimitiveType.Sphere, flamePosition,
            new Vector3(0.35f, 0.24f, 0.20f), new Color(1f, 0.32f, 0.03f));
        steam = AddPart("HoiNuocBanhChung", PrimitiveType.Sphere,
            new Vector3(0f, stoveBounds.max.y - transform.position.y + 0.24f, 0f),
            new Vector3(0.32f, 0.14f, 0.28f), new Color(0.78f, 0.83f, 0.80f));
    }

    private GameObject AddPart(string title, PrimitiveType shape, Vector3 position,
        Vector3 scale, Color color)
    {
        var part = GameObject.CreatePrimitive(shape);
        part.name = title;
        part.transform.SetParent(visualRoot, false);
        part.transform.localPosition = position;
        part.transform.localScale = scale;
        var collider = part.GetComponent<Collider>();
        if (collider != null) collider.enabled = false;
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        if (shader != null)
        {
            var material = new Material(shader) { color = color };
            part.GetComponent<Renderer>().material = material;
        }
        return part;
    }

    private void Start()
    {
        BanhChungWorkstation.SyncFromSavedState();
        Refresh();
        wasCooked = BanhChungWorkstation.CakesCooked;
    }

    private void Update()
    {
        if (Time.unscaledTime < nextRefresh) return;
        nextRefresh = Time.unscaledTime + 0.5f;
        Refresh();
        bool cooked = BanhChungWorkstation.CakesCooked;
        if (cooked && !wasCooked)
            InventoryUI.Instance?.ShowToast(null, "Bánh chưng đã chín! Hãy quay lại nồi vớt bánh.");
        wasCooked = cooked;
    }

    private void Refresh()
    {
        bool lit = BanhChungWorkstation.FireLit;
        if (fire != null) fire.SetActive(lit);
        if (steam != null) steam.SetActive(lit && BanhChungWorkstation.CakesCooked);
        int count = BanhChungWorkstation.CakesInPot;
        if (count != shownCakeCount)
        {
            shownCakeCount = count;
            if (cakes != null) Destroy(cakes);
            cakes = new GameObject("BanhTrongNoi");
            cakes.transform.SetParent(visualRoot, false);
            ShowCakes(cakes.transform, count, true);
        }
        int retrieved = BanhChungWorkstation.CakesRetrieved;
        if (retrieved == shownRetrievedCount) return;
        shownRetrievedCount = retrieved;
        if (retrievedCakes != null) Destroy(retrievedCakes);
        retrievedCakes = new GameObject("BanhDaVot");
        retrievedCakes.transform.SetParent(visualRoot, false);
        ShowCakes(retrievedCakes.transform, retrieved, false);
    }

    private void ShowCakes(Transform parent, int count, bool inPot)
    {
        if (cakePrefab == null) return;
        for (int i = 0; i < count; i++)
        {
            var cake = Instantiate(cakePrefab, parent, false);
            cake.name = inPot ? "BanhTrongNoi_" + (i + 1) : "BanhDaVot_" + (i + 1);
            cake.transform.localPosition = inPot
                ? new Vector3((i % 3 - 1) * 0.22f, 0.98f + (i / 3) * 0.07f,
                    (i / 3 - 0.3f) * 0.20f)
                : new Vector3((i % 2 - 0.5f) * 0.26f, 0.20f + (i / 2) * 0.08f,
                    -1.0f + (i / 2 - 1) * 0.20f);
            cake.transform.localRotation = Quaternion.Euler(0f, 25f * i, 0f);
            foreach (var collider in cake.GetComponentsInChildren<Collider>(true))
                collider.enabled = false;
            foreach (var interaction in cake.GetComponentsInChildren<Interactable>(true))
                interaction.enabled = false;
        }
    }

    public override string GetPrompt()
    {
        if (QuestManager.Instance.IsCompleted(WovenMatQuestState.QuestId))
            return "Nồi bánh đã hoàn thành";
        if (!QuestManager.Instance.IsActive(WovenMatQuestState.QuestId))
            return "Nồi bánh chưa mở nhiệm vụ";
        if (BanhChungWorkstation.IsHoldingCake)
            return "Đặt bánh vào nồi (" + BanhChungWorkstation.CakesInPot + "/5)";
        if (!BanhChungWorkstation.FireLit)
            return BanhChungWorkstation.CakesInPot == BanhChungRecipe.CakesForQuest
                ? (DayNightManager.Instance.Day == DayNightManager.LastDay &&
                   DayNightManager.Instance.Minutes >= DayNightManager.MinutesPerDay - 12f * 60f - 1f
                    ? "Luộc 12 giờ sẽ không kịp giao thừa"
                    : "Nhóm lửa luộc bánh (12 giờ)")
                : "Nồi bánh (" + BanhChungWorkstation.CakesInPot + "/5)";
        if (BanhChungWorkstation.CakesCooked && BanhChungWorkstation.CakesRetrieved == 5)
            return "Đã vớt đủ bánh chưng";
        if (BanhChungWorkstation.CakesCooked)
            return "Vớt bánh chín (" + BanhChungWorkstation.CakesRetrieved + "/5)";
        int minutes = Mathf.CeilToInt(BanhChungWorkstation.CookingRemainingMinutes);
        return "Bánh đang luộc: còn " + (minutes / 60) + " giờ " + (minutes % 60) + " phút";
    }

    public override void Interact(GameObject player)
    {
        if (player == null || player.GetComponent<PlayerSeating>()?.IsSitting == true ||
            !QuestManager.Instance.IsActive(WovenMatQuestState.QuestId)) return;
        if (BanhChungWorkstation.IsHoldingCake)
        {
            if (BanhChungWorkstation.TryPlaceInPot())
                InventoryUI.Instance?.ShowToast(null,
                    "Đã đặt " + BanhChungWorkstation.CakesInPot + "/5 bánh vào nồi");
        }
        else if (!BanhChungWorkstation.FireLit &&
                 BanhChungWorkstation.CakesInPot == BanhChungRecipe.CakesForQuest)
        {
            if (BanhChungWorkstation.TryLightFire())
                InventoryUI.Instance?.ShowToast(null, "Đã nhóm lửa. Bánh sẽ chín sau 12 giờ trong game.");
        }
        else if (BanhChungWorkstation.CakesCooked && BanhChungWorkstation.CakesRetrieved < 5)
        {
            if (BanhChungWorkstation.TryRetrieveCake())
                InventoryUI.Instance?.ShowToast(null,
                    "Đã vớt " + BanhChungWorkstation.CakesRetrieved + "/5 bánh chưng");
        }
        Refresh();
    }
}
