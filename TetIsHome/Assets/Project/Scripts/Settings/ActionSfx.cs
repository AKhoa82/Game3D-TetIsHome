using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Tieng hanh dong dung chung cho ca game (danh, ne, quet nha, so che, mo cua, ong, chuot, hoi thoai...).
/// Moi script chi can MOT dong:
///     ActionSfx.Play(ActionSound.Sweep);                       // tieng 2D (nghe ro nhu nhau, vd UI / nguoi choi)
///     ActionSfx.PlayAt(ActionSound.EnemyHit, transform.position); // tieng 3D (xa thi nho dan)
///
/// File am thanh: Resources/Audio/Actions/{TenAmThanh}.ogg|.wav|.mp3 (ten = ten trong enum ActionSound).
/// Nhieu bien the cho do nham chan: {Ten}_1, {Ten}_2, ... -> moi lan phat chon ngau nhien.
/// Chua co file -> im lang (canh bao 1 lan trong Console), game van chay binh thuong.
/// Am luong theo thanh "Hieu ung am thanh" trong Cai dat.
/// </summary>
public enum ActionSound
{
    // Chien dau (nguoi choi)
    LightAttack,
    HeavyAttack,
    WeaponSwing,
    Dodge,
    Block,
    // Trung don
    HitFlesh,
    EnemyHit,
    EnemyDeath,
    // Nguoi choi
    Jump,
    Land,
    PlayerHurt,
    PlayerDeath,
    Respawn,
    Sit,
    // Don nha
    Sweep,
    Wipe,
    // So che nguyen lieu
    WashIngredient,
    Soak,
    DrainSoaked,
    WipeLeaf,
    Marinate,
    // Goi banh
    TakeIngredient,
    PlaceIngredient,
    WrapCake,
    MatUnroll,
    MatRoll,
    // Tuong tac khac
    DoorOpen,
    DoorClose,
    LanternHang,
    HarvestLeaf,
    FeedDog,
    TrapPlace,
    TrapSnap,
    // Ke dich
    BeeBuzz,
    BeeSting,
    RatSqueak,
    RatAttack,
    // Shop
    ShopBuy,
    ShopFail,
    // Hoi thoai / NPC (Linh)
    DialogueOpen,
    DialogueNext,
    DialogueChoice,
    CalligraphyBrush,
    // Ngay / dem (Linh)
    DuskWarning,
    DaySummary,
    Rooster
}

public static class ActionSfx
{
    public const string Folder = "Audio/Actions";

    private static Dictionary<ActionSound, AudioClip[]> clips;
    private static readonly HashSet<ActionSound> warned = new HashSet<ActionSound>();
    private static readonly float[] lastPlayed = new float[Enum.GetValues(typeof(ActionSound)).Length];
    private static ActionSfxHost host;

    /// <summary>Am luong goc tung tieng (truoc thanh am luong SFX). Mac dinh 0.8.</summary>
    public static float BaseVolume(ActionSound sound)
    {
        switch (sound)
        {
            case ActionSound.DialogueNext: return 0.35f;
            case ActionSound.DialogueOpen:
            case ActionSound.DialogueChoice: return 0.5f;
            case ActionSound.BeeBuzz: return 0.55f;
            case ActionSound.Sweep:
            case ActionSound.Wipe:
            case ActionSound.WipeLeaf: return 0.6f;
            case ActionSound.Rooster: return 0.7f;
            default: return 0.8f;
        }
    }

    /// <summary>Tieng 2D: nghe nhu nhau o moi noi (hanh dong cua chinh nguoi choi, UI).</summary>
    public static void Play(ActionSound sound, float volumeScale = 1f) => PlayInternal(sound, null, volumeScale);

    /// <summary>Tieng 3D tai mot vi tri: cang xa camera cang nho (ke dich, NPC, do vat).</summary>
    public static void PlayAt(ActionSound sound, Vector3 position, float volumeScale = 1f) =>
        PlayInternal(sound, position, volumeScale);

    /// <summary>Da co file cho tieng nay chua (dung de test / kiem tra).</summary>
    public static bool HasClip(ActionSound sound) => GetClips(sound).Length > 0;

    /// <summary>Ten file goc (khong duoi) cua mot file am thanh -> tieng tuong ung. "Sweep_2" -> Sweep.</summary>
    public static bool TryParseClipName(string fileName, out ActionSound sound)
    {
        string name = fileName;
        int underscore = name.LastIndexOf('_');
        if (underscore > 0 && int.TryParse(name.Substring(underscore + 1), out _))
            name = name.Substring(0, underscore);
        sound = default;
        if (name.Length == 0 || !char.IsLetter(name[0]))
            return false; // Enum.TryParse nhan ca chuoi so ("3")
        return Enum.TryParse(name, false, out sound) && Enum.IsDefined(typeof(ActionSound), sound);
    }

