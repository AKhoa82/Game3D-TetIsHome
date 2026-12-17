using System;
using UnityEngine;

/// <summary>A permanent wild leaf bush. Each harvest gives 1-3 raw leaves and regrows in 3-4 minutes.</summary>
[RequireComponent(typeof(Collider))]
public sealed class RegrowingDongLeafBush : Interactable
{
    [Serializable]
    private class BushSave
    {
        public int version = 1;
        public long readyAtUtcTicks;
    }

    [SerializeField] private string persistentId;
    [SerializeField] private Renderer[] leafRenderers;
    [SerializeField, Min(1)] private int minLeaves = 1;
    [SerializeField, Min(1)] private int maxLeaves = 3;
    [SerializeField, Min(1)] private int minRegrowSeconds = 180;
    [SerializeField, Min(1)] private int maxRegrowSeconds = 240;

    private long readyAtUtcTicks;
    private bool loaded;
    private bool collecting;
    private bool visibleLeaves;

    private string SaveKey => "dong_bush_" + persistentId;
    private bool IsReady => DateTime.UtcNow.Ticks >= readyAtUtcTicks;

    private void Awake()
    {
        // Repair bushes saved with the old, inverted leaf layout when playing
        // a scene that has not yet been resaved by the editor.
        if (Application.isPlaying && transform.Find("Stalks") != null)
        {
            var assets = Resources.Load<BeeLeafWorldAssets>("World/BeeLeafWorldAssets");
            if (assets != null && assets.dongLeafVisualPrefab != null &&
                name.StartsWith("DongLeaf_Bush_", StringComparison.Ordinal) &&
                int.TryParse(name.Substring("DongLeaf_Bush_".Length), out int number))
                BeeLeafWorldBootstrap.RebuildBushVisuals(this, assets.dongLeafVisualPrefab, number - 1);
        }
        if (!string.IsNullOrWhiteSpace(persistentId))
        {
            Load();
            RefreshVisual();
        }
    }

    private void Update()
    {
        if (visibleLeaves != IsReady) RefreshVisual();
    }

    private void Load()
    {
        if (loaded) return;
        loaded = true;
        if (string.IsNullOrWhiteSpace(persistentId))
        {
            Debug.LogError("Bụi lá dong thiếu Persistent ID: " + name, this);
            return;
        }
        if (SaveSystem.TryLoad(SaveKey, out BushSave saved) && saved.version == 1)
            readyAtUtcTicks = saved.readyAtUtcTicks;
    }

    public override string GetPrompt()
    {
        if (IsReady) return "Hái lá dong";
        long seconds = Math.Max(1, (readyAtUtcTicks - DateTime.UtcNow.Ticks +
            TimeSpan.TicksPerSecond - 1) / TimeSpan.TicksPerSecond);
        return $"Lá dong đang mọc lại ({seconds / 60}:{seconds % 60:00})";
    }

    public override void Interact(GameObject player)
    {
        if (!isActiveAndEnabled || player == null || collecting || !IsReady ||
            InventoryManager.Instance == null || string.IsNullOrWhiteSpace(persistentId)) return;

        collecting = true;
        try
        {
            int count = UnityEngine.Random.Range(minLeaves, maxLeaves + 1);
            int regrow = UnityEngine.Random.Range(minRegrowSeconds, maxRegrowSeconds + 1);
            long next = DateTime.UtcNow.AddSeconds(regrow).Ticks;
            int received = InventoryManager.Instance.AddAndPersist("dong_leaf", count, "Lá dong",
                (inventory, added) => SaveSystem.SaveBatch(
                    SaveFileWrite.Create(InventoryManager.SaveKey, inventory),
                    SaveFileWrite.Create(SaveKey, new BushSave { readyAtUtcTicks = next })));
            if (received <= 0) return;
            WorldStimulus.Emit(transform.position, 5f, WorldStimulus.Kind.Disturbance, player);
            readyAtUtcTicks = next;
            RefreshVisual();
        }
        finally { collecting = false; }
    }

    private void RefreshVisual()
    {
        visibleLeaves = IsReady;
        if (leafRenderers == null) return;
        foreach (var leaf in leafRenderers)
        {
            if (leaf == null) continue;
            bool permanent = false;
            for (Transform part = leaf.transform; part != null && part != transform; part = part.parent)
                if (part.name == "Leaf_0" || part.name == "Leaf_1" ||
                    part.name == "Leaf_2" || part.name == "Leaf_3" ||
                    part.name == "Leaf_4" || part.name == "Leaf_5") permanent = true;
            leaf.enabled = visibleLeaves || permanent;
        }
    }

    public void Configure(string id, Renderer[] leaves)
    {
        persistentId = id;
        leafRenderers = leaves;
        if (!Application.isPlaying) return;
        loaded = false;
        Load();
        RefreshVisual();
    }

    public void ResetForNewGame()
    {
        readyAtUtcTicks = 0;
        RefreshVisual();
    }
}
