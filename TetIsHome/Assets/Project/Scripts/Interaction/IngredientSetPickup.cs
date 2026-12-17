using System;
using UnityEngine;

/// <summary>The four cake ingredients move together from grandma's kitchen to the mat.</summary>
[RequireComponent(typeof(BoxCollider))]
public class IngredientSetPickup : Interactable
{
    public const string ItemId = "bo_nguyen_lieu_banh_chung";
    private const string SaveKey = "banh_chung_ingredient_set";
    private const float MatOverlap = 0.12f;

    private enum Stage { InKitchen, Carried, Placed }

    [Serializable]
    private class SaveData { public Stage stage; }

    private static IngredientSetPickup current;
    private BoxCollider pickupCollider;
    private Stage stage;
    private Transform kitchenParent;
    private Vector3 kitchenPosition;
    private Quaternion kitchenRotation;
    private Vector3[] kitchenChildPositions;
    private Quaternion[] kitchenChildRotations;

    public static bool CanPlaceOnMat => current != null && current.stage == Stage.Carried &&
        WovenMatQuestState.Current == WovenMatQuestState.Stage.LaidOut &&
        InventoryManager.Instance.Has(ItemId);

    public static bool IsPlaced => current != null && current.stage == Stage.Placed;
    public static bool IsCarried => current != null && current.stage == Stage.Carried;

    public static bool IsKitchenSet(IngredientSetPickup set) =>
        set != null && set.stage == Stage.InKitchen && set.isActiveAndEnabled;

    private static bool HasPreparedIngredient =>
        IngredientPreparationState.Prepared("dong_leaf") > 0 ||
        IngredientPreparationState.Prepared("gao_nep") > 0 ||
        IngredientPreparationState.Prepared("dau_xanh") > 0 ||
        IngredientPreparationState.Prepared("thit_ba_chi") > 0;

    private void Awake()
    {
        current = this;
        kitchenParent = transform.parent;
        kitchenPosition = transform.position;
        kitchenRotation = transform.rotation;
        kitchenChildPositions = new Vector3[transform.childCount];
        kitchenChildRotations = new Quaternion[transform.childCount];
        for (int i = 0; i < transform.childCount; i++)
        {
            kitchenChildPositions[i] = transform.GetChild(i).localPosition;
            kitchenChildRotations[i] = transform.GetChild(i).localRotation;
        }
        pickupCollider = GetComponent<BoxCollider>();
        pickupCollider.isTrigger = false;
        FitPickupCollider();

        if (SaveSystem.TryLoad(SaveKey, out SaveData saved) &&
            saved.stage >= Stage.InKitchen && saved.stage <= Stage.Placed)
            stage = saved.stage;
        else if (InventoryManager.Instance.Has(ItemId))
            stage = Stage.Carried;

        ShowChildren(stage != Stage.Carried);
        IngredientPreparationState.OnChanged += RefreshPickupCollider;
        RefreshPickupCollider();
    }

    private void RefreshPickupCollider() =>
        pickupCollider.enabled = stage == Stage.InKitchen && HasPreparedIngredient;

    private void Start()
    {
        if (stage == Stage.Placed)
            TryRestorePlacement();
    }

    private void Update()
    {
        if (stage == Stage.Placed && transform.parent == null)
            TryRestorePlacement();
    }

    public override string GetPrompt() => "Lấy bộ nguyên liệu gói bánh";

    public override void Interact(GameObject player)
    {
        if (player == null || stage != Stage.InKitchen || BanhChungWorkstation.IsHoldingCake ||
            WovenMatQuestState.Current != WovenMatQuestState.Stage.LaidOut)
        {
            if (player != null && stage == Stage.InKitchen && InventoryUI.Instance != null)
                InventoryUI.Instance.ShowToast(null, "Trải chiếu ra sân trước khi lấy nguyên liệu");
            return;
        }

        if (!HasPreparedIngredient)
        {
            InventoryUI.Instance?.ShowToast(null, "Hãy sơ chế nguyên liệu ở bồn rửa trước");
            return;
        }

        if (InventoryManager.Instance.Add(ItemId, 1, "Bộ nguyên liệu gói bánh") != 1)
            return;

        stage = Stage.Carried;
        SaveSystem.Save(SaveKey, new SaveData { stage = stage });
        pickupCollider.enabled = false;
        ShowChildren(false);
    }

