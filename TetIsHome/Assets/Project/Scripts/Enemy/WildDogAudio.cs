using UnityEngine;

[RequireComponent(typeof(WildDogAI), typeof(AudioSource))]
public class WildDogAudio : MonoBehaviour
{
    [SerializeField] private AudioClip normalClip;
    [SerializeField] private AudioClip scaredClip;
    [SerializeField, Min(2f)] private float hearingRange = 20f;
    [SerializeField, Min(0f)] private float patrolPause = 9f;
    [SerializeField, Min(0f)] private float alertPause = 4f;
    [SerializeField, Min(0f)] private float fleePause = 10f;

    private WildDogAI dog;
    private AudioSource source;
    private WildDogAI.DogState previousState;
    private float nextSoundAt;

    // Some independent scene dogs have no audio component. Reuse an existing
    // configured clip for a one-shot without modifying their saved GameObjects.
    public static bool HasScareClip()
    {
        return FindScareClip() != null;
    }

    private static AudioClip FindScareClip()
    {
        foreach (var audio in FindObjectsByType<WildDogAudio>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (audio.scaredClip != null) return audio.scaredClip;
        return null;
    }

    public static void PlayScareAt(Vector3 position)
    {
        AudioClip clip = FindScareClip();
        if (clip != null && Application.isPlaying)
            AudioSource.PlayClipAtPoint(clip, position);
    }

    private void Awake()
    {
        dog = GetComponent<WildDogAI>();
        source = GetComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = false;
        source.spatialBlend = 1f;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.minDistance = 2f;
        source.maxDistance = hearingRange;
        source.dopplerLevel = 0f;
    }

    private void Start()
    {
        previousState = dog.State;
        nextSoundAt = Time.time + 2f;
        if (previousState == WildDogAI.DogState.Flee)
            Play(scaredClip, fleePause);
    }

    private void Update()
    {
        WildDogAI.DogState state = dog.State;
        if (state == WildDogAI.DogState.Calm)
        {
            if (source.isPlaying)
                source.Stop();

            previousState = state;
            nextSoundAt = Time.time + 1f;
            return;
        }

        if (state != previousState)
        {
            if (state == WildDogAI.DogState.Flee)
            {
                source.Stop();
                Play(scaredClip, fleePause);
            }
            else if (previousState == WildDogAI.DogState.Flee ||
                     state == WildDogAI.DogState.ReturnHome)
            {
                source.Stop();
                nextSoundAt = Time.time + 1f;
            }
            else if (state == WildDogAI.DogState.Chase &&
                     previousState == WildDogAI.DogState.Patrol)
            {
                nextSoundAt = Time.time;
            }

            previousState = state;
        }

        if (state == WildDogAI.DogState.ReturnHome || source.isPlaying ||
            Time.time < nextSoundAt)
            return;

        if (state == WildDogAI.DogState.Flee)
            Play(scaredClip, fleePause);
        else
            Play(normalClip, state == WildDogAI.DogState.Patrol ? patrolPause : alertPause);
    }

    private void Play(AudioClip clip, float pause)
    {
        if (clip == null)
        {
            nextSoundAt = Time.time + Mathf.Max(1f, pause);
            return;
        }

        source.clip = clip;
        source.Play();
        nextSoundAt = Time.time + clip.length + pause;
    }
}
