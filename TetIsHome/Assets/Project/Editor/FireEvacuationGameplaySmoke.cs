using System;
using System.IO;
using System.Linq;
using System.Reflection;
using TetIsHome.FireEvacuation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Opt-in unattended Play Mode smoke on the real residential scene, with isolated saves.</summary>
public static class FireEvacuationGameplaySmoke
{
    [Serializable] sealed class Result
    {
        public bool passed;
        public string utc;
        public string error;
        public string modelSha256;
        public string testMethod = "Runtime API smoke in Unity Editor Play Mode; no physical key injection";
        public bool waitedForInteraction, paused, resumedSavedPose, arrivedWithoutFallback, threeFiresObserved, atomicRewardOnce, newGameReset;
    }
    static Result result;
    static int stage;
    static double deadline, next;
    static Vector3 expected;
    static FireIncidentController incident;
    static FireEvacuationController adapter;
    static int initialCoins, initialTrust;
    static bool finished;
    static bool previousPlayOptionsEnabled;
    static EnterPlayModeOptions previousPlayOptions;
    static readonly BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    const string PendingKey = "FireEvacuationSmoke.Pending";
    static double stableAfter;
    [InitializeOnLoadMethod]
    static void ResumePending()
    {
        if (Array.IndexOf(System.Environment.GetCommandLineArgs(), "--fire-evacuation-training") >= 0)
        {
            // Regression tests can initialize the existing calligraphy classifier in
            // Edit Mode, where Application.quitting does not release its CPU worker.
            // Use its own cleanup API on the main thread before editor domain teardown.
            AssemblyReloadEvents.beforeAssemblyReload -= ReleaseRegressionWorker;
            AssemblyReloadEvents.beforeAssemblyReload += ReleaseRegressionWorker;
            EditorApplication.quitting -= ReleaseRegressionWorker;
            EditorApplication.quitting += ReleaseRegressionWorker;
        }
        if (!SessionState.GetBool(PendingKey, false)) return;
        stableAfter = Now + 15;
        EditorApplication.update -= WaitForImports;
        EditorApplication.update += WaitForImports;
    }
    static void ReleaseRegressionWorker()
    {
        var classifier = Type.GetType("CalligraphyClassifier, Assembly-CSharp");
        classifier?.GetMethod("Release", BindingFlags.Static | BindingFlags.NonPublic)?.Invoke(null, null);
    }
    static void WaitForImports()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
        { stableAfter = Now + 15; return; }
        if (Now < stableAfter) return;
        EditorApplication.update -= WaitForImports;
        SessionState.SetBool(PendingKey, false);
        RunStable();
    }
    static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    static double Now => EditorApplication.timeSinceStartup;
    static void Find()
    {
        incident = UnityEngine.Object.FindFirstObjectByType<FireIncidentController>();
        Require(incident != null, "Missing incident in residential scene.");
        adapter = incident.GetComponent<FireEvacuationController>();
        Require(adapter != null && adapter.agent != null, "Missing configured adapter.");
    }
    public static void Run()
    {
        // Packages can change scripting defines after executeMethod is invoked.
        // Persist the pending request across that initial import/domain reload.
        SessionState.SetBool(PendingKey, true);
        ResumePending();
    }
    static void RunStable()
    {
        Require(Array.IndexOf(System.Environment.GetCommandLineArgs(), "--fire-evacuation-training") >= 0,
            "Smoke test requires --fire-evacuation-training to isolate saves before gameplay bootstraps.");
        Require(Path.GetFullPath(SaveSystem.SaveFolder) == Path.GetFullPath(FireEvacuationRuntime.TrainingSaveFolder), "Refusing to touch production saves.");
        Require(!EditorApplication.isPlaying, "Stop Play Mode before starting smoke.");
        EditorSceneManager.OpenScene(FireEvacuationSetup.Residential, OpenSceneMode.Single);
        if (UnityEngine.Object.FindFirstObjectByType<FireIncidentController>().HasResidentGroup)
        { FireGroupGameplaySmoke.Run(); return; }
        // Only the explicitly guarded, disposable training save folder is reset.
        SaveSystem.DeleteAll();
        result = new Result { utc = DateTime.UtcNow.ToString("O") };
        stage = 0; finished = false; deadline = Now + 180; next = Now + 2;
        // Retain this editor-only harness across entry/exit; restore the user's settings afterwards.
        previousPlayOptionsEnabled = EditorSettings.enterPlayModeOptionsEnabled;
        previousPlayOptions = EditorSettings.enterPlayModeOptions;
        EditorSettings.enterPlayModeOptionsEnabled = true;
        EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
        EditorApplication.update += Tick;
        EditorApplication.playModeStateChanged += OnState;
        EditorApplication.isPlaying = true;
    }
    static void Tick()
    {
        if (finished || !EditorApplication.isPlaying || EditorApplication.isCompiling || Now < next) return;
        try
        {
            Require(Now < deadline, "Runtime smoke timed out.");
            switch (stage)
            {
                case 0:
                    Find();
                    using (var sha = System.Security.Cryptography.SHA256.Create())
                        result.modelSha256 = BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(FireEvacuationSetup.ModelPath))).Replace("-", "").ToLowerInvariant();
                    incident.StartIncident();
                    expected = adapter.agent.transform.position;
                    initialCoins = GameSession.Instance.Coins;
                    initialTrust = VillageTrustManager.Instance.Value;
                    next = Now + .5; stage = 1;
                    break;
                case 1:
                    Require(Vector3.Distance(expected, adapter.agent.transform.position) < .01f && !adapter.agent.Running,
                        "Agent moved before rescue interaction.");
                    result.waitedForInteraction = true;
                    Require(incident.TryBeginRescue(), "Rescue API rejected interaction (check UIState/config). ");
                    Require(adapter.Mode == "PPO", "Rescue did not start real inference.");
                    Time.timeScale = 4;
                    next = Now + .15; stage = 2;
                    break;
                case 2:
                    UIState.OpenMenu();
                    next = Now + .15; stage = 3;
                    break;
                case 3:
                    expected = adapter.agent.transform.position;
                    next = Now + .2; stage = 4;
                    break;
                case 4:
                    Require(Vector3.Distance(expected, adapter.agent.transform.position) < .01f, "Agent moved while UI pause was active.");
                    result.paused = true;
                    UIState.CloseMenu();
                    Time.timeScale = 0;
                    typeof(FireIncidentController).GetMethod("SaveIncidentState", Private).Invoke(incident, null);
                    Require(SaveSystem.TryLoad("fire_incident", out FireIncidentSaveData saved) && saved.rescueMoving, "Missing mid-rescue save.");
                    expected = saved.rescuePosition;
                    SceneManager.LoadScene("03_ResidentialArea", LoadSceneMode.Single);
                    next = Now + .5; stage = 5;
                    break;
                case 5:
                    Find();
                    Require(incident.IsNPCMoving && Vector3.Distance(expected, adapter.agent.transform.position) < .05f,
                        "Continue/reload reset the NPC or lost active rescue state.");
                    result.resumedSavedPose = true;
                    Time.timeScale = 4;
                    stage = 6;
                    break;
                case 6:
                    Require(!adapter.UsedFallback, "Real-scene PPO used fallback: " + adapter.FallbackReason);
                    if (!incident.IsNPCRescued) break;
                    result.arrivedWithoutFallback = true;
                    Time.timeScale = 15;
                    stage = 7;
                    break;
                case 7:
                    var points = GetFires();
                    if (points.Count(incident.IsBurning) < 3) break;
                    result.threeFiresObserved = true;
                    Time.timeScale = 1;
                    foreach (var point in points)
                    {
                        Require(incident.TryCollectWater(), "Collect water API failed.");
                        Require(incident.TryBeginSplash(point, incident), "Splash lease API failed.");
                        Require(incident.TryFinishSplash(point, incident), "Splash impact API failed.");
                    }
                    next = Now + .25; stage = 8;
                    break;
                case 8:
                    Require(!incident.IsIncidentActive && GameSession.Instance.Coins == initialCoins + 30 &&
                        VillageTrustManager.Instance.Value == Mathf.Min(100, initialTrust + 20), "Wrong completed outcome.");
                    Require(!incident.TryBeginRescue() && GameSession.Instance.Coins == initialCoins + 30, "Duplicate rescue/reward.");
                    Require(SaveSystem.TryLoad("fire_incident", out FireIncidentSaveData completed) && completed.rewardClaimed &&
                        completed.status == FireIncidentStatus.Completed, "Outcome was not durably saved.");
                    result.atomicRewardOnce = true;
                    GameProgress.StartNewGame();
                    SceneManager.LoadScene("03_ResidentialArea", LoadSceneMode.Single);
                    next = Now + .5; stage = 9;
                    break;
                case 9:
                    Find();
                    Require(!incident.IsIncidentActive && !incident.IsNPCRescued && !incident.IsNPCMoving && !adapter.UsedFallback,
                        "New Game retained old rescue state.");
                    result.newGameReset = true;
                    result.passed = true;
                    Finish();
                    break;
            }
        }
        catch (Exception error) { result.error = error.ToString(); Finish(); }
    }
    static GameObject[] GetFires() => (GameObject[])typeof(FireIncidentController).GetField("firePoints", Private).GetValue(incident);
    static void Finish()
    {
        finished = true;
        Time.timeScale = 1;
        EditorApplication.update -= Tick;
        Directory.CreateDirectory("../docs/ai-fire-evacuation/evidence");
        File.WriteAllText("../docs/ai-fire-evacuation/evidence/gameplay-smoke.json", JsonUtility.ToJson(result, true));
        Debug.Log("[FireEvacuationSmoke] " + (result.passed ? "PASS" : result.error));
        EditorApplication.isPlaying = false;
    }
    static void OnState(PlayModeStateChange state)
    {
        if (state != PlayModeStateChange.EnteredEditMode || !finished) return;
        EditorApplication.playModeStateChanged -= OnState;
        EditorSettings.enterPlayModeOptions = previousPlayOptions;
        EditorSettings.enterPlayModeOptionsEnabled = previousPlayOptionsEnabled;
        EditorApplication.Exit(result.passed ? 0 : 1);
    }
}