    public static bool PlaceOnMat(Transform mat)
    {
        if (!CanPlaceOnMat || mat == null ||
            !InventoryManager.Instance.Remove(ItemId, 1))
            return false;

        current.stage = Stage.Placed;
        SaveSystem.Save(SaveKey, new SaveData { stage = Stage.Placed });
        current.ArrangeAt(mat);
        return true;
    }

    public static SaveFileWrite CreateRolledWrite() =>
        SaveFileWrite.Create(SaveKey, new SaveData { stage = Stage.InKitchen });

    public static void ReturnToKitchenAfterRoll()
    {
        if (current == null) return;
        current.stage = Stage.InKitchen;
        current.transform.SetParent(current.kitchenParent, true);
        current.transform.SetPositionAndRotation(current.kitchenPosition, current.kitchenRotation);
        for (int i = 0; i < current.transform.childCount && i < current.kitchenChildPositions.Length; i++)
        {
            current.transform.GetChild(i).localPosition = current.kitchenChildPositions[i];
            current.transform.GetChild(i).localRotation = current.kitchenChildRotations[i];
        }
        current.ShowChildren(true);
        current.RefreshPickupCollider();
    }

    private void TryRestorePlacement()
    {
        var spot = FindFirstObjectByType<MatPlacementSpot>();
        if (spot != null && spot.PlacedMat != null)
            ArrangeAt(spot.PlacedMat.transform);
    }

    private void ArrangeAt(Transform mat)
    {
        transform.SetParent(mat.parent, true);
        transform.SetPositionAndRotation(mat.position, mat.rotation);
        pickupCollider.enabled = false;
        ShowChildren(true);

        var matCollider = mat.GetComponent<Collider>();
        if (matCollider == null)
            return;

        float edgeX = matCollider is BoxCollider box
            ? mat.TransformVector(Vector3.right * box.size.x * 0.5f).magnitude
            : matCollider.bounds.extents.x;
        float surfaceY = matCollider.bounds.max.y;
        float[] zPositions = { -1.24f, -0.41f, 0.41f, 1.24f };
        for (int i = 0; i < transform.childCount && i < zPositions.Length; i++)
        {
            Transform ingredient = transform.GetChild(i);
            ingredient.localRotation = Quaternion.identity;
            ingredient.localPosition = new Vector3(edgeX, 0f, zPositions[i]);

            Bounds bounds = GetVisualBounds(ingredient);
            float halfWidth = Mathf.Max(0.05f, bounds.extents.x);
            ingredient.localPosition += new Vector3(halfWidth - MatOverlap, 0f, 0f);
            ingredient.position += Vector3.up * (surfaceY - bounds.min.y);
        }
    }

    private void ShowChildren(bool visible)
    {
        for (int i = 0; i < transform.childCount; i++)
            transform.GetChild(i).gameObject.SetActive(visible);
    }

    private void FitPickupCollider()
    {
        Bounds bounds = GetVisualBounds(transform);
        pickupCollider.center = transform.InverseTransformPoint(bounds.center);
        pickupCollider.size = new Vector3(bounds.size.x + 0.1f,
            bounds.size.y + 0.1f, bounds.size.z + 0.1f);
    }

    private static Bounds GetVisualBounds(Transform root)
    {
        var renderers = root.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0)
            return new Bounds(root.position, Vector3.one * 0.2f);
        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
            bounds.Encapsulate(renderers[i].bounds);
        return bounds;
    }

    private void OnDestroy()
    {
        IngredientPreparationState.OnChanged -= RefreshPickupCollider;
        if (current == this)
            current = null;
    }
}
