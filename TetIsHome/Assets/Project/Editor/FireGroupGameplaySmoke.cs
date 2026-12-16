using System;
using System.IO;
using System.Linq;
using System.Reflection;
using TetIsHome.FireEvacuation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Opt-in native Play Mode integration check. Uses only the isolated CLI save profile.</summary>
public static class FireGroupGameplaySmoke
{
    [Serializable] sealed class Result
    {
        public bool passed, waitedForInteraction, independentInteraction, concurrentInference, pause,
            mixedSaveReload, allSafe, waterAndRewardOnce, newGameReset, forcedFallback, waitsWithoutSafePath, fallbackSavedAndResumed, routedGameplay, hudFits;
        public string error, utc, method = "Real scene Unity Editor Play Mode, runtime interaction APIs (not physical keys)";
        public string[] modes;
        public float[] seconds;
        public int[] decisions;
        public float duration;
        public float routedGameplaySeconds;
        public Vector3 routedStartFeet;
        public string routedMethod = "Controlled local courtyard start; actual CharacterController walking, look-ray resolution and PlayerWaterBucket animation/effects; no keyboard injection or human travel timing";
    }
    const string Pending = "FireGroupSmoke.Pending";
    static readonly BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    static Result result;
    static int stage, coins, trust;
    static double next, deadline, stable;
    static FireIncidentController incident;
    static FireEvacuationController[] people;
    static Vector3[] positions;
    static FireResidentState[] states;
    static GameObject[] blockade;
    static bool finished, previousOptionsEnabled;
    static EnterPlayModeOptions previousOptions;
    static double Now => EditorApplication.timeSinceStartup;
    static void Require(bool yes, string message) { if (!yes) throw new InvalidOperationException(message); }
    [InitializeOnLoadMethod] static void PendingRun()
    {
        if (!SessionState.GetBool(Pending, false)) return;
        stable = Now + 15;
        EditorApplication.update -= Imports;
        EditorApplication.update += Imports;
    }
    static void Imports()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating) { stable = Now + 15; return; }
        if (Now < stable) return;
        EditorApplication.update -= Imports; SessionState.SetBool(Pending, false); Begin();
    }
    public static void Run() { SessionState.SetBool(Pending, true); PendingRun(); }
    static void Begin()
    {
        Require(Array.IndexOf(Environment.GetCommandLineArgs(), "--fire-evacuation-training") >= 0 &&
            Path.GetFullPath(SaveSystem.SaveFolder) == Path.GetFullPath(FireEvacuationRuntime.TrainingSaveFolder), "Production saves are forbidden.");
        EditorSceneManager.OpenScene(FireEvacuationSetup.Residential);
        SaveSystem.DeleteAll();
        result = new Result { utc = DateTime.UtcNow.ToString("O") }; stage = 0; finished = false;
        deadline = Now + 240; next = Now + 2;
        previousOptionsEnabled = EditorSettings.enterPlayModeOptionsEnabled; previousOptions = EditorSettings.enterPlayModeOptions;
        EditorSettings.enterPlayModeOptionsEnabled = true; EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
        EditorApplication.update += Tick; EditorApplication.playModeStateChanged += Exit;
        EditorApplication.isPlaying = true;
    }
    static void Find()
    {
        incident = UnityEngine.Object.FindFirstObjectByType<FireIncidentController>();
        Require(incident != null && incident.TotalResidents == 3, "Missing three-resident setup.");
        people = incident.Residents.ToArray();
    }
    static void Interact(int i)
    {
        var interaction = people[i].agent.GetComponent<FireRescueInteractable>();
        Require(interaction != null, "Missing E interaction " + i);
        interaction.Interact(GameSession.Instance.gameObject);
    }
    static void Tick()
    {
        if (finished || !EditorApplication.isPlaying || EditorApplication.isCompiling || Now < next) return;
        try
        {
            Require(Now < deadline, "Group scene smoke timed out at stage " + stage);
            switch (stage)
            {
                case 0:
                    Find(); incident.StartIncident(); result.duration = incident.ConfiguredDuration;
                    positions = people.Select(p => p.agent.transform.position).ToArray();
                    coins = GameSession.Instance.Coins; trust = VillageTrustManager.Instance.Value;
                    next = Now + .6; stage++; break;
                case 1:
                    Require(people.All(p => p.State == FireResidentState.WaitingForRescue && !p.agent.Running), "NPC moved before E.");
                    Require(people.Select((p, i) => Vector3.Distance(p.agent.transform.position, positions[i]) < .01f).All(x => x), "Waiting positions moved.");
                    result.waitedForInteraction = true;
                    Interact(0);
                    Require(people[0].State == FireResidentState.Evacuating && people.Skip(1).All(p => p.State == FireResidentState.WaitingForRescue), "One E affected another NPC.");
                    result.independentInteraction = true;
                    Interact(1); next = Now + .2; stage++; break;
                case 2:
                    Require(people.Take(2).All(p => p.Mode == "PPO" && p.agent.DecisionCount > 0), "Two concurrent independent inferences did not run.");
                    Require(people[2].State == FireResidentState.WaitingForRescue, "Third NPC auto-started.");
                    UIState.OpenMenu(); next = Now + .15; stage++; break;
                case 3:
                    positions = people.Select(p => p.agent.transform.position).ToArray(); next = Now + .3; stage++; break;
                case 4:
                    Require(people.Select((p, i) => Vector3.Distance(p.agent.transform.position, positions[i]) < .01f).All(x => x), "Pause moved a resident.");
                    result.pause = true; UIState.CloseMenu(); Time.timeScale = 0;
                    typeof(FireIncidentController).GetMethod("SaveIncidentState", Private).Invoke(incident, null);
                    Require(SaveSystem.TryLoad("fire_incident", out FireIncidentSaveData save) && save.version == 2 && save.residents.Length == 3, "Missing per-ID snapshot.");
                    states = people.Select(p => p.State).ToArray();
                    SceneManager.LoadScene("03_ResidentialArea"); next = Now + 1; stage++; break;
                case 5:
                    Find();
                    for (int i = 0; i < 3; i++) Require(people[i].State == states[i] && Vector3.Distance(people[i].agent.transform.position, positions[i]) < .05f, "Mixed waiting/moving reload failed " + i);
                    result.mixedSaveReload = true;
                    Time.timeScale = 1; next = Now + .1; stage++; break;
                case 6:
                    Interact(2); Time.timeScale = 4; next = Now + .2; stage++; break;
                case 7:
                    result.concurrentInference = people.All(p => p.agent.DecisionCount > 0);
                    Require(result.concurrentInference, "Missing real policy decisions.");
                    Debug.Log("[FireGroupSmoke] All three policies making decisions independently."); stage++; break;
                case 8:
                    var hud = (FireIncidentHUD)typeof(FireIncidentController).GetField("hud", Private).GetValue(incident);
                    var status = (TMPro.TMP_Text)typeof(FireIncidentHUD).GetField("npcStatusText", Private).GetValue(hud);
                    Canvas.ForceUpdateCanvases(); status.ForceMeshUpdate();
                    Require(status.text.Contains(incident.SafeResidents + "/3") && !status.isTextOverflowing, "HUD count is stale or clipped.");
                    result.hudFits = true;
                    Require(incident.IsIncidentActive, "Incident expired before all residents safe: " + string.Join(";", people.Select(p => p.persistentId + ":" + p.State + ":" + p.Mode + ":" + p.agent.transform.position)));
                    if (incident.SafeResidents != 3) break;
                    result.allSafe = true; result.modes = people.Select(p => p.UsedFallback ? "Fallback:" + p.FallbackReason : "PPO").ToArray();
                    result.seconds = people.Select(p => p.EvacuationSeconds).ToArray(); result.decisions = people.Select(p => p.agent.DecisionCount).ToArray();
                    for (int i = 0; i < 3; i++) for (int j = i + 1; j < 3; j++)
                        Require(Vector3.Distance(people[i].agent.transform.position, people[j].agent.transform.position) > .8f, "Safe residents overlap.");
                    Time.timeScale = 10; stage++; break;
                case 9:
                    var fires = (GameObject[])typeof(FireIncidentController).GetField("firePoints", Private).GetValue(incident);
                    if (fires.Count(incident.IsBurning) < 3) break;
                    Time.timeScale = 1;
                    foreach (var fire in fires)
                    {
                        Require(incident.TryCollectWater() && incident.TryBeginSplash(fire, incident) && incident.TryFinishSplash(fire, incident), "Water/splash regression.");
                    }
                    next = Now + .2; stage++; break;
                case 10:
                    Require(!incident.IsIncidentActive && GameSession.Instance.Coins == coins + 30 && VillageTrustManager.Instance.Value == Mathf.Min(100, trust + 20), "Group reward multiplied or missing.");
                    Require(people.All(p => !incident.TryBeginResidentRescue(p.persistentId)), "Can re-rescue safe resident.");
                    Require(SaveSystem.TryLoad("fire_incident", out FireIncidentSaveData complete) && complete.rewardClaimed && complete.residents.All(r => r.state == FireResidentState.Safe), "Group outcome was not durably saved.");
                    result.waterAndRewardOnce = true;
                    GameProgress.StartNewGame(); SceneManager.LoadScene("03_ResidentialArea"); next = Now + 1; stage++; break;
                case 11:
                    Find(); Require(!incident.IsIncidentActive && incident.SafeResidents == 0 && people.All(p => p.State == FireResidentState.WaitingForRescue && !p.agent.gameObject.activeSelf && !p.UsedFallback), "New Game retained a resident.");
                    result.newGameReset = true;
                    incident.StartIncident();
                    blockade = new GameObject[4];
                    for (int i = 0; i < 4; i++)
                    {
                        var wall = GameObject.CreatePrimitive(PrimitiveType.Cube); wall.name = "SmokeOnly_NoSafePath";
                        wall.transform.position = people[0].agent.transform.position + Quaternion.Euler(0, i * 90, 0) * Vector3.forward * .7f + Vector3.up;
                        wall.transform.localScale = i % 2 == 0 ? new Vector3(2, 2, .2f) : new Vector3(.2f, 2, 2);
                        blockade[i] = wall;
                    }
                    Physics.SyncTransforms(); Interact(0);
                    people[0].ReportInferenceError("Forced smoke test fault (isolated profile)");
                    positions = people.Select(p => p.agent.transform.position).ToArray(); next = Now + .5; stage++; break;
                case 12:
                    Require(people[0].UsedFallback && people[0].Mode == "Waiting" && incident.SafeResidents == 0 && Vector3.Distance(people[0].agent.transform.position, positions[0]) < .01f, "Unsafe fallback did not wait behind blockade.");
                    result.forcedFallback = result.waitsWithoutSafePath = true;
                    foreach (var wall in blockade) UnityEngine.Object.DestroyImmediate(wall);
                    Time.timeScale = 0;
                    typeof(FireIncidentController).GetMethod("SaveIncidentState", Private).Invoke(incident, null);
                    SceneManager.LoadScene("03_ResidentialArea"); next = Now + 1; stage++; break;
                case 13:
                    Find(); Require(people[0].UsedFallback && people[0].State == FireResidentState.Evacuating && Vector3.Distance(people[0].agent.transform.position, positions[0]) < .05f, "Saved fallback reset or lost position.");
                    Time.timeScale = 4; next = Now + .2; stage++; break;
                case 14:
                    if (people[0].State != FireResidentState.Safe) { Require(incident.IsIncidentActive, "Fallback did not recover after path opened."); break; }
                    Require(people[0].UsedFallback && people.Skip(1).All(p => p.State == FireResidentState.WaitingForRescue), "Fallback changed another resident.");
                    result.fallbackSavedAndResumed = true;
                    GameProgress.StartNewGame(); SceneManager.LoadScene("03_ResidentialArea"); next = Now + 1; stage++; break;
                case 15:
                    Find(); FireGroupWalkthrough.Begin(incident); Time.timeScale = 4; stage++; break;
                case 16:
                    FireGroupWalkthrough.Tick();
                    result.routedStartFeet = FireGroupWalkthrough.StartFeet;
                    result.routedGameplaySeconds = FireGroupWalkthrough.Seconds;
                    if (!FireGroupWalkthrough.Finished) break;
                    result.routedGameplay = result.passed = true; GameProgress.StartNewGame(); Finish(); break;
            }
        }
        catch (Exception ex) { result.error = ex.ToString(); Finish(); }
    }
    static void Finish()
    {
        finished = true; Time.timeScale = 1; EditorApplication.update -= Tick;
        Directory.CreateDirectory("../docs/ai-fire-evacuation/evidence");
        File.WriteAllText("../docs/ai-fire-evacuation/evidence/group-gameplay-smoke.json", JsonUtility.ToJson(result, true));
        Debug.Log("[FireGroupSmoke] " + (result.passed ? "PASS" : result.error)); EditorApplication.isPlaying = false;
    }
    static void Exit(PlayModeStateChange state)
    {
        if (state != PlayModeStateChange.EnteredEditMode || !finished) return;
        EditorApplication.playModeStateChanged -= Exit;
        EditorSettings.enterPlayModeOptions = previousOptions; EditorSettings.enterPlayModeOptionsEnabled = previousOptionsEnabled;
        EditorApplication.Exit(result.passed ? 0 : 1);
    }
}
