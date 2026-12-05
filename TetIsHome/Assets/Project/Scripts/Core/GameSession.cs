using System;
using UnityEngine;
using UnityEngine.SceneManagement;

[Serializable]
public class SessionSaveData
{
    // Sentinels let loading reject missing fields instead of treating them as zero.
    public int version = -1;
    public int health = -1;
    public int stamina = -1;
    public int coins = -1;
}

public class GameSession : MonoBehaviour
{
    public const string SaveKey = "session";
    private const float SaveInterval = 1f;
    private static GameSession instance;
    private bool dirty;
    private float nextSaveAt;

    public static GameSession Instance
    {
        get
        {
            if (instance == null)
            {
                GameObject obj = new GameObject("GameSession");
                instance = obj.AddComponent<GameSession>();
            }

            return instance;
        }
    }

    // Du lieu Player duoc giu xuyen Scene
    public int MaxHealth { get; private set; } = 100;
    public int Health { get; private set; } = 100;

    public int MaxStamina { get; private set; } = 100;
    public int Stamina { get; private set; } = 100;

    public int Coins { get; private set; } = 0;

    // Diem xuat hien trong Scene tiep theo
    public string NextSpawnId { get; private set; } = "";

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        if (Application.isPlaying)
        {
            DontDestroyOnLoad(gameObject);
            LoadFromDisk();
        }

        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDestroy()
    {
        if (instance == this)
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            instance = null;
        }
    }

    public void TakeDamage(int amount)
    {
        int before = Health;
        Health = Mathf.Clamp(
            Health - Mathf.Max(0, amount), 0, MaxHealth);
        if (Health != before) MarkDirty();
    }

    public void Heal(int amount)
    {
        int before = Health;
        Health = (int)Math.Min(MaxHealth, (long)Health + Mathf.Max(0, amount));
        if (Health != before) MarkDirty();
    }

    public void UseStamina(int amount)
    {
        int before = Stamina;
        Stamina = Mathf.Clamp(
            Stamina - Mathf.Max(0, amount), 0, MaxStamina);
        if (Stamina != before) MarkDirty();
    }

    public void RestoreStamina(int amount)
    {
        int before = Stamina;
        Stamina = (int)Math.Min(MaxStamina, (long)Stamina + Mathf.Max(0, amount));
        if (Stamina != before) MarkDirty();
    }

    public void AddCoins(int amount)
    {
        int before = Coins;
        Coins = (int)Math.Max(0L, Math.Min(int.MaxValue, (long)Coins + amount));
        if (Coins != before) MarkDirty();
    }

    public void SetNextSpawn(string spawnId)
    {
        // ScenePortal calls this immediately before loading the destination scene.
        SaveToDisk();
        NextSpawnId = spawnId;
    }

    private void MarkDirty()
    {
        // Do not postpone indefinitely while stamina changes every frame.
        if (!dirty) nextSaveAt = Time.unscaledTime + SaveInterval;
        dirty = true;
    }

    private void LateUpdate()
    {
        if (!dirty || Time.unscaledTime < nextSaveAt) return;
        SaveToDisk();
    }

    public bool SaveToDisk()
    {
        // Runtime HP stays at zero for Respawn. A loaded session must be alive.
        bool dead = Health <= 0;
        var data = new SessionSaveData
        {
            version = 1,
            health = dead ? MaxHealth : Health,
            stamina = dead ? MaxStamina : Stamina,
            coins = Coins
        };
        if (!SaveSystem.Save(SaveKey, data))
        {
            dirty = true;
            nextSaveAt = Time.unscaledTime + SaveInterval;
            return false;
        }
        dirty = false;
        return true;
    }

    public bool LoadFromDisk()
    {
        Health = MaxHealth;
        Stamina = MaxStamina;
        Coins = 0;
        dirty = false;
        nextSaveAt = 0f;

        if (!SaveSystem.TryLoad(SaveKey, out SessionSaveData data, () => new SessionSaveData()))
            return false;
        if (data.version != 1 || data.health < 0 || data.stamina < 0 || data.coins < 0)
        {
            Debug.LogWarning("Du lieu session khong hop le; su dung HP/Stamina/Coins mac dinh.");
            return false;
        }

        Health = data.health == 0 ? MaxHealth : Mathf.Clamp(data.health, 1, MaxHealth);
        Stamina = data.health == 0 ? MaxStamina : Mathf.Clamp(data.stamina, 0, MaxStamina);
        Coins = data.coins;
        return true;
    }

    public static void RestoreForContinue()
    {
        if (instance == null)
        {
            // Creating the runtime singleton loads the save in Awake.
            var session = Instance;
            if (!Application.isPlaying) session.LoadFromDisk();
            return;
        }
        instance.NextSpawnId = "";
        if (instance.dirty && !instance.SaveToDisk()) return;
        instance.LoadFromDisk();
    }

    public static void ResetForNewGame()
    {
        if (instance != null)
        {
            instance.Health = instance.MaxHealth;
            instance.Stamina = instance.MaxStamina;
            instance.Coins = 0;
            instance.NextSpawnId = "";
            instance.dirty = false;
            instance.nextSaveAt = 0f;
        }
        SaveSystem.Delete(SaveKey);
    }

    private void OnApplicationQuit()
    {
        if (instance == this) SaveToDisk();
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused && instance == this) SaveToDisk();
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (string.IsNullOrEmpty(NextSpawnId))
            return;

        SceneSpawnPoint targetPoint = null;

        foreach (var point in FindObjectsByType<SceneSpawnPoint>(
                     FindObjectsSortMode.None))
        {
            if (point.gameObject.scene == scene &&
                point.SpawnId == NextSpawnId)
            {
                targetPoint = point;
                break;
            }
        }

        if (targetPoint == null)
        {
            Debug.LogWarning(
                "Khong tim thay SpawnPoint: " + NextSpawnId);
            NextSpawnId = "";
            return;
        }

        PlayerMovement player = null;

        foreach (var p in FindObjectsByType<PlayerMovement>(
                     FindObjectsSortMode.None))
        {
            if (p.gameObject.scene == scene)
            {
                player = p;
                break;
            }
        }

        if (player == null)
        {
            Debug.LogWarning("Scene moi chua co PlayerRoot!");
            NextSpawnId = "";
            return;
        }

        CharacterController controller =
            player.GetComponent<CharacterController>();

        if (controller != null)
            controller.enabled = false;

        player.transform.SetPositionAndRotation(
            targetPoint.transform.position,
            targetPoint.transform.rotation);

        if (controller != null)
            controller.enabled = true;

        Debug.Log("Da chuyen den: " + NextSpawnId);

        NextSpawnId = "";
    }
}
