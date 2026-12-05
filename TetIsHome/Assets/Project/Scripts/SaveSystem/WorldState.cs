using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

[Serializable]
public class WorldObjectState
{
    public string persistentId;
    public string scenePath;
    // Typed payloads allow doors/chests to be added without reusing pickup fields.
    public string stateType;
    public string json;
}

[Serializable]
public class WorldStateSaveData
{
    public int version = 1;
    public List<WorldObjectState> objects = new List<WorldObjectState>();
}

[Serializable]
public class PickupWorldState
{
    public int remainingQuantity = -1;
}

public static class WorldState
{
    public const string SaveKey = "world_state";
    private const string PickupType = "pickup.v1";
    private static bool loaded;
    private static bool available;
    private static Dictionary<string, WorldObjectState> states = new Dictionary<string, WorldObjectState>();
    private static readonly Dictionary<string, PickupItem> owners = new Dictionary<string, PickupItem>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Hook()
    {
        loaded = false;
        available = false;
        states = new Dictionary<string, WorldObjectState>();
        owners.Clear();
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static IEnumerable<PickupItem> Pickups(Scene scene)
    {
        foreach (var root in scene.GetRootGameObjects())
            foreach (var pickup in root.GetComponentsInChildren<PickupItem>(true))
                yield return pickup;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        foreach (var pickup in Pickups(scene)) pickup.ApplyWorldState();
    }

    public static void PrepareContinue()
    {
        loaded = false;
        EnsureLoaded();
        for (int i = 0; i < SceneManager.sceneCount; i++)
            foreach (var pickup in Pickups(SceneManager.GetSceneAt(i))) pickup.ApplyWorldState();
    }

    public static void ResetForNewGame()
    {
        states.Clear();
        loaded = available = true;
        for (int i = 0; i < SceneManager.sceneCount; i++)
            foreach (var pickup in Pickups(SceneManager.GetSceneAt(i))) pickup.ResetWorldState();
    }

    private static bool EnsureLoaded()
    {
        if (loaded) return available;
        loaded = true;
        available = false;
        states.Clear();
        // If replacement is temporarily blocked, TryLoad still reads the committed
        // snapshot from the journal. SaveBatch refuses a new batch until recovery.
        SaveSystem.RecoverPendingWrites();
        if (!SaveSystem.Exists(SaveKey)) return available = true;
        if (!SaveSystem.TryLoad(SaveKey, out WorldStateSaveData data,
                () => new WorldStateSaveData { version = -1, objects = null }) ||
            data.version != 1 || data.objects == null)
        {
            Debug.LogError("world_state.json khong hop le; giu file cu va tam dung nhat do de tranh nhat trung.");
            return false;
        }
        foreach (var state in data.objects)
        {
            if (state == null || string.IsNullOrWhiteSpace(state.persistentId) ||
                string.IsNullOrWhiteSpace(state.stateType) || string.IsNullOrEmpty(state.json) ||
                states.ContainsKey(state.persistentId))
            {
                states.Clear();
                Debug.LogError("World State co ID thieu/trung hoac payload loi; khong ghi de du lieu cu.");
                return false;
            }
            if (state.stateType == PickupType)
            {
                try
                {
                    var pickup = new PickupWorldState();
                    JsonUtility.FromJsonOverwrite(state.json, pickup);
                    if (pickup.remainingQuantity < 0) throw new FormatException();
                }
                catch
                {
                    states.Clear();
                    Debug.LogError("Trang thai pickup bi loi; giu nguyen world_state.json.");
                    return false;
                }
            }
            states.Add(state.persistentId, state);
        }
        return available = true;
    }

    public static bool Register(PickupItem pickup)
    {
        string id = pickup.PersistentId;
        if (string.IsNullOrWhiteSpace(id))
        {
            Debug.LogError("Pickup thieu Persistent ID: " + pickup.name + ". Luu scene va vao Play/build lai de tu cap ID.", pickup);
            return false;
        }
        if (owners.TryGetValue(id, out var other) && other != null && other != pickup)
        {
            Debug.LogError("Trung Persistent ID giua pickup: " + other.name + " / " + pickup.name + ". Khong cho nhat ban trung ID.", pickup);
            return false;
        }
        owners[id] = pickup;
        return true;
    }

    public static void Unregister(PickupItem pickup)
    {
        if (!string.IsNullOrEmpty(pickup.PersistentId) &&
            owners.TryGetValue(pickup.PersistentId, out var owner) && owner == pickup)
            owners.Remove(pickup.PersistentId);
    }

    public static bool TryGetRemaining(PickupItem pickup, int original, out int remaining)
    {
        remaining = original;
        if (!Register(pickup) || !EnsureLoaded()) return false;
        if (!states.TryGetValue(pickup.PersistentId, out var state)) return true;
        if (state.stateType != PickupType) return false;
        var data = new PickupWorldState();
        JsonUtility.FromJsonOverwrite(state.json, data);
        remaining = Mathf.Clamp(data.remainingQuantity, 0, original);
        return true;
    }

    public static bool CommitPickup(PickupItem pickup, int remaining, InventorySaveData inventory)
    {
        if (remaining < 0 || !Register(pickup) || !EnsureLoaded()) return false;
        var record = new WorldObjectState
        {
            persistentId = pickup.PersistentId,
            scenePath = pickup.gameObject.scene.path,
            stateType = PickupType,
            json = JsonUtility.ToJson(new PickupWorldState { remainingQuantity = remaining })
        };
        var candidate = new Dictionary<string, WorldObjectState>(states);
        candidate[record.persistentId] = record;
        var snapshot = new WorldStateSaveData();
        snapshot.objects.AddRange(candidate.Values);
        snapshot.objects.Sort((a, b) => string.CompareOrdinal(a.persistentId, b.persistentId));
        if (!SaveSystem.SaveBatch(SaveFileWrite.Create(InventoryManager.SaveKey, inventory),
                SaveFileWrite.Create(SaveKey, snapshot))) return false;
        states = candidate;
        return true;
    }
}
