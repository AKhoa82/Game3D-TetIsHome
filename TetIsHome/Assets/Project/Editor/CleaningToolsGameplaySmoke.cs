using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class CleaningToolsGameplaySmoke
{
    const string Pending = "CleaningToolsSmoke.Pending";
    const string Folder = "../SceneLayoutReview/CleaningTools_20261216";
    static double stableAfter, next, deadline;
    static int stage, spotIndex;
    static bool previousOptionsEnabled;
    static EnterPlayModeOptions previousOptions;
    static PlayerMovement player;
    static PlayerCleaningTools tools;
    static HouseCleaningSpot[] spots;
    static bool finished;
    static bool captureDone;
    static readonly BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    [Serializable] sealed class Result { public bool passed; public string error; public int cleaned; public bool inventoryButtons, noConsumption, pause, noSpam, cancelledWithoutProgress, reloadedProgress; }
    static Result result;
    static void Require(bool condition, string reason) { if (!condition) throw new InvalidOperationException(reason); }
    static double Now => EditorApplication.timeSinceStartup;
    [InitializeOnLoadMethod] static void Resume()
    {
        if (!SessionState.GetBool(Pending, false)) return;
        stableAfter = Now + 15; EditorApplication.update -= Wait; EditorApplication.update += Wait;
    }
    public static void Run() { SessionState.SetBool(Pending, true); Resume(); }
    static void Wait()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating) { stableAfter = Now + 15; return; }
        if (Now < stableAfter) return;
        EditorApplication.update -= Wait; SessionState.SetBool(Pending, false);
        Require(Environment.GetCommandLineArgs().Contains("--fire-evacuation-training"), "Requires isolated saves flag.");
        Require(Path.GetFullPath(SaveSystem.SaveFolder) == Path.GetFullPath(TetIsHome.FireEvacuation.FireEvacuationRuntime.TrainingSaveFolder), "Refusing production saves.");
        SaveSystem.DeleteAll();
        EditorSceneManager.OpenScene("Assets/Project/Scenes/02_House/02_House.unity");
        previousOptionsEnabled = EditorSettings.enterPlayModeOptionsEnabled; previousOptions = EditorSettings.enterPlayModeOptions;
        EditorSettings.enterPlayModeOptionsEnabled = true; EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
        result = new Result(); stage = spotIndex = 0; finished = false; deadline = Now + 180; next = Now + 3;
        EditorApplication.update += Tick; EditorApplication.playModeStateChanged += OnState;
        EditorApplication.isPlaying = true;
    }
    static void EquipThroughInventory(string id)
    {
        var ui = InventoryUI.Instance;
        ui.Open(); Require(ui.IsOpen, "Inventory did not open.");
        typeof(InventoryUI).GetField("selectedId", Private).SetValue(ui, id);
        typeof(InventoryUI).GetMethod("Refresh", Private).Invoke(ui, null);
        var label = (Text)typeof(InventoryUI).GetField("useButtonLabel", Private).GetValue(ui);
        var button = (Button)typeof(InventoryUI).GetField("useButton", Private).GetValue(ui);
        Require(button.gameObject.activeSelf && label.text == "Cầm", "Missing Cầm button for " + id);
        button.onClick.Invoke();
        tools = player.GetComponent<PlayerCleaningTools>();
        Require(tools != null && tools.HeldItemId == id && label.text == "Cất", "Inventory did not equip " + id);
        Require(player.GetComponent<PlayerCombat>().IsCombatLocked, "Held tool did not guard combat.");
        Require(!player.IsMovementLocked, "Carrying unexpectedly locks walking.");
        result.inventoryButtons = true; ui.Close();
    }
    static void PlaceFor(HouseCleaningSpot spot)
    {
        var cc = player.GetComponent<CharacterController>();
        Vector3 stain = spot.WorkPoint(player.transform.position);
        Transform shoulder = player.GetComponentInChildren<Animator>().GetBoneTransform(HumanBodyBones.RightUpperArm);
        Vector3 old = player.transform.position;
        cc.enabled = false;
        Debug.Log($"[CleaningPlacement] {spot.SpotId}, controller height={cc.height}, center={cc.center}, radius={cc.radius}, scale={player.transform.lossyScale}, stain={stain:F3}");
        foreach (float radius in new[] { .4f, .5f, .65f, .8f, 1f, 1.2f })
        for (int angle = 0; angle < 16; angle++)
        {
            Vector3 offset = Quaternion.Euler(0, angle * 22.5f, 0) * Vector3.back * radius;
            Vector3 point = stain + offset;
            var hits = Physics.RaycastAll(point + Vector3.up * 2, Vector3.down, 5, ~0, QueryTriggerInteraction.Ignore)
                .Where(h => !h.collider.transform.IsChildOf(player.transform) && h.normal.y > .7f &&
                    h.point.y <= stain.y - (spot.SpotId.StartsWith("wipe") ? .25f : -.1f)).OrderByDescending(h => h.point.y).ToArray();
            if (hits.Length == 0) continue;
            Vector3 centerOffset = player.transform.TransformVector(cc.center);
            float height = cc.height * Mathf.Abs(player.transform.lossyScale.y);
            point.y = hits[0].point.y - centerOffset.y + height * .5f + .03f;
            player.transform.SetPositionAndRotation(point, Quaternion.LookRotation(new Vector3(stain.x - point.x, 0, stain.z - point.z)));
            Physics.SyncTransforms();
            Vector3 target = spot.WorkPoint(point) + Vector3.up * (spot.SpotId.StartsWith("sweep") ? 1f : .025f);
            var animator = player.GetComponentInChildren<Animator>();
            float reach = Vector3.Distance(shoulder.position, animator.GetBoneTransform(HumanBodyBones.RightLowerArm).position) +
                Vector3.Distance(animator.GetBoneTransform(HumanBodyBones.RightLowerArm).position, animator.GetBoneTransform(HumanBodyBones.RightHand).position);
            float radiusCheck = cc.radius * Mathf.Max(Mathf.Abs(player.transform.lossyScale.x), Mathf.Abs(player.transform.lossyScale.z)) * .9f;
            var overlaps = Physics.OverlapCapsule(point + centerOffset + Vector3.down * (height * .5f - radiusCheck),
                point + centerOffset + Vector3.up * (height * .5f - radiusCheck), radiusCheck, ~0, QueryTriggerInteraction.Ignore);
            // Contact with the supporting uneven paving is expected; the real
            // CharacterController settles on it on the next PlayerLoop tick.
            var blockers = overlaps.Where(c => !c.transform.IsChildOf(player.transform) && c != hits[0].collider).ToArray();
            if (blockers.Length > 0)
            { if (radius == .5f) Debug.Log($"[CleaningPlacement] rejected {point:F3}: {string.Join(",", blockers.Select(c => c.name))}"); continue; }
            if (Vector3.Distance(shoulder.position, target) <= reach + .15f) { cc.enabled = true; return; }
        }
        player.transform.position = old; cc.enabled = true;
        throw new InvalidOperationException("No tested reachable placement near " + spot.SpotId);
    }
    static void StowThroughInventory()
    {
        var ui = InventoryUI.Instance; ui.Open();
        typeof(InventoryUI).GetField("selectedId", Private).SetValue(ui, tools.HeldItemId);
        typeof(InventoryUI).GetMethod("Refresh", Private).Invoke(ui, null);
        var label = (Text)typeof(InventoryUI).GetField("useButtonLabel", Private).GetValue(ui);
        Require(label.text == "Cất", "Missing Cất button.");
        ((Button)typeof(InventoryUI).GetField("useButton", Private).GetValue(ui)).onClick.Invoke();
        Require(!tools.IsHolding && !tools.IsCleaning && label.text == "Cầm", "Cất did not clear equipment/action.");
        ui.Close();
    }
    static void Tick()
    {
        if (finished || !EditorApplication.isPlaying || EditorApplication.isCompiling || Now < next) return;
        try
        {
            Require(Now < deadline, "Smoke timed out.");
            switch (stage)
            {
                case 0:
                    player = UnityEngine.Object.FindFirstObjectByType<PlayerMovement>();
                    Require(player != null, "Missing Player.");
                    if (!player.isActiveAndEnabled || player.IsMovementLocked) { next = Now + .2; break; }
                    QuestManager.Instance.StartQuest(QuestManager.HouseCleaningQuestId);
                    InventoryManager.Instance.Add("broom", 1); InventoryManager.Instance.Add("cleaning_cloth", 1);
                    spots = UnityEngine.Object.FindObjectsByType<HouseCleaningSpot>(FindObjectsSortMode.None).OrderBy(s => s.SpotId).ToArray();
                    Require(spots.Length == 5, "Expected five existing spots.");
                    EquipThroughInventory("broom"); stage = 1; next = Now + .4;
                    break;
                case 1:
                    PlaceFor(spots[0]);
                    stage = 11; next = Now + .2;
                    break;
                case 11:
                    Require(tools.TryClean(spots[0], out string fail), "Cannot begin sweep: " + fail);
                    Require(!tools.TryClean(spots[0], out _), "Allowed spam E."); result.noSpam = true;
                    StowThroughInventory();
                    Require(!QuestManager.Instance.IsHouseSpotCleaned(spots[0].SpotId) && !player.IsMovementLocked, "Cancelled work committed or kept lock.");
                    result.cancelledWithoutProgress = true;
                    EquipThroughInventory("broom"); stage = 2; next = Now + .25;
                    break;
                case 2:
                    var spot = spots[spotIndex]; string required = QuestManager.HouseSpotTool(spot.SpotId);
                    if (tools.HeldItemId != required)
                    {
                        EquipThroughInventory(required);
                        // Closing Inventory deliberately blocks gameplay for that frame.
                        next = Now + .15; break;
                    }
                    PlaceFor(spot);
                    next = Now + .2; stage = 21;
                    break;
                case 21:
                    Require(tools.TryClean(spots[spotIndex], out string message), "Cannot clean " + spots[spotIndex].SpotId + ": " + message);
                    Require(player.IsMovementLocked, "Movement was not locked during work.");
                    Time.timeScale = 0; next = Now + .25; stage = 3;
                    break;
                case 3:
                    Require(tools.IsCleaning && !QuestManager.Instance.IsHouseSpotCleaned(spots[spotIndex].SpotId), "Paused work completed.");
                    result.pause = true; Time.timeScale = 1; stage = 4;
                    break;
                case 4:
                    float elapsed = (float)typeof(PlayerCleaningTools).GetField("elapsed", Private).GetValue(tools);
                    if (elapsed < .6f) break;
                    Require(tools.IsCleaning, "Capture missed the active cleaning pose.");
                    Time.timeScale = 0;
                    captureDone = false;
                    tools.StartCoroutine(Capture("working_" + spots[spotIndex].SpotId));
                    stage = 40;
                    break;
                case 40:
                    if (!captureDone) break;
                    Time.timeScale = 1; stage = 5;
                    break;
                case 5:
                    if (tools.IsCleaning) break;
                    Require(!tools.IsCleaning && QuestManager.Instance.IsHouseSpotCleaned(spots[spotIndex].SpotId), "Work did not commit: " + spots[spotIndex].SpotId);
                    Require(!player.IsMovementLocked && tools.IsHolding, "Completion lost equipment or retained movement lock.");
                    result.cleaned++;
                    if (++spotIndex < spots.Length) { stage = 2; break; }
                    result.noConsumption = InventoryManager.Instance.Count("broom") == 1 && InventoryManager.Instance.Count("cleaning_cloth") == 1;
                    Require(result.noConsumption, "Tool was consumed.");
                    StowThroughInventory();
                    SceneManager.LoadScene("02_House"); next = Now + 1; stage = 6;
                    break;
                case 6:
                    Require(UnityEngine.Object.FindFirstObjectByType<PlayerCleaningTools>() == null, "Carried visual leaked across scene load.");
                    foreach (var id in new[] { "sweep_01", "sweep_02", "sweep_03", "wipe_01", "wipe_02" }) Require(QuestManager.Instance.IsHouseSpotCleaned(id), "Lost saved progress.");
                    result.reloadedProgress = true; result.passed = true; Finish();
                    break;
            }
        }
        catch (Exception error) { result.error = error.ToString(); Finish(); }
    }
    static IEnumerator Capture(string name)
    {
        Directory.CreateDirectory(Folder);
        var held = (GameObject)typeof(PlayerCleaningTools).GetField("held", Private).GetValue(tools);
        var itemRenderers = held.GetComponentsInChildren<Renderer>(true);
        var bounds = itemRenderers[0].bounds;
        foreach (var renderer in itemRenderers) bounds.Encapsulate(renderer.bounds);
        Debug.Log($"[CleaningToolsSmoke] {name}: held={tools.HeldItemId}, world size={bounds.size:F3}, active={held.activeInHierarchy}, right hand={held.transform.parent.position:F3}, grip={held.transform.position:F3}");
        Debug.Log($"[CleaningToolsSmoke] requested palm={(Vector3)typeof(PlayerCleaningTools).GetField("requestedPalm", Private).GetValue(tools):F3}; goal frame={(Quaternion)typeof(PlayerCleaningTools).GetField("goalRotationOffset", Private).GetValue(tools)}");
        var renderers = player.GetComponentsInChildren<Renderer>(true);
        var layers = renderers.Select(r => r.gameObject.layer).ToArray();
        var cameraObject = new GameObject("Cleaning tool test camera");
        var camera = cameraObject.AddComponent<Camera>();
        var rt = new RenderTexture(640, 640, 24); var previous = RenderTexture.active;
        var texture = new Texture2D(640, 640, TextureFormat.RGB24, false);
        try
        {
            foreach (var renderer in renderers) renderer.gameObject.layer = 31;
            camera.cullingMask = 1 << 31; camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.2f, .23f, .26f); camera.fieldOfView = 36;
            camera.transform.position = player.transform.position + player.transform.TransformDirection(new Vector3(2.3f, 1.5f, 3));
            camera.transform.LookAt(player.transform.position + Vector3.up * .9f);
            camera.targetTexture = rt;
            // Let the real PlayerLoop update animation, native Humanoid IK and
            // skinning before reading the render target (Editor update is earlier).
            yield return null;
            yield return null;
            RenderTexture.active = rt;
            texture.ReadPixels(new Rect(0, 0, 640, 640), 0, 0); texture.Apply();
            File.WriteAllBytes(Folder + "/" + name + ".png", texture.EncodeToPNG());
        }
        finally
        {
            for (int i = 0; i < renderers.Length; i++) if (renderers[i] != null) renderers[i].gameObject.layer = layers[i];
            camera.targetTexture = null; RenderTexture.active = previous;
            UnityEngine.Object.DestroyImmediate(cameraObject); UnityEngine.Object.DestroyImmediate(texture); UnityEngine.Object.DestroyImmediate(rt);
            captureDone = true;
        }
    }
    static void Finish()
    {
        finished = true; Time.timeScale = 1; EditorApplication.update -= Tick;
        Directory.CreateDirectory(Folder); File.WriteAllText(Folder + "/playmode-result.json", JsonUtility.ToJson(result, true));
        Debug.Log("[CleaningToolsSmoke] " + (result.passed ? "PASS" : result.error)); EditorApplication.isPlaying = false;
    }
    static void OnState(PlayModeStateChange state)
    {
        if (state != PlayModeStateChange.EnteredEditMode || !finished) return;
        EditorApplication.playModeStateChanged -= OnState;
        EditorSettings.enterPlayModeOptionsEnabled = previousOptionsEnabled; EditorSettings.enterPlayModeOptions = previousOptions;
        EditorApplication.Exit(result.passed ? 0 : 1);
    }
}
