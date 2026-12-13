using System.Collections;
using UnityEngine;

/// <summary>
/// Tieng phao hoa cua ket thuc A: moi qua phao no tren man hinh phat mot tieng no rieng, dung luc no.
/// File Resources/Audio/Ending/Fireworks la ban thu am phao hoa dai -> moi lan no cat mot doan ngau nhien
/// (nen import Compressed In Memory de tua nhanh).
/// Keu theo thanh Hieu ung trong Cai dat. Chay bang thoi gian that (man ket thuc co the dung timeScale = 0).
/// </summary>
public class EndingFireworksAudio : MonoBehaviour
{
    private const string ClipPath = "Audio/Ending/Fireworks";
    private const int Voices = 4;
    private const float BaseVolume = 0.9f;
    private const float SegmentSeconds = 2.2f;
    private const float SegmentFadeOut = 0.5f;
    private const float StopFadeSeconds = 2f;

    private readonly AudioSource[] voices = new AudioSource[Voices];
    private readonly Coroutine[] voiceRoutines = new Coroutine[Voices];
    private AudioClip clip;
    private int nextVoice;
    private bool stopping;

    /// <summary>Tra ve null neu chua co file (phao hoa van chieu, khong tieng).</summary>
    public static EndingFireworksAudio Create(Transform parent)
    {
        var clip = Resources.Load<AudioClip>(ClipPath);
        if (clip == null)
        {
            Debug.LogWarning("[Ending] Chua co Resources/" + ClipPath + " -> phao hoa khong tieng");
            return null;
        }

        var go = new GameObject("Ending Fireworks Audio");
        go.transform.SetParent(parent, false);
        var audio = go.AddComponent<EndingFireworksAudio>();
        audio.clip = clip;
        for (int i = 0; i < Voices; i++)
        {
            var child = new GameObject("Voice " + i);
            child.transform.SetParent(go.transform, false);
            child.AddComponent<AudioChannelTag>().Configure(AudioChannel.Sfx, true);
            var source = child.GetComponent<AudioSource>();
            source.clip = clip;
            source.playOnAwake = false;
            source.loop = false;
            source.spatialBlend = 0f;
            source.ignoreListenerPause = true;
            audio.voices[i] = source;
        }

        Debug.Log("[Ending] Phao hoa co tieng: " + clip.name + " (" + clip.length.ToString("0.0") + " s)");
        return audio;
    }

    /// <summary>Doan bat dau ngau nhien trong ban thu (public de test). Tranh doan cuoi bi cut.</summary>
    public static float SegmentStart(float clipLength, float random01)
    {
        float maxStart = Mathf.Max(0f, clipLength - SegmentSeconds - 0.1f);
        return Mathf.Clamp01(random01) * maxStart;
    }

    /// <summary>Goi dung luc qua phao no.</summary>
    public void Burst()
    {
        if (stopping || clip == null)
            return;

        int i = nextVoice;
        nextVoice = (nextVoice + 1) % Voices;
        if (voiceRoutines[i] != null)
            StopCoroutine(voiceRoutines[i]);
        voiceRoutines[i] = StartCoroutine(PlaySegment(voices[i]));
    }

    /// <summary>Het phao hoa: cac tieng dang keu nho dan roi tat.</summary>
    public void StopAll()
    {
        if (stopping)
            return;
        stopping = true;
        StartCoroutine(FadeAllOut());
    }

    private static float Volume => BaseVolume * GameSettings.GetVolume(AudioChannel.Sfx);

    private IEnumerator PlaySegment(AudioSource source)
    {
        source.Stop();
        source.time = SegmentStart(clip.length, Random.value);
        source.pitch = Random.Range(0.92f, 1.08f); // moi qua nghe hoi khac nhau
        source.volume = Volume;
        source.Play();

        float t = 0f;
        while (t < SegmentSeconds)
        {
            t += Time.unscaledDeltaTime;
            float fade = Mathf.Clamp01((SegmentSeconds - t) / SegmentFadeOut);
            source.volume = Volume * fade;
            yield return null;
        }

        source.Stop();
    }

    private IEnumerator FadeAllOut()
    {
        var start = new float[Voices];
        for (int i = 0; i < Voices; i++)
            start[i] = voices[i].volume;

        // Dung cac doan dang chay de chung khong tu dat lai am luong
        for (int i = 0; i < Voices; i++)
        {
            if (voiceRoutines[i] != null)
                StopCoroutine(voiceRoutines[i]);
            voiceRoutines[i] = null;
        }

        float t = 0f;
        while (t < StopFadeSeconds)
        {
            t += Time.unscaledDeltaTime;
            float k = 1f - Mathf.Clamp01(t / StopFadeSeconds);
            for (int i = 0; i < Voices; i++)
                voices[i].volume = start[i] * k;
            yield return null;
        }

        for (int i = 0; i < Voices; i++)
            voices[i].Stop();
    }
}
