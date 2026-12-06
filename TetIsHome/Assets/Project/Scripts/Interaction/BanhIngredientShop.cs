using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>One market crate sells a replacement portion for a spoiled cake.</summary>
public class BanhIngredientShop : Interactable
{
    private string itemId;
    private TextMesh label;

    public void Initialize(string id, Color color)
    {
        itemId = id;
        var renderer = GetComponent<Renderer>();
        if (renderer != null)
            renderer.material.color = color;

        var textObject = new GameObject("PriceLabel");
        textObject.transform.SetParent(transform, false);
        textObject.transform.localPosition = new Vector3(0f, 0.8f, 0f);
        label = textObject.AddComponent<TextMesh>();
        label.anchor = TextAnchor.MiddleCenter;
        label.alignment = TextAlignment.Center;
        label.fontSize = 40;
        label.characterSize = 0.025f;
        label.color = Color.white;
        ItemData item = ItemDatabase.Get(itemId);
        label.text = item.DisplayName + "\n" + item.price + " xu";
    }

    private void LateUpdate()
    {
        if (label != null && Camera.main != null)
            label.transform.rotation = Quaternion.LookRotation(
                Camera.main.transform.position - label.transform.position);
    }

    public override string GetPrompt()
    {
        ItemData item = ItemDatabase.Get(itemId);
        return "Mua 1 " + item.DisplayName + " (" + item.price + " xu)";
    }

    public override void Interact(GameObject player)
    {
        if (player == null || !isActiveAndEnabled)
            return;

        ItemData item = ItemDatabase.Get(itemId);
        int price = item.price;
        if (price <= 0)
            return;
        if (GameSession.Instance.Coins < price)
        {
            InventoryUI.Instance?.ShowToast(null, "Không đủ tiền mua " + item.DisplayName);
            return;
        }
        if (InventoryManager.Instance.Add(item, 1) != 1)
            return;

        GameSession.Instance.AddCoins(-price);
        InventoryManager.Instance.SaveToDisk();
        GameSession.Instance.SaveToDisk();
        InventoryUI.Instance?.HoldIngredient(itemId);
        InventoryUI.Instance?.ShowToast(item, "Đã mua " + item.DisplayName + " (-" + price + " xu)");
    }

    // Tat he thong ban nguyen lieu cu.
    // Da duoc thay the bang ShopNPC va ShopUI.

    // [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void RegisterMarket()
    {
        SceneManager.sceneLoaded += HandleSceneLoaded;
        AddMarketCrates();
    }

    private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode) => AddMarketCrates();

    private static void AddMarketCrates()
    {
        if (SceneManager.GetActiveScene().name != "MapCho" ||
            GameObject.Find("BanhChungIngredientShop") != null)
            return;

        var vendor = GameObject.Find("Quest NPC - Traditional Goods");
        if (vendor == null)
        {
            Debug.LogWarning("Không tìm thấy điểm bán đồ truyền thống trong chợ.");
            return;
        }

        var root = new GameObject("BanhChungIngredientShop");
        root.transform.position = vendor.transform.position + vendor.transform.right * 1.8f;

        string[] ids = { "dong_leaf", "gao_nep", "dau_xanh", "thit_ba_chi" };
        Color[] colors =
        {
            new Color(0.25f, 0.48f, 0.22f), new Color(0.83f, 0.75f, 0.55f),
            new Color(0.75f, 0.69f, 0.30f), new Color(0.61f, 0.36f, 0.34f)
        };
        for (int i = 0; i < ids.Length; i++)
        {
            var crate = GameObject.CreatePrimitive(PrimitiveType.Cube);
            crate.name = "Mua_" + ids[i];
            crate.transform.SetParent(root.transform, false);
            crate.transform.localPosition = new Vector3(0f, 0.25f, -1.2f + i * 0.8f);
            crate.transform.localScale = new Vector3(0.55f, 0.5f, 0.55f);
            crate.AddComponent<BanhIngredientShop>().Initialize(ids[i], colors[i]);
        }
    }
}