    private static void PlayInternal(ActionSound sound, Vector3? position, float volumeScale)
    {
        if (!Application.isPlaying)
            return;

        // Cung mot tieng 2 lan trong 50 ms (vd 2 script cung bao) -> 1 lan
        float now = Time.unscaledTime;
        int index = (int)sound;
        if (now - lastPlayed[index] < 0.05f && lastPlayed[index] > 0f)
            return;

        var variants = GetClips(sound);
        if (variants.Length == 0)
            return;

        lastPlayed[index] = now;
        var clip = variants[UnityEngine.Random.Range(0, variants.Length)];
        float volume = BaseVolume(sound) * Mathf.Max(0f, volumeScale) * GameSettings.GetVolume(AudioChannel.Sfx);
        float pitch = UnityEngine.Random.Range(0.95f, 1.05f);
        EnsureHost().Play(clip, volume, pitch, position);
    }

    private static AudioClip[] GetClips(ActionSound sound)
    {
        if (clips == null)
            LoadAll();
        if (clips.TryGetValue(sound, out var list))
            return list;

        if (warned.Add(sound))
            Debug.LogWarning("[ActionSfx] Chua co file Resources/" + Folder + "/" + sound + " (tieng nay dang im)");
        return Array.Empty<AudioClip>();
    }

    private static void LoadAll()
    {
        var grouped = new Dictionary<ActionSound, List<AudioClip>>();
        foreach (var clip in Resources.LoadAll<AudioClip>(Folder))
        {
            if (clip == null || !TryParseClipName(clip.name, out var sound))
            {
                if (clip != null)
                    Debug.LogWarning("[ActionSfx] File '" + clip.name + "' khong khop ten nao trong ActionSound -> bo qua");
                continue;
            }
            if (!grouped.TryGetValue(sound, out var list))
                grouped[sound] = list = new List<AudioClip>();
            list.Add(clip);
        }

        clips = new Dictionary<ActionSound, AudioClip[]>();
        foreach (var pair in grouped)
            clips[pair.Key] = pair.Value.ToArray();
    }

    private static ActionSfxHost EnsureHost()
    {
        if (host == null)
        {
            var go = new GameObject("ActionSfx");
            UnityEngine.Object.DontDestroyOnLoad(go);
            host = go.AddComponent<ActionSfxHost>();
        }
        return host;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        clips = null;
        warned.Clear();
        Array.Clear(lastPlayed, 0, lastPlayed.Length);
        host = null;
    }
}

/// <summary>Giu cac AudioSource cua ActionSfx (2D + 3D), xoay vong de nhieu tieng chong len nhau duoc.</summary>
public class ActionSfxHost : MonoBehaviour
{
    private const int PoolSize = 12;
    private const float MinDistance = 2f;
    private const float MaxDistance = 30f;

    private readonly AudioSource[] pool = new AudioSource[PoolSize];
    private int next;

    private void Awake()
    {
        for (int i = 0; i < PoolSize; i++)
        {
            var child = new GameObject("Action Sfx " + i);
            child.transform.SetParent(transform, false);
            // GameSettings khong quan nguon nay: am luong da nhan san luc phat
            child.AddComponent<AudioChannelTag>().Configure(AudioChannel.Sfx, true);
            var source = child.GetComponent<AudioSource>();
            source.playOnAwake = false;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = MinDistance;
            source.maxDistance = MaxDistance;
            source.dopplerLevel = 0f;
            pool[i] = source;
        }
    }

    public void Play(AudioClip clip, float volume, float pitch, Vector3? position)
    {
        // Uu tien nguon dang ranh; het thi dung nguon cu nhat
        AudioSource source = null;
        for (int i = 0; i < PoolSize && source == null; i++)
        {
            var candidate = pool[(next + i) % PoolSize];
            if (!candidate.isPlaying)
                source = candidate;
        }
        if (source == null)
            source = pool[next];
        next = (Array.IndexOf(pool, source) + 1) % PoolSize;

        source.Stop();
        source.clip = clip;
        source.volume = volume;
        source.pitch = pitch;
        if (position.HasValue)
        {
            source.transform.position = position.Value;
            source.spatialBlend = 1f;
        }
        else
        {
            source.transform.localPosition = Vector3.zero;
            source.spatialBlend = 0f;
        }
        source.Play();
    }
}
