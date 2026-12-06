using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Dua kich thuoc vat trong MapCho ve ti le nguoi that (nhan vat cao 1.8 m).
/// Do chieu cao that cua tung vat trong scene (Renderer bounds), roi phong / thu ca vat quanh goc,
/// giu chan cham dat va giu nguyen vi tri. Chi sua vat lech qua 12% so voi chieu cao muc tieu.
/// Menu: Tools > TetIsHome > Market > Fix Object Scale (Ctrl+Z de hoan tac ca lan chinh).
/// Cac builder cu (Integrate New Tet Market Assets...) da duoc doi chieu cao muc tieu cho khop.
/// </summary>
public static class MarketScaleFixer
{
    private const string MarketScenePath = "Assets/Project/Scenes/04_Market/MapCho.unity";
    private const float Tolerance = 0.12f;

    /// <summary>Quy tac: chuoi khop duong dan prefab (hoac ten vat) -> chieu cao muc tieu (m).</summary>
    private static readonly (string match, float height, string label)[] Rules =
    {
        ("TetMarketAssets/TetStall", 3.4f, "Gian hang"),
        ("TetMarketAssets/UmbrellaStall", 3.4f, "Gian hang"),
        ("TetMarketAssets/FlowerMarketStall", 3.4f, "Gian hang"),
        ("TetMarketAssets/FruitMarket", 3.4f, "Gian hang"),
        ("TetMarketAssets/CalligraphyStall", 3.4f, "Gian hang"),
        ("TetMarketAssets/VietnameseFruitStand", 3.4f, "Gian hang"),
        ("TetMarketAssets/FestivalGate", 6f, "Cong cho"),
        ("TetMarketAssets/Kumquat", 1.8f, "Cay quat (chau)"),
        ("TetMarketAssets/Chrysanthemum", 1f, "Khom cuc vang"),
        ("GoldenBlossomBonsai", 1.6f, "Bonsai mai vang"),
        ("PottedCherryBlossom", 2f, "Chau dao"),
        ("CherryBlossomTree", 10f, "Cay dao trung tam"),
        ("OldQuarterCalligrapher", 1.45f, "Ong do (ngoi + ban)"),
    };

    [MenuItem("Tools/TetIsHome/Market/Fix Object Scale", priority = 0)]
    public static void FixScale()
    {
        var scene = SceneManager.GetActiveScene();
        if (scene.path != MarketScenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            scene = EditorSceneManager.OpenScene(MarketScenePath, OpenSceneMode.Single);
        }

        Undo.IncrementCurrentGroup();
        int undoGroup = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Chinh ti le cho");

        var report = new StringBuilder();
        int changed = 0;
        foreach (var root in PrefabRoots(scene))
        {
            string key = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(root) + "|" + root.name;
            var rule = Rules.FirstOrDefault(r => key.IndexOf(r.match, StringComparison.OrdinalIgnoreCase) >= 0);
            if (rule.match == null)
                continue;

            var bounds = VisualBounds(root);
            if (bounds.size.y < 0.01f)
                continue;

            float factor = rule.height / bounds.size.y;
            if (Mathf.Abs(factor - 1f) <= Tolerance)
                continue;

            float bottom = bounds.min.y;
            Undo.RecordObject(root.transform, "Chinh ti le");
            root.transform.localScale *= factor;
            // Giu chan cham dat: dua day bounds ve cho cu
            float newBottom = VisualBounds(root).min.y;
            root.transform.position += Vector3.up * (bottom - newBottom);
            PrefabUtility.RecordPrefabInstancePropertyModifications(root.transform);

            changed++;
            report.AppendLine($"- {rule.label}: {root.name}  {bounds.size.y:F1} m -> {rule.height:F1} m");
        }

        Undo.CollapseUndoOperations(undoGroup);

        if (changed == 0)
        {
            EditorUtility.DisplayDialog("Ti le cho", "Moi vat da dung ti le, khong can chinh.", "OK");
            return;
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        string text = "Da chinh " + changed + " vat ve ti le nguoi (cao 1.8 m):\n" + report;
        Debug.Log("[MarketScale] " + text);

        bool placeNpcs = EditorUtility.DisplayDialog("Ti le cho",
            text + "\nDat lai NPC cho khop gian hang moi?", "Dat lai NPC", "De sau");
        if (placeNpcs)
            NpcSetupTools.PlaceMarketNpcs();
    }

    /// <summary>Goc prefab ngoai cung trong scene (moi vat dat vao cho la mot prefab instance).</summary>
    private static IEnumerable<GameObject> PrefabRoots(Scene scene)
    {
        var seen = new HashSet<GameObject>();
        foreach (var top in scene.GetRootGameObjects())
        foreach (var t in top.GetComponentsInChildren<Transform>(true))
        {
            var root = PrefabUtility.GetOutermostPrefabInstanceRoot(t.gameObject);
            if (root != null && seen.Add(root))
                yield return root;
        }
    }

    /// <summary>Bounds cua phan nhin thay (MeshRenderer / SkinnedMeshRenderer, bo qua hat, vung trigger).</summary>
    internal static Bounds VisualBounds(GameObject go)
    {
        var renderers = go.GetComponentsInChildren<Renderer>(true)
            .Where(r => r is MeshRenderer || r is SkinnedMeshRenderer)
            .ToArray();
        if (renderers.Length == 0)
            return new Bounds(go.transform.position, Vector3.zero);

        var bounds = renderers[0].bounds;
        foreach (var r in renderers)
            bounds.Encapsulate(r.bounds);
        return bounds;
    }
}
