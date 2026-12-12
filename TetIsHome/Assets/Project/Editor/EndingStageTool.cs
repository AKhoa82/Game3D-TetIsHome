using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Tao prefab "SanDinh" (san dinh + cay mai + do trang tri xung quanh) bang cach CHEP tu map 3
/// roi dat vao scene 07_Ending. Map 3 (cua Khoa) chi duoc mo de doc, khong luu gi vao do.
/// Menu: Tools > TetIsHome > Ending > Tao prefab San dinh tu map 3 + dat vao 07_Ending.
/// </summary>
public static class EndingStageTool
{
    private const string Map3Path = "Assets/Project/Scenes/03_ResidentialArea/03_ResidentialArea.unity";
    private const string EndingPath = "Assets/Project/Scenes/07_Ending/07_Ending.unity";
    private const string PrefabFolder = "Assets/Project/Prefabs/Ending";
    private const string PrefabPath = PrefabFolder + "/SanDinh.prefab";
    private const string EmbeddedFolder = PrefabFolder + "/SanDinh_Assets";

    /// <summary>Lay moi thu co tam cach giua san dinh trong ban kinh nay (met, mat phang XZ).</summary>
    private const float Radius = 32f;
    /// <summary>Nhom to hon muc nay thi xet tung object con thay vi lay ca nhom.</summary>
    private const float MaxGroupSize = 24f;

    /// <summary>Lay nguyen ca nhom (san dinh).</summary>
    private static readonly string[] WholeRoots = { "CommunalHouse", "CommunalCourtyardDetails" };
    /// <summary>Khong lay (gameplay, camera...). So sanh voi ten object goc / dau ten.</summary>
    private static readonly string[] SkipPrefixes =
        { "Main Camera", "EventSystem", "Portal", "Spawn", "QuestItems", "Directional Light", "Player", "NPC", "Enemy" };

