using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Scoped, repeatable setup; writes only Scene 03 and the li_xi quest asset.</summary>
public static class ResidentialLuckyMoneySetup
{
    public const string ScenePath = "Assets/Project/Scenes/03_ResidentialArea/03_ResidentialArea.unity";
    private const string ReportFolder = "../SceneLayoutReview/LuckyMoney_20261212";

    [MenuItem("Tools/TetIsHome/Quests/Configure Residential Lucky Money")]
    public static void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Stop Play Mode before configuring the quest.");
        var scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath)
        {
            if (scene.isDirty) throw new InvalidOperationException("Save the open scene first; no unsaved scene will be replaced.");
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }
        Directory.CreateDirectory(ReportFolder);
        string backup = Path.Combine(ReportFolder, "03_ResidentialArea.before-setup.unity");
        if (!File.Exists(backup)) File.Copy(ScenePath, backup);

        var original = All<NPCController>(scene).Where(n => n.NpcId == "be_na" || n.NpcId == "be_bi").ToArray();
        if (original.Length != 2) throw new InvalidOperationException("Expected exactly Be Na and Be Bi.");
        var originalJson = original.Select(EditorJsonUtility.ToJson).ToArray();
        var originalPositions = original.Select(n => n.transform.position).ToArray();
        var na = original.Single(n => n.NpcId == "be_na");
        var report = new List<string>();
        Physics.SyncTransforms();
        foreach (var npc in original)
        {
            if (npc.GetComponent<LuckyMoneyRecipient>() == null) Undo.AddComponent<LuckyMoneyRecipient>(npc.gameObject);
        }
        var ti = All<NPCController>(scene).SingleOrDefault(n => n.NpcId == "be_ti");
        if (ti == null)
        {
            Vector3 position = FindKidPosition(na, scene);
            var clone = UnityEngine.Object.Instantiate(na.gameObject, na.transform.parent);
            Undo.RegisterCreatedObjectUndo(clone, "Add Be Ti");
            clone.name = "NPC - Be Ti";
            clone.transform.SetPositionAndRotation(position, Quaternion.Euler(0, 180, 0));
            ti = clone.GetComponent<NPCController>();
            ti.Configure("be_ti", "Bé Tí", NpcState.Idle, Color.white);
            ti.SetPatrol(new List<Transform>(), 1.3f, 2.5f);
            ti.SetFollow(null, Vector3.zero, null);
            ti.ClearDialogues();
            ti.SetDefaultLines(new GuideLine("Bé Tí", "Anh ơi, Tết này em cũng muốn phụ bà gói bánh chưng!"));
            ti.SetIdleStartTime(0.35f);
            // Do not inherit any unrelated scene/prefab listeners from the cloned child.
            var serialized = new SerializedObject(ti);
            serialized.FindProperty("onTalkStarted.m_PersistentCalls.m_Calls").ClearArray();
            serialized.FindProperty("onTalkFinished.m_PersistentCalls.m_Calls").ClearArray();
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
        if (ti.GetComponent<LuckyMoneyRecipient>() == null) Undo.AddComponent<LuckyMoneyRecipient>(ti.gameObject);
        var tiGround = Ground(ti.transform.position);
        ti.transform.position = tiGround.point;
        report.Add($"Be Ti: {ti.transform.position:F3}; existing kid model/controller reused, Idle, no old patrol route modified.");

        var pickups = All<PickupItem>(scene).Where(IsEnvelope).ToList();
        if (pickups.Count == 0) throw new InvalidOperationException("Missing original lucky_money pickup.");
        var source = pickups[0];
        int total = pickups.Sum(p => new SerializedObject(p).FindProperty("quantity").intValue);
        for (int i = total; i < 3; i++)
        {
            var clone = UnityEngine.Object.Instantiate(source.gameObject, source.transform.parent);
            Undo.RegisterCreatedObjectUndo(clone, "Add lucky money pickup");
            clone.name = "Pickup_LuckyMoney_" + (i + 1).ToString("00");
            var pickup = clone.GetComponent<PickupItem>();
            var serialized = new SerializedObject(pickup);
            serialized.FindProperty("quantity").intValue = 1;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            // Measured source footprint is 0.511m wide; leave clear space between envelopes.
            Vector3 point = source.transform.position + Vector3.right * (i == 1 ? -0.85f : 0.85f);
            var hit = Ground(point);
            clone.transform.position = point;
            var renderers = clone.GetComponentsInChildren<Renderer>(true);
            float minY = renderers.Min(r => r.bounds.min.y);
            clone.transform.position += Vector3.up * (hit.point.y + 0.008f - minY);
        }
        foreach (var pickup in All<PickupItem>(scene).Where(IsEnvelope))
        {
            var hit = Ground(pickup.transform.position);
            float minY = pickup.GetComponentsInChildren<Renderer>(true).Min(r => r.bounds.min.y);
            pickup.transform.position += Vector3.up * (hit.point.y + 0.008f - minY);
        }

        var quest = AssetDatabase.LoadAssetAtPath<QuestData>("Assets/Project/Resources/Quests/Quest_05_LiXi.asset");
        Undo.RecordObject(quest, "Configure lucky money objectives");
        quest.description = "Tìm đủ ba bao lì xì rồi mừng tuổi Bé Na, Bé Bi và Bé Tí ở sân đình.";
        quest.sequential = false;
        quest.requiresTurnIn = false;
        quest.objectives = new List<QuestObjective>();
        foreach (var pair in new[] { ("be_na", "Bé Na"), ("be_bi", "Bé Bi"), ("be_ti", "Bé Tí") })
            quest.objectives.Add(new QuestObjective { type = ObjectiveType.Custom, targetId = "li_xi:" + pair.Item1,
                amount = 1, description = "Tặng lì xì cho " + pair.Item2, consumeItems = false });
        EditorUtility.SetDirty(quest);
        AssetDatabase.SaveAssetIfDirty(quest);
        if (quest.trustReward != 5 || quest.trustPenalty != 5) throw new InvalidOperationException("Unexpected quest trust values.");
        for (int i = 0; i < original.Length; i++)
            if (EditorJsonUtility.ToJson(original[i]) != originalJson[i] || original[i].transform.position != originalPositions[i])
                throw new InvalidOperationException("Existing NPC configuration was changed.");

        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Cannot save Scene 03.");
        // New objects receive stable scene-local IDs after their first serialization.
        foreach (var pickup in All<PickupItem>(scene).Where(IsEnvelope))
        {
            if (!pickup.AssignEditorPersistentId()) throw new InvalidOperationException("Cannot assign pickup ID.");
            EditorUtility.SetDirty(pickup);
            PrefabUtility.RecordPrefabInstancePropertyModifications(pickup);
        }
        EditorSceneManager.SaveScene(scene);
        scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var envelopes = All<PickupItem>(scene).Where(IsEnvelope).ToArray();
        if (envelopes.Sum(p => new SerializedObject(p).FindProperty("quantity").intValue) < 3 ||
            envelopes.Select(p => p.PersistentId).Distinct().Count() != envelopes.Length)
            throw new InvalidOperationException("Envelope quantity/IDs failed validation.");
        foreach (var npc in All<NPCController>(scene))
            if (QuestManager.IsLuckyMoneyRecipient(npc.NpcId))
            {
                if (npc.GetComponent<LuckyMoneyRecipient>() == null) throw new InvalidOperationException("Recipient missing.");
                report.Add($"NPC {npc.NpcId} | {npc.name} | {npc.transform.position:F3} | state={npc.DefaultState} | Animator={npc.GetComponentInChildren<Animator>()?.runtimeAnimatorController?.name}");
            }
        foreach (var pickup in envelopes) report.Add($"PICKUP {pickup.name} | {pickup.transform.position:F3} | {pickup.PersistentId}");
        File.WriteAllLines(Path.Combine(ReportFolder, "setup-report.txt"), report);
        Debug.Log("LUCKY MONEY SETUP COMPLETE: scene saved/reopened, recipients and pickup IDs verified.");
    }

    private static bool IsEnvelope(PickupItem pickup) => new SerializedObject(pickup).FindProperty("itemID").stringValue == "lucky_money";

    private static RaycastHit Ground(Vector3 point)
    {
        var hits = Physics.RaycastAll(point + Vector3.up * 1.5f, Vector3.down, 3f, ~0, QueryTriggerInteraction.Ignore)
            .Where(h => h.normal.y > 0.85f && h.collider.GetComponentInParent<NPCController>() == null &&
                h.collider.GetComponentInParent<PickupItem>() == null && h.collider.GetComponentInParent<CharacterController>() == null)
            .OrderBy(h => Mathf.Abs(h.point.y - point.y)).ToArray();
        if (hits.Length == 0) throw new InvalidOperationException("No suitable ground at " + point);
        var ground = hits[0];
        // Courtyard brick overlays are visible geometry with no colliders. Account for
        // their measured, flat render bounds instead of sinking props into that surface.
        foreach (var renderer in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            if (!(renderer.name.StartsWith("CourtyardBrick_") || renderer.name == "CourtyardGround")) continue;
            var b = renderer.bounds;
            if (b.size.y > 0.1f || point.x < b.min.x || point.x > b.max.x || point.z < b.min.z || point.z > b.max.z ||
                b.max.y < ground.point.y || b.max.y > ground.point.y + 0.2f) continue;
            ground.point = new Vector3(ground.point.x, b.max.y, ground.point.z);
        }
        return ground;
    }

    private static Vector3 FindKidPosition(NPCController na, Scene scene)
    {
        foreach (var offset in new[] { new Vector3(-2.5f, 0, 2.5f), new Vector3(-3.5f, 0, 2.5f), new Vector3(-2.5f, 0, 4f) })
        {
            var hit = Ground(na.transform.position + offset);
            Vector3 point = hit.point;
            bool blocked = Physics.OverlapCapsule(point + Vector3.up * 0.35f, point + Vector3.up * 1.2f, 0.3f,
                ~0, QueryTriggerInteraction.Ignore).Any(c => c != hit.collider);
            if (!blocked && All<NPCController>(scene).All(n => Vector3.Distance(n.transform.position, point) > 2f))
                return point;
        }
        throw new InvalidOperationException("No clear, grounded position for Be Ti near the existing kids.");
    }

    public static void InspectBatch()
    {
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var report = new List<string>();
        foreach (var npc in All<NPCController>(scene))
            report.Add($"NPC {npc.NpcId} | {npc.name} | pos={npc.transform.position:F3} scale={npc.transform.lossyScale:F3} state={npc.DefaultState} prefab={PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(npc)}");
        foreach (var pickup in All<PickupItem>(scene))
        {
            var so = new SerializedObject(pickup);
            report.Add($"PICKUP {pickup.name} | item={so.FindProperty("itemID").stringValue} qty={so.FindProperty("quantity").intValue} pos={pickup.transform.position:F3} bounds={Bounds(pickup.gameObject)}");
        }
        foreach (var transform in All<Transform>(scene).Where(t => t.name.Contains("Courtyard") || t.name.Contains("KidRoute") || t.name.Contains("Point A") || t.name.Contains("Point B")))
            report.Add($"LANDMARK {transform.name} | {transform.position:F3} bounds={Bounds(transform.gameObject)}");
        Directory.CreateDirectory(ReportFolder);
        File.WriteAllLines(Path.Combine(ReportFolder, "inspection.txt"), report);
        Debug.Log("LUCKY MONEY INSPECTION COMPLETE");
    }

    private static IEnumerable<T> All<T>(Scene scene) where T : Component =>
        scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true));

    private static string Bounds(GameObject gameObject)
    {
        var renderers = gameObject.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0) return "none";
        var bounds = renderers[0].bounds;
        foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
        return $"center={bounds.center:F3}, size={bounds.size:F3}, min={bounds.min:F3}";
    }
}
