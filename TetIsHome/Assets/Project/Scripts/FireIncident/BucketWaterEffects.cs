using UnityEngine;

// All particles simulate in world space: a ballistic stream travelling from the bucket.
public sealed class BucketWaterEffects : MonoBehaviour
{
    [SerializeField] ParticleSystem water;
    [SerializeField] ParticleSystem steam;
    Vector3 source, velocity;
    float emitRemaining, accumulator;
    bool paused;
    public bool IsConfigured => water != null && steam != null;

    public static Vector3 LaunchVelocity(Vector3 from, Vector3 to, float flightTime) =>
        (to - from) / Mathf.Max(.1f, flightTime) - Physics.gravity * (Mathf.Max(.1f, flightTime) * .5f);

    public void Launch(Vector3 from, Vector3 to, float flightTime)
    {
        if (water == null) return;
        water.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        source = from; velocity = LaunchVelocity(from, to, flightTime);
        var main = water.main; main.startLifetime = flightTime + .12f;
        emitRemaining = .18f; accumulator = 0;
        paused = false; water.Play(true);
        Emit(12);
    }
    void Emit(int count)
    {
        for (int i = 0; i < count; i++)
            water.Emit(new ParticleSystem.EmitParams { position = source + Random.insideUnitSphere * .014f,
                velocity = velocity + Random.insideUnitSphere * .12f }, 1);
    }
    public void SteamAt(Vector3 position)
    {
        if (steam == null) return;
        steam.transform.position = position;
        steam.Play(true); steam.Emit(24);
    }
    void Update()
    {
        bool pause = UIState.IsMenuOpen || Time.timeScale <= 0f;
        if (pause != paused)
        {
            paused = pause;
            foreach (var ps in new[] { water, steam })
                if (ps != null) { if (pause && ps.isPlaying) ps.Pause(true); else if (!pause && ps.isPaused) ps.Play(true); }
        }
        if (pause || water == null || emitRemaining <= 0f) return;
        float dt = Mathf.Min(Time.deltaTime, emitRemaining);
        emitRemaining -= dt; accumulator += dt * 650;
        int count = Mathf.FloorToInt(accumulator); accumulator -= count;
        Emit(count);
    }
    public void Clear()
    {
        emitRemaining = 0; accumulator = 0;
        if (water != null) water.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        if (steam != null) steam.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }
    void OnDisable() => Clear();
}
