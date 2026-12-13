using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
public static class BeeLeafSceneBaker
{
    private const string MaterialPath = "Assets/Project/Art/Materials/FantasyBee_URP.mat";



    static BeeLeafSceneBaker()
    {
        EditorApplication.delayCall += RefreshOpenSceneIfStale;
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.EnteredEditMode)
                EditorApplication.delayCall += RefreshOpenSceneIfStale;
        };
    }

    private static void RefreshOpenSceneIfStale()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || scene.path !=
            "Assets/Project/Scenes/05_Suburban/05_Suburban.unity") return;
        var assets = Resources.Load<BeeLeafWorldAssets>("World/BeeLeafWorldAssets");
        if (assets == null || assets.dongLeafVisualPrefab == null) return;
        bool wasDirty = scene.isDirty;
        int updated = 0;
        foreach (var root in scene.GetRootGameObjects())
            foreach (var bush in root.GetComponentsInChildren<RegrowingDongLeafBush>(true))
            {
                if (bush.transform.Find("Stalks") == null ||
                    !bush.name.StartsWith("DongLeaf_Bush_")) continue;
                if (!int.TryParse(bush.name.Substring("DongLeaf_Bush_".Length), out int number))
                    continue;
                BeeLeafWorldBootstrap.RebuildBushVisuals(bush, assets.dongLeafVisualPrefab, number - 1);
                updated++;
            }
        Transform forestGroup = null;
        foreach (var root in scene.GetRootGameObjects())
            if (root.name == "WildDongLeaves_AndBees") forestGroup = root.transform;
        if (forestGroup != null && forestGroup.Find("Bee_Forest_03") == null)
        {
            BeeLeafWorldBootstrap.SpreadExistingForestBushes(scene);
            BeeLeafWorldBootstrap.AddExtraForestBees(scene);
            updated++;
        }
        if (updated == 0) return;
        EditorSceneManager.MarkSceneDirty(scene);
        if (!wasDirty) EditorSceneManager.SaveScene(scene);
        Debug.Log("Đã cập nhật lá dong và ong trong scene 05 đang mở.");
    }

    public static void Bake()
    {
        Material beeMaterial = PrepareBeeMaterial();
        BakeOne("Assets/Project/Scenes/03_ResidentialArea/03_ResidentialArea.unity", beeMaterial);
        BakeOne("Assets/Project/Scenes/05_Suburban/05_Suburban.unity", beeMaterial);
        AssetDatabase.SaveAssets();
        Debug.Log("BeeLeafSceneBaker: completed both scenes.");
    }

    public static void Verify()
    {
        VerifyOne("Assets/Project/Scenes/03_ResidentialArea/03_ResidentialArea.unity", 1, 0);
        VerifyOne("Assets/Project/Scenes/05_Suburban/05_Suburban.unity", 4, 6);
    }

    public static void ProbeLeafSize()
    {
        var assets = Resources.Load<BeeLeafWorldAssets>("World/BeeLeafWorldAssets");
        var leaf = Object.Instantiate(assets.dongLeafVisualPrefab);
        Bounds bounds = new Bounds(leaf.transform.position, Vector3.zero);
        foreach (var renderer in leaf.GetComponentsInChildren<Renderer>(true))
            bounds.Encapsulate(renderer.bounds);
        Debug.Log("DongLeaf prefab bounds size=" + bounds.size + " center=" + bounds.center);
        Object.DestroyImmediate(leaf);
    }

    public static void RefreshLeafBushes()
    {
        const string path = "Assets/Project/Scenes/05_Suburban/05_Suburban.unity";
        Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        var assets = Resources.Load<BeeLeafWorldAssets>("World/BeeLeafWorldAssets");
        if (assets == null || assets.dongLeafVisualPrefab == null)
            throw new System.InvalidOperationException("Thiếu prefab lá dong trong BeeLeafWorldAssets");
        int updated = 0;
        foreach (var root in scene.GetRootGameObjects())
        {
            if (root.name != "WildDongLeaves_AndBees") continue;
            foreach (var bush in root.GetComponentsInChildren<RegrowingDongLeafBush>(true))
            {
                if (!bush.name.StartsWith("DongLeaf_Bush_")) continue;
                if (!int.TryParse(bush.name.Substring("DongLeaf_Bush_".Length), out int number)) continue;
                BeeLeafWorldBootstrap.RebuildBushVisuals(bush, assets.dongLeafVisualPrefab, number - 1);
                updated++;
            }
        }
        if (updated != 6) throw new System.InvalidOperationException("Dự kiến 6 bụi, tìm thấy " + updated);
        BeeLeafWorldBootstrap.SpreadExistingForestBushes(scene);
        BeeLeafWorldBootstrap.AddExtraForestBees(scene);
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene))
            throw new System.InvalidOperationException("Không lưu được map 05");
        Debug.Log("Đã dựng lại " + updated + " bụi lá dong trong map 05.");
    }

    public static void CaptureBushPreview()
    {
        Scene scene = EditorSceneManager.OpenScene(
            "Assets/Project/Scenes/05_Suburban/05_Suburban.unity", OpenSceneMode.Single);
        RegrowingDongLeafBush bush = null;
        foreach (var root in scene.GetRootGameObjects())
            if (root.name == "WildDongLeaves_AndBees")
                bush = root.GetComponentInChildren<RegrowingDongLeafBush>(true);
        if (bush == null) throw new System.InvalidOperationException("Không tìm thấy bụi lá");
        var cameraObject = new GameObject("DongLeafPreviewCamera");
        var camera = cameraObject.AddComponent<Camera>();
        Vector3 target = bush.transform.position + Vector3.up * 0.65f;
        camera.transform.position = target + new Vector3(2.2f, 1.25f, 2.2f);
        camera.transform.LookAt(target);
        camera.orthographic = true;
        camera.orthographicSize = 1.25f;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.74f, 0.77f, 0.69f);
        var texture = new RenderTexture(768, 768, 24);
        camera.targetTexture = texture;
        camera.Render();
        RenderTexture.active = texture;
        var image = new Texture2D(768, 768, TextureFormat.RGB24, false);
        image.ReadPixels(new Rect(0, 0, 768, 768), 0, 0);
        image.Apply();
        string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "dong_leaf_bush_preview.png");
        System.IO.File.WriteAllBytes(path, image.EncodeToPNG());
        Debug.Log("DongLeaf preview: " + path);
        RenderTexture.active = null;
        camera.targetTexture = null;
        Object.DestroyImmediate(image);
        Object.DestroyImmediate(texture);
        Object.DestroyImmediate(cameraObject);
    }

    private static void VerifyOne(string path, int expectedBees, int expectedBushes)
    {
        Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        int bees = 0;
        int bushes = 0;
        foreach (var root in scene.GetRootGameObjects())
        {
            foreach (var bee in root.GetComponentsInChildren<BeeAI>(true))
            {
                bees++;
                if (bee.GetComponent<EnemyHealth>() == null ||
                    bee.GetComponent<SphereCollider>() == null ||
                    bee.GetComponentInChildren<Animator>() == null)
                    throw new System.Exception("Ong thiếu AI/Collider/Animator tại " + bee.name);
                Debug.Log("BeeLeaf verify bee: " + bee.name + " " + bee.transform.position);
            }
            foreach (var bush in root.GetComponentsInChildren<RegrowingDongLeafBush>(true))
            {
                bushes++;
                if (bush.GetComponent<Collider>() == null)
                    throw new System.Exception("Bụi lá thiếu collider: " + bush.name);
                Debug.Log("BeeLeaf verify bush: " + bush.name + " " + bush.transform.position);
                float top = 0f;
                foreach (var renderer in bush.GetComponentsInChildren<Renderer>(true))
                    top = Mathf.Max(top, renderer.bounds.max.y - bush.transform.position.y);
                Debug.Log("BeeLeaf verify bush height: " + bush.name + " " + top);
                if (bush.transform.Find("Stalks") != null)
                    throw new System.Exception("Bụi lá còn cuống giả: " + bush.name);
                int leafCount = 0;
                foreach (Transform child in bush.transform)
                    if (child.name.StartsWith("Leaf_"))
                    {
                        leafCount++;
                        Renderer stalk = null;
                        foreach (var part in child.GetComponentsInChildren<Renderer>(true))
                            if (part.sharedMaterial != null &&
                                part.sharedMaterial.name == "Dong_leaf_stalk") stalk = part;
                        if (stalk == null)
                            throw new System.Exception("Lá thiếu cuống gốc: " + child.name);
                        float baseHeight = stalk.bounds.min.y - bush.transform.position.y;
                        if (baseHeight < -0.06f || baseHeight > 0.08f)
                            throw new System.Exception("Cuống lá không chạm đất: " + child.name + " " + baseHeight);
                    }
                if (leafCount != 15)
                    throw new System.Exception("Bụi lá thiếu lá: " + bush.name);
                if (top < 1.15f || top > 1.25f)
                    throw new System.Exception("Bụi lá sai chiều cao: " + bush.name + " " + top);
                bool onNavMesh = NavMesh.SamplePosition(bush.transform.position,
                    out NavMeshHit nearest, 3f, NavMesh.AllAreas);
                Debug.Log("BeeLeaf verify walkable: " + bush.name + " " + onNavMesh +
                    (onNavMesh ? " distance=" + Vector3.Distance(bush.transform.position, nearest.position) : ""));
            }
        }
        if (bees != expectedBees || bushes != expectedBushes)
            throw new System.Exception(path + " has " + bees + " bees / " + bushes + " bushes");
        Debug.Log("BeeLeaf verify OK: " + path);
    }

    private static void BakeOne(string path, Material beeMaterial)
    {
        Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        BeeLeafWorldBootstrap.PopulateScene(scene);
        if (beeMaterial != null)
            foreach (var root in scene.GetRootGameObjects())
                foreach (var bee in root.GetComponentsInChildren<BeeAI>(true))
                    foreach (var renderer in bee.GetComponentsInChildren<Renderer>(true))
                        renderer.sharedMaterial = beeMaterial;
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene))
            throw new System.InvalidOperationException("Could not save " + path);
        Debug.Log("BeeLeafSceneBaker: saved " + path);
    }

    private static Material PrepareBeeMaterial()
    {
        Material existing = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (existing != null) return existing;
        var assets = Resources.Load<BeeLeafWorldAssets>("World/BeeLeafWorldAssets");
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (assets == null || assets.beeVisualPrefab == null || shader == null) return null;
        Material source = null;
        foreach (var renderer in assets.beeVisualPrefab.GetComponentsInChildren<Renderer>(true))
            if (renderer.sharedMaterial != null) { source = renderer.sharedMaterial; break; }
        var material = new Material(shader) { name = "FantasyBee_URP" };
        if (source != null && source.HasProperty("_MainTex"))
            material.SetTexture("_BaseMap", source.GetTexture("_MainTex"));
        string directory = System.IO.Path.GetDirectoryName(MaterialPath).Replace('\\', '/');
        if (!AssetDatabase.IsValidFolder(directory))
            AssetDatabase.CreateFolder("Assets/Project/Art", "Materials");
        AssetDatabase.CreateAsset(material, MaterialPath);
        return material;
    }
}