    [MenuItem("Tools/TetIsHome/Ending/Tao prefab San dinh tu map 3 + dat vao 07_Ending", priority = 41)]
    public static void BuildAndPlace()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogError("[Ending] Thoat Play roi chay lai menu nay.");
            return;
        }

        if (!File.Exists(EndingPath))
        {
            Debug.LogError("[Ending] Chua co " + EndingPath + ". Chay menu 'Tao scene 07_Ending' truoc.");
            return;
        }

        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        Vector3 center;
        Vector3 houseCenter;
        var log = new StringBuilder();
        if (!BuildPrefab(out center, out houseCenter, log))
            return;

        PlaceInEndingScene(center, houseCenter, log);
        Debug.Log(log.ToString());

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab != null)
            EditorGUIUtility.PingObject(prefab);
    }

    // ------------------------------------------------------------------ prefab

    private static bool BuildPrefab(out Vector3 center, out Vector3 houseCenter, StringBuilder log)
    {
        center = houseCenter = Vector3.zero;

        var map3 = SceneManager.GetSceneByPath(Map3Path);
        bool openedMap3 = !map3.IsValid() || !map3.isLoaded;
        if (openedMap3)
        {
            try
            {
                map3 = EditorSceneManager.OpenScene(Map3Path, OpenSceneMode.Additive);
            }
            catch (System.Exception e)
            {
                Debug.LogError("[Ending] Khong mo duoc map 3: " + e.Message + "\nHay mo mot scene da luu (vd MapCho) roi chay lai.");
                return false;
            }
        }

        var preview = EditorSceneManager.NewPreviewScene();
        try
        {
            var roots = map3.GetRootGameObjects();
            var ground = FindDeep(roots, "CourtyardGround");
            var house = roots.FirstOrDefault(r => r.name == "CommunalHouse");
            if (house == null)
            {
                Debug.LogError("[Ending] Map 3 khong co object 'CommunalHouse' (san dinh). Ten da doi?");
                return false;
            }

            houseCenter = TryBounds(house, out var hb) ? hb.center : house.transform.position;
            center = ground != null && TryBounds(ground, out var gb) ? gb.center : houseCenter;
            center.y = ground != null ? ground.transform.position.y : 0f;

            // Chon object
            var picked = new List<GameObject>();
            foreach (var root in roots)
            {
                if (!root.activeInHierarchy || Skip(root.name))
                    continue;

                if (WholeRoots.Contains(root.name))
                {
                    picked.Add(root);
                    continue;
                }

                // Mat dat (Terrain) giu nguyen de canh co nen
                if (root.GetComponentInChildren<Terrain>() != null)
                {
                    foreach (var terrain in root.GetComponentsInChildren<Terrain>())
                        picked.Add(terrain.gameObject);
                    continue;
                }

                PickNear(root, center, picked);
            }

            // Chep sang scene tam
            var prefabRoot = new GameObject("SanDinh");
            SceneManager.MoveGameObjectToScene(prefabRoot, preview);
            var groups = new Dictionary<string, Transform>();
            int linkedPrefabs = 0;
            foreach (var original in picked)
            {
                string groupName = original.transform.root.name;
                if (!groups.TryGetValue(groupName, out var group))
                {
                    group = new GameObject(groupName).transform;
                    group.SetParent(prefabRoot.transform, false);
                    groups[groupName] = group;
                }

                var t = original.transform;
                var copy = CopyKeepingPrefabs(original, preview, ref linkedPrefabs);
                copy.name = original.name;
                copy.transform.SetParent(group, false);
                copy.transform.SetPositionAndRotation(t.position, t.rotation);
                copy.transform.localScale = t.lossyScale;
            }

            int removedScripts = StripGameplay(prefabRoot);
            int savedAssets = SaveEmbeddedAssets(prefabRoot);

            Directory.CreateDirectory(PrefabFolder);
            PrefabUtility.SaveAsPrefabAsset(prefabRoot, PrefabPath, out bool ok);
            if (!ok)
            {
                Debug.LogError("[Ending] Khong luu duoc " + PrefabPath);
                return false;
            }

            log.Append("[Ending] Da tao ").Append(PrefabPath).Append(" tu map 3: ").Append(picked.Count)
                .Append(" object trong ban kinh ").Append(Radius).Append(" m quanh san dinh ").Append(center.ToString("F1"));
            foreach (var pair in groups)
                log.Append("\n  ").Append(pair.Key).Append(": ").Append(pair.Value.childCount);
            log.Append("\n  Giu lien ket ").Append(linkedPrefabs).Append(" prefab goc (file nhe, model goc doi thi tu cap nhat)");
            log.Append("\n  Bo ").Append(removedScripts).Append(" script gameplay (quest, NPC, cong chuyen map...)");
            if (savedAssets > 0)
                log.Append("\n  Luu them ").Append(savedAssets).Append(" mesh/material nam trong scene vao ").Append(EmbeddedFolder);
            log.Append("\n  Map 3 khong bi sua.");
            return true;
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(preview);
            if (openedMap3 && map3.IsValid())
                EditorSceneManager.CloseScene(map3, true); // dong, KHONG luu
        }
    }

    /// <summary>
    /// Chep mot object sang scene tam. Object la prefab (model, nha, den...) thi tao lai instance cua prefab
    /// goc kem cac chinh sua cua map 3, thay vi bung ra thanh hang nghin object (prefab se rat nang).
    /// </summary>
    private static GameObject CopyKeepingPrefabs(GameObject original, Scene target, ref int linked)
    {
        var instance = TryInstantiateLinked(original, target);
        if (instance != null)
        {
            linked++;
            return instance;
        }

        // Object thuong: chep ca cay, roi thay cac prefab con bang ban co lien ket
        var copy = Object.Instantiate(original);
        SceneManager.MoveGameObjectToScene(copy, target);
        ReplaceNestedPrefabs(original.transform, copy.transform, target, ref linked);
        return copy;
    }

    private static void ReplaceNestedPrefabs(Transform original, Transform copy, Scene target, ref int linked)
    {
        int count = Mathf.Min(original.childCount, copy.childCount);
        for (int i = 0; i < count; i++)
        {
            var o = original.GetChild(i);
            var c = copy.GetChild(i);
            var instance = TryInstantiateLinked(o.gameObject, target);
            if (instance == null)
            {
                ReplaceNestedPrefabs(o, c, target, ref linked);
                continue;
            }

            linked++;
            instance.name = o.name;
            instance.SetActive(o.gameObject.activeSelf);
            instance.transform.SetParent(c.parent, false);
            instance.transform.localPosition = c.localPosition;
            instance.transform.localRotation = c.localRotation;
            instance.transform.localScale = c.localScale;
            instance.transform.SetSiblingIndex(i);
            Object.DestroyImmediate(c.gameObject);
        }
    }

    /// <summary>Instance moi cua prefab goc + overrides cua map 3. Null neu object khong phai goc cua prefab instance.</summary>
    private static GameObject TryInstantiateLinked(GameObject original, Scene target)
    {
        if (!PrefabUtility.IsOutermostPrefabInstanceRoot(original))
            return null;

        var source = PrefabUtility.GetCorrespondingObjectFromSource(original);
        if (source == null)
            return null;

        var instance = PrefabUtility.InstantiatePrefab(source, target) as GameObject;
        if (instance == null)
            return null;

        var mods = PrefabUtility.GetPropertyModifications(original);
        if (mods != null && mods.Length > 0)
            PrefabUtility.SetPropertyModifications(instance, mods);
        return instance;
    }

    private static bool Skip(string name)
    {
        return SkipPrefixes.Any(p => name.StartsWith(p, System.StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Lay nhom nho nam gon trong ban kinh; nhom lon thi xet tung con.</summary>
    private static void PickNear(GameObject node, Vector3 center, List<GameObject> picked)
    {
        if (!node.activeInHierarchy || Skip(node.name))
            return;
        if (!TryBounds(node, out var bounds))
            return;

        var flat = new Vector2(bounds.center.x - center.x, bounds.center.z - center.z);
        float size = Mathf.Max(bounds.size.x, bounds.size.z);

        if (size <= MaxGroupSize || node.transform.childCount == 0)
        {
            if (flat.magnitude <= Radius && size <= Radius * 2f)
                picked.Add(node);
            return;
        }

        // Nhom lon nhung khong cham vung san dinh -> bo qua ca nhom
        if (flat.magnitude - size * 0.75f > Radius)
            return;

        foreach (Transform child in node.transform)
            PickNear(child.gameObject, center, picked);
    }

    private static bool TryBounds(GameObject go, out Bounds bounds)
    {
        bounds = default;
        bool any = false;
        foreach (var r in go.GetComponentsInChildren<Renderer>())
        {
            if (r is ParticleSystemRenderer)
                continue;
            if (!any) { bounds = r.bounds; any = true; }
            else bounds.Encapsulate(r.bounds);
        }

        return any;
    }

    private static GameObject FindDeep(GameObject[] roots, string name)
    {
        foreach (var root in roots)
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == name)
                return t.gameObject;
        return null;
    }

    /// <summary>Bo script cua game (quest, NPC, cong chuyen map...), chi giu hinh + den + animator.</summary>
    private static int StripGameplay(GameObject root)
    {
        int removed = 0;
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            removed += GameObjectUtility.RemoveMonoBehavioursWithMissingScript(t.gameObject);

        // Nhieu vong vi RequireComponent co the chan xoa theo thu tu
        for (int pass = 0; pass < 4; pass++)
        {
            bool any = false;
            foreach (var mb in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (mb == null || mb.GetType().Assembly.GetName().Name != "Assembly-CSharp")
                    continue;
                if (mb.GetType() == typeof(NightLight))
                    continue; // den tu chinh tay van sang dem
                Object.DestroyImmediate(mb);
                removed++;
                any = true;
            }

            if (!any)
                break;
        }

        return removed;
    }

    /// <summary>Mesh / material tao bang code chi nam trong scene -> luu thanh file de prefab khong mat hinh.</summary>
    private static int SaveEmbeddedAssets(GameObject root)
    {
        var saved = new Dictionary<Object, Object>();
        int count = 0;

        Object Persist(Object source, string extension)
        {
            if (source == null || AssetDatabase.Contains(source))
                return source;
            if (saved.TryGetValue(source, out var existing))
                return existing;

            Directory.CreateDirectory(EmbeddedFolder);
            var copy = Object.Instantiate(source);
            string safe = string.Concat((source.name ?? "obj").Split(Path.GetInvalidFileNameChars()));
            string path = AssetDatabase.GenerateUniqueAssetPath(EmbeddedFolder + "/" + safe + extension);
            AssetDatabase.CreateAsset(copy, path);
            saved[source] = copy;
            count++;
            return copy;
        }

        foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            mf.sharedMesh = (Mesh)Persist(mf.sharedMesh, ".asset");
        foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            smr.sharedMesh = (Mesh)Persist(smr.sharedMesh, ".asset");
        foreach (var mc in root.GetComponentsInChildren<MeshCollider>(true))
            mc.sharedMesh = (Mesh)Persist(mc.sharedMesh, ".asset");
        foreach (var r in root.GetComponentsInChildren<Renderer>(true))
        {
            var mats = r.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < mats.Length; i++)
            {
                var m = (Material)Persist(mats[i], ".mat");
                if (m != mats[i]) { mats[i] = m; changed = true; }
            }
            if (changed) r.sharedMaterials = mats;
        }

        if (count > 0)
            AssetDatabase.SaveAssets();
        return count;
    }

    // ------------------------------------------------------------------ dat vao 07_Ending

    private static void PlaceInEndingScene(Vector3 center, Vector3 houseCenter, StringBuilder log)
    {
        var scene = SceneManager.GetSceneByPath(EndingPath);
        bool opened = !scene.IsValid() || !scene.isLoaded;
        if (opened)
            scene = EditorSceneManager.OpenScene(EndingPath, OpenSceneMode.Additive);

        try
        {
            var roots = scene.GetRootGameObjects();

            // Chay lai menu: thay ban cu
            foreach (var old in roots.Where(r => r.name == "SanDinh"))
                Object.DestroyImmediate(old);

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            instance.name = "SanDinh";
            instance.transform.SetSiblingIndex(1);

            // Camera nhin vao dinh tu phia san
            var dir = houseCenter - center;
            dir.y = 0f;
            dir = dir.sqrMagnitude < 0.01f ? Vector3.forward : dir.normalized;
            var cameraGO = roots.FirstOrDefault(r => r != null && r.GetComponent<Camera>() != null);
            if (cameraGO != null)
            {
                cameraGO.transform.position = center - dir * 16f + Vector3.up * 5f;
                cameraGO.transform.LookAt(center + dir * 4f + Vector3.up * 2f);
                var cam = cameraGO.GetComponent<Camera>();
                cam.clearFlags = CameraClearFlags.Skybox;
                cam.farClipPlane = 600f;
            }

            // 3 nhom canh rieng dat giua san cho de keo tha
            foreach (var root in roots)
            {
                if (root != null && root.name.StartsWith("Ending_"))
                    root.transform.position = center;
            }

            // Anh sang dem giao thua: luon 23:59, den long tu sang
            if (!roots.Any(r => r != null && r.GetComponent<DayNightSceneSettings>() != null))
            {
                var lighting = new GameObject("Lighting (dem giao thua)");
                SceneManager.MoveGameObjectToScene(lighting, scene);
                var settings = lighting.AddComponent<DayNightSceneSettings>();
                settings.alwaysMidnight = true;
                settings.moonIntensity = 0.25f;
                lighting.AddComponent<DayNightLighting>();
                lighting.AddComponent<LanternNightGlow>();

                var moon = new GameObject("Moon");
                SceneManager.MoveGameObjectToScene(moon, scene);
                var light = moon.AddComponent<Light>();
                light.type = LightType.Directional;
                light.color = new Color(0.62f, 0.7f, 1f);
                light.intensity = 1f;
                light.shadows = LightShadows.Soft;
                moon.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
                settings.sun = light;
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            log.Append("\n[Ending] Da dat SanDinh vao ").Append(EndingPath)
                .Append(", chinh camera nhin vao dinh, them anh sang dem giao thua.");
        }
        finally
        {
            if (opened && scene.IsValid())
                EditorSceneManager.CloseScene(scene, true);
        }
    }
}
