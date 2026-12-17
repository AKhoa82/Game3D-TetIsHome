using System.Collections.Generic;
using TetIsHome.FireEvacuation;
using UnityEngine;

/// <summary>Hands a rescued actor back to the village's existing wander/night schedule after the incident.
/// Pure ambient presentation: never changes rescue state, rewards, quests or save files.</summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(-100)] // Suspend the village controller before it can move while a menu is open.
public sealed class FireResidentRoutine : MonoBehaviour
{
    public FireEvacuationController resident;
    NPCController villager;
    MarketWalkMap villageMap;
    float rested;
    bool running, motorWasEnabled, ownsVillager;
    public bool IsRoutineActive => running && villager != null && villager.enabled;
    public bool IsAtHome => running && villager != null && villager.GoneHome;
    public NPCController Villager => villager;
    public float RestedSeconds => rested;

    public bool CanResume => resident != null && resident.isActiveAndEnabled && resident.resumeDailyRoutine &&
        resident.incident != null && resident.incident.isActiveAndEnabled && resident.incident.HasFinishedIncident &&
        resident.incident.OwnsResident(resident) && resident.State == FireResidentState.Safe &&
        resident.agent != null && resident.agent.gameObject.activeInHierarchy && !resident.agent.Running;

    void Update()
    {
        if (!CanResume) { ResetRoutine(); return; }
        if (UIState.IsMenuOpen || Time.timeScale <= 0)
        {
            if (villager != null) villager.enabled = false;
            resident.agent.Motor.Stop(); return;
        }
        if (!running)
        {
            rested += Time.deltaTime;
            if (rested < Mathf.Max(6, resident.routineRestSeconds)) return;
            BeginRoutine();
        }
        if (villager == null) return;
        villager.enabled = true;
        // Night schedule hides renderers/colliders; remove its capsule from peer sensing too.
        resident.agent.Motor.enabled = motorWasEnabled && !villager.GoneHome;
    }

    void BeginRoutine()
    {
        // Select only this scene's baked village roads; never another scene's market map.
        foreach (var root in gameObject.scene.GetRootGameObjects())
            foreach (var map in root.GetComponentsInChildren<MarketWalkMap>(true))
                if (map.name == "Village Walk Map" && map.isActiveAndEnabled) { villageMap = map; break; }
        villager = GetComponent<NPCController>();
        if (villager == null)
        {
            villager = gameObject.AddComponent<NPCController>(); ownsVillager = true;
        }
        if (!ownsVillager)
        {
            // Dedicated rescue clones have no NPCController. Refuse to overwrite an authored NPC's dialogue/schedule.
            Debug.LogWarning("[FireRoutine] Existing NPCController on " + name + "; keeping its authored settings.", this);
            villager = null; enabled = false; return;
        }
        villager.enabled = false;
        villager.Configure(resident.persistentId + ":daily", resident.displayName, villageMap != null ? NpcState.Patrol : NpcState.Idle, Color.white);
        villager.SetTalkable(false);
        villager.StayAtNight = false;
        villager.SetPatrol(new List<Transform>(), Mathf.Max(.5f, resident.agent.Motor.speed * .75f), 4);
        villager.SetWander(villageMap, .2f, .45f);
        villager.ResetWanderPath();
        villager.SetState(villageMap != null ? NpcState.Patrol : NpcState.Idle);
        motorWasEnabled = resident.agent.Motor.enabled;
        running = true; villager.enabled = true;
        if (villageMap == null)
            Debug.LogWarning("[FireRoutine] Village Walk Map unavailable; resident rests and follows the night schedule without roaming.", this);
    }

    public void ResetRoutine()
    {
        if (!running && rested <= 0) return;
        rested = 0;
        if (villager != null && ownsVillager)
        {
            villager.ResetNightPresence();
            villager.SetState(NpcState.Idle);
            villager.enabled = false;
        }
        if (running && resident != null && resident.agent != null)
        {
            resident.agent.Motor.enabled = motorWasEnabled;
            resident.agent.Motor.Stop();
        }
        running = false;
    }
    void OnDisable() => ResetRoutine();
}
