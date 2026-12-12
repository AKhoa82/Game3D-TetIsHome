using System.Collections;
using UnityEngine;

/// <summary>
/// Nhac cua man ket thuc. File nam o Resources/Audio/Ending/Ending_A|B|C (mp3/ogg/wav), khong can sua scene.
/// - To dan luc mo man, lap lai neu bai ngan hon man ket thuc.
/// - Het Credits thi nho xuong (van nghe nen khi hien nut Ve man hinh chinh / Thoat).
/// - Theo thanh am luong Nhac trong Cai dat (tu quan am luong nhu nhac menu: AudioChannelTag ignoreSettings).
/// - Thieu bai B thi dung bai A cham va nho hon mot chut (nhu goi y: cung mot bai, khong khi tram hon).
/// Chay bang thoi gian that (unscaled): man ket thuc tren map co dung Time.timeScale = 0.
/// </summary>
public class EndingMusic : MonoBehaviour
{
    private const string ResourceFolder = "Audio/Ending/";
    private const float FadeInSeconds = 2.5f;
    private const float DuckSeconds = 3f;
    // Het Credits: con lai bao nhieu phan am luong
    private const float DuckLevel = 0.45f;

    private AudioSource source;
    private float baseVolume;
    private float level;
    private Coroutine fade;

    /// <summary>Tao nhac cho ket thuc; tra ve null neu chua co file nhac (man ket thuc van chay, khong tieng).</summary>
    public static EndingMusic Create(Transform parent, EndingType ending)
    {
        if (!TryGetTrack(ending, out var clip, out float volume, out float pitch))
        {
            Debug.Log("[Ending] Chua co nhac Resources/" + ResourceFolder + "Ending_" + ending + " -> chieu khong nhac");
            return null;
        }

        var go = new GameObject("Ending Music");
        go.transform.SetParent(parent, false);
        var source = go.AddComponent<AudioSource>();
        go.AddComponent<AudioChannelTag>().Configure(AudioChannel.Music, true);
        source.clip = clip;
        source.loop = true;
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        source.ignoreListenerPause = true;
        source.pitch = pitch;

        var music = go.AddComponent<EndingMusic>();
        music.source = source;
        music.baseVolume = volume;
        music.level = 0f;
        music.Apply();
        source.Play();
        music.FadeTo(1f, FadeInSeconds);
        return music;
    }

    /// <summary>Bai, am luong goc va pitch cua tung ket thuc.</summary>
    private static bool TryGetTrack(EndingType ending, out AudioClip clip, out float volume, out float pitch)
    {
        pitch = 1f;
        switch (ending)
        {
            case EndingType.A:
                volume = 0.85f;
                clip = Resources.Load<AudioClip>(ResourceFolder + "Ending_A");
                break;
            case EndingType.B:
                volume = 0.7f;
                clip = Resources.Load<AudioClip>(ResourceFolder + "Ending_B");
                if (clip == null)
                {
                    // Dung lai bai A: cham ~7% (tram va lang hon), nho hon
                    clip = Resources.Load<AudioClip>(ResourceFolder + "Ending_A");
                    pitch = 0.93f;
                }
                break;
            default:
                volume = 0.8f;
                clip = Resources.Load<AudioClip>(ResourceFolder + "Ending_C");
                break;
        }
        return clip != null;
    }

    /// <summary>Het Credits: nho xuong lam nhac nen cho man nut bam.</summary>
    public void Duck()
    {
        FadeTo(DuckLevel, DuckSeconds);
    }

    private void OnEnable()
    {
        GameSettings.AudioChanged += Apply;
    }

    private void OnDisable()
    {
        GameSettings.AudioChanged -= Apply;
    }

    private void FadeTo(float target, float seconds)
    {
        if (fade != null)
            StopCoroutine(fade);
        fade = StartCoroutine(FadeRoutine(target, seconds));
    }

    private IEnumerator FadeRoutine(float target, float seconds)
    {
        float from = level;
        float t = 0f;
        while (t < seconds)
        {
            t += Time.unscaledDeltaTime;
            level = Mathf.Lerp(from, target, Mathf.SmoothStep(0f, 1f, t / seconds));
            Apply();
            yield return null;
        }
        level = target;
        Apply();
        fade = null;
    }

    private void Apply()
    {
        if (source != null)
            source.volume = baseVolume * level * GameSettings.GetVolume(AudioChannel.Music);
    }
}
