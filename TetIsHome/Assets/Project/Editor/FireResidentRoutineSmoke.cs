using System;
using System.IO;
using System.Linq;
using System.Reflection;
using TetIsHome.FireEvacuation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class FireResidentRoutineSmoke
{
    [Serializable] sealed class Result
    {
        public bool passed, noRoutineDuringFire, rescuedByRealInference, wandered, pause, atHome, morning,
            continueKeepsRescueAndReward, newGame, independent;
        public string error, utc, method = "Actual Residential scene Play Mode; rescue/splash APIs; test-only clock changes; isolated saves";
        public float[] distanceWalked;
        public string[] evacuationModes;
    }
    static readonly BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    const string Pending = "FireRoutineSmoke.Pending";
    static double stable, next, deadline;
    static bool finished, previousEnabled;
    static EnterPlayModeOptions previousOptions;
    static int stage, coins, trust;
    static Result result;
    static FireIncidentController incident;
    static FireEvacuationController[] people;
    static FireResidentRoutine[] routines;
    static Vector3[] before;
    static float[] traveled;
    static double Now => EditorApplication.timeSinceStartup;
    static void Require(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
    [InitializeOnLoadMethod] static void Resume()
    {
        if (!SessionState.GetBool(Pending, false)) return;
        stable = Now + 12; EditorApplication.update -= Imports; EditorApplication.update += Imports;
    }
    public static void Run() { SessionState.SetBool(Pending, true); Resume(); }
    static void Imports()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating) { stable = Now + 12; return; }
        if (Now < stable) return;
        EditorApplication.update -= Imports; SessionState.SetBool(Pending, false);
        Require(FireEvacuationRuntime.IsTrainingSession && Path.GetFullPath(SaveSystem.SaveFolder) == Path.GetFullPath(FireEvacuationRuntime.TrainingSaveFolder), "Production saves refused.");
        EditorSceneManager.OpenScene(FireEvacuationSetup.Residential); SaveSystem.DeleteAll();
        result = new Result { utc = DateTime.UtcNow.ToString("O") }; stage = 0; finished = false; next = Now + 2; deadline = Now + 260;
        previousEnabled = EditorSettings.enterPlayModeOptionsEnabled; previousOptions = EditorSettings.enterPlayModeOptions;
        EditorSettings.enterPlayModeOptionsEnabled = true; EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
        EditorApplication.update += Tick; EditorApplication.playModeStateChanged += Exit; EditorApplication.isPlaying = true;
    }
    static void Find()
    {
        incident = UnityEngine.Object.FindFirstObjectByType<FireIncidentController>();
        Require(incident != null && incident.TotalResidents == 3, "Three-resident incident missing.");
        people = incident.Residents.ToArray(); routines = people.Select(p => p.agent.GetComponent<FireResidentRoutine>()).ToArray();
    }
    static Vector3[] Positions() => people.Select(p => p.agent.transform.position).ToArray();
    static void Tick()
    {
        if (finished || !EditorApplication.isPlaying || EditorApplication.isCompiling || Now < next) return;
        try
        {
            Require(Now < deadline, "Timed out at stage " + stage);
            switch (stage)
            {
                case 0:
                    Find(); DayNightManager.Instance.SetTime(29, 10 * 60); incident.StartIncident(); next = Now + .6; stage++; break;
                case 1:
                    Find(); Require(routines.All(r => r != null && !r.CanResume && !r.IsRoutineActive), "Routine ran before rescue.");
                    foreach (var p in people) Require(incident.TryBeginResidentRescue(p.persistentId), "E rescue rejected.");
                    Time.timeScale = 3; stage++; break;
                case 2:
                    Require(incident.IsIncidentActive, "Incident expired before rescue.");
                    if (people.Any(p => p.State != FireResidentState.Safe)) break;
                    Require(routines.All(r => !r.CanResume && !r.IsRoutineActive), "Safe NPC wandered while fire active."); result.noRoutineDuringFire = true;
                    result.rescuedByRealInference = people.All(p => p.agent.DecisionCount > 0);
                    Require(result.rescuedByRealInference, "Missing actual inference decisions.");
                    result.evacuationModes = people.Select(p => p.UsedFallback ? "Fallback" : "PPO").ToArray();
                    Time.timeScale = 1; coins = GameSession.Instance.Coins; trust = VillageTrustManager.Instance.Value;
                    var fires = (GameObject[])typeof(FireIncidentController).GetField("firePoints", Private).GetValue(incident);
                    foreach (var fire in fires.Where(incident.IsBurning))
                        Require(incident.TryCollectWater() && incident.TryBeginSplash(fire, incident) && incident.TryFinishSplash(fire, incident), "Water regression.");
                    next = Now + .3; stage = 11; break;
                case 11:
                    if (!incident.HasFinishedIncident) break; // Outcome writes can be retried on the following frame.
                    Require(incident.SafeResidents == 3, "Outcome lost rescue progress.");
                    next = Now + 9.5; stage = 3; break;
                case 3:
                    Require(routines.All(r => r.IsRoutineActive && r.Villager.Wanders && !r.Villager.Talkable), "Existing village route/schedule not attached.");
                    result.independent = routines.Select(r => r.Villager).Distinct().Count() == 3;
                    before = Positions(); traveled = new float[3]; next = Now; stable = Now + 25; stage++; break;
                case 4:
                    var current = Positions();
                    for (int i = 0; i < 3; i++) traveled[i] += Vector3.Distance(current[i], before[i]);
                    before = current;
                    if (Now < stable) break;
                    result.distanceWalked = traveled;
                    Require(traveled.All(d => d > 1), "Not all residents walked >1m: " + string.Join(",", traveled)); result.wandered = true;
                    UIState.OpenMenu(); before = Positions(); next = Now + 1; stage++; break;
                case 5:
                    Require(people.Select((p, i) => Vector3.Distance(p.agent.transform.position, before[i]) < .01f).All(x => x), "NPC moved with gameplay menu open.");
                    result.pause = true; UIState.CloseMenu(); DayNightManager.Instance.SetTime(29, 20 * 60 + 1); next = Now + 10; stage++; break;
                case 6:
                    Require(routines.All(r => r.IsAtHome && !r.resident.agent.Motor.enabled), "Night schedule did not hide residents/peer capsules.");
                    Require(people.All(p => p.agent.GetComponentsInChildren<Renderer>().All(r => !r.enabled)), "Visible NPC stayed outside at night.");
                    result.atHome = true; DayNightManager.Instance.SetTime(30, 9 * 60); next = Now + 2; stage++; break;
                case 7:
                    Require(routines.All(r => r.IsRoutineActive && !r.IsAtHome && r.resident.agent.Motor.enabled), "Residents did not return in morning.");
                    Require(GameSession.Instance.Coins == coins + 30 && VillageTrustManager.Instance.Value == Mathf.Min(100, trust + 20), "Ambient routine changed rewards.");
                    result.morning = true; SceneManager.LoadScene("03_ResidentialArea"); next = Now + 2; stage++; break;
                case 8:
                    Find(); Require(incident.HasFinishedIncident && incident.SafeResidents == 3 && !incident.IsIncidentActive, "Continue reset outcome.");
                    Require(GameSession.Instance.Coins == coins + 30 && VillageTrustManager.Instance.Value == Mathf.Min(100, trust + 20), "Continue repeated reward.");
                    next = Now + 9; stage++; break;
                case 9:
                    Require(routines.All(r => r.IsRoutineActive), "Continue did not resume village schedule."); result.continueKeepsRescueAndReward = true;
                    GameProgress.StartNewGame(); SceneManager.LoadScene("03_ResidentialArea"); next = Now + 2; stage++; break;
                case 10:
                    Find(); Require(!incident.HasFinishedIncident && incident.SafeResidents == 0 && people.All(p => p.State == FireResidentState.WaitingForRescue), "New Game kept rescue/routine state.");
                    Require(people.All(p => !p.agent.gameObject.activeInHierarchy), "New Game leaked ambient residents before fire.");
                    result.newGame = true; result.passed = true; Finish(); break;
            }
        }
        catch (Exception ex) { result.error = ex.ToString(); Finish(); }
    }
    static void Finish()
    {
        finished = true; EditorApplication.update -= Tick; Time.timeScale = 1;
        Directory.CreateDirectory("../ML/logs"); File.WriteAllText("../ML/logs/resident-routine-play.json", JsonUtility.ToJson(result, true));
        Debug.Log("[FireRoutineSmoke] " + (result.passed ? "PASS" : result.error)); EditorApplication.isPlaying = false;
    }
    static void Exit(PlayModeStateChange state)
    {
        if (!finished || state != PlayModeStateChange.EnteredEditMode) return;
        EditorApplication.playModeStateChanged -= Exit; EditorSettings.enterPlayModeOptionsEnabled = previousEnabled;
        EditorSettings.enterPlayModeOptions = previousOptions; EditorApplication.Exit(result.passed ? 0 : 1);
    }
}
