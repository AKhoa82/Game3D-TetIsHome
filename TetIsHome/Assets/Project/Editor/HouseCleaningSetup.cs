using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class HouseCleaningSetup
{
    const string ScenePath = "Assets/Project/Scenes/02_House/02_House.unity";
    const string Output = "../SceneLayoutReview/HouseCleaning_20261214";
    const string MaterialFolder = "Assets/Project/Art/Props/HouseCleaning";

    [MenuItem("Tools/TetIsHome/Quests/Configure House Cleaning")]
    public static void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play Mode first.");
        if (SceneManager.GetActiveScene().isDirty) throw new InvalidOperationException("Save the open scene first.");
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = scene.GetRootGameObjects().Single(g => g.name == "HouseCleaningQuest").transform;
        var dirtObjects = root.GetComponentsInChildren<Transform>(true).Where(t => t.name == "DirtVisual").ToArray();
        if (dirtObjects.Length != 5) throw new InvalidOperationException("Expected exactly five existing DirtVisual objects.");
        Directory.CreateDirectory(MaterialFolder); AssetDatabase.Refresh();
        var stain = StainMaterial();
        var tableStain = StainMaterial(true);
        var report = new List<string>();
        Physics.SyncTransforms();
        foreach (var dirt in dirtObjects)
        {
            var spot = dirt.parent;
            bool sweep = spot.name.StartsWith("SweepSpot_");
            string id = (sweep ? "sweep_" : "wipe_") + spot.name.Substring(spot.name.Length - 2);
            if (!QuestManager.IsHouseSpotId(id)) throw new InvalidOperationException("Unexpected cleaning spot " + spot.name);
            var component = spot.GetComponent<HouseCleaningSpot>();
            if (component == null) component = Undo.AddComponent<HouseCleaningSpot>(spot.gameObject);
            var collider = spot.GetComponent<BoxCollider>(); collider.isTrigger = true;
            Vector3 point; Transform support = null;
            if (sweep)
            {
                // A spot can land exactly in the gap between floor tiles. Prefer a nearby
                // measured tile top over the terrain visible through that tiny gap.
                point = FloorAt(spot.position, root);
                foreach (float x in new[] { -.08f, 0f, .08f }) foreach (float z in new[] { -.08f, 0f, .08f })
                {
                    var nearby = FloorAt(spot.position + new Vector3(x, 0, z), root);
                    if (Mathf.Abs(nearby.y - spot.position.y) < Mathf.Abs(point.y - spot.position.y)) point = nearby;
                }
            }
            else
            {
                string supportName = id == "wipe_01" ? "RoundWoodDiningSet" : "KitchenCounter_GasStove";
                support = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true))
                    .Where(t => t.name == supportName && t.parent == null).Single();
                point = TablePoint(support, spot.position, id == "wipe_01" ? new Vector2(.5f, .4f) : new Vector2(.24f, .20f));
            }
            dirt.position = point + Vector3.up * .003f;
            dirt.rotation = Quaternion.identity;
            dirt.localScale = Vector3.one;
            for (int i = 0; i < 3; i++)
            {
                var patch = dirt.Find("Smudge_" + (i + 1));
                if (patch == null)
                {
                    var go = GameObject.CreatePrimitive(PrimitiveType.Quad); go.name = "Smudge_" + (i + 1);
                    UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
                    go.transform.SetParent(dirt, false); patch = go.transform;
                }
                float radius = sweep ? .35f : (id == "wipe_01" ? .30f : .11f);
                patch.localPosition = new Vector3((i - 1) * radius * .3f, i * .0004f, (i % 2) * radius * .22f);
                patch.localRotation = Quaternion.Euler(90, 0, i * 41);
                patch.localScale = new Vector3(radius * (1.3f - i * .18f), radius * (.8f + i * .13f), 1);
                var renderer = patch.GetComponent<MeshRenderer>(); renderer.sharedMaterial = sweep ? stain : tableStain;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; renderer.receiveShadows = false;
            }
            if (sweep) AddLeaves(dirt, point);
            var bounds = VisualBounds(dirt.gameObject);
            float targetY = point.y + .10f;
            if (support != null)
                foreach (var c in support.GetComponentsInChildren<Collider>(true))
                    if (c.enabled && !c.isTrigger && c.bounds.min.x <= point.x && c.bounds.max.x >= point.x &&
                        c.bounds.min.z <= point.z && c.bounds.max.z >= point.z)
                        targetY = Mathf.Max(targetY, c.bounds.max.y + .08f);
            var target = new Vector3(point.x, targetY, point.z);
            collider.center = spot.InverseTransformPoint(target);
            collider.size = new Vector3(sweep ? .75f : .42f, .14f, sweep ? .65f : .38f);
            spot.gameObject.layer = LayerMask.NameToLayer("Interactable") >= 0 ? LayerMask.NameToLayer("Interactable") : 0;
            var data = new SerializedObject(component);
            data.FindProperty("spotId").stringValue = id;
            data.FindProperty("dirtVisual").objectReferenceValue = dirt.gameObject;
            if (sweep) data.FindProperty("dustEffect").objectReferenceValue = ConfigureDust(spot, point, stain);
            data.ApplyModifiedPropertiesWithoutUndo();
            if (support != null)
                foreach (var c in support.GetComponentsInChildren<Collider>(true))
                    if (!c.isTrigger && c.bounds.min.x <= point.x && c.bounds.max.x >= point.x &&
                        c.bounds.min.z <= point.z && c.bounds.max.z >= point.z && c.bounds.max.y >= point.y - .1f)
                    {
                        var surface = c.GetComponent<HouseCleaningSurface>();
                        if (surface == null) surface = Undo.AddComponent<HouseCleaningSurface>(c.gameObject);
                        var reference = new SerializedObject(surface); reference.FindProperty("spot").objectReferenceValue = component;
                        reference.ApplyModifiedPropertiesWithoutUndo();
                    }
            if (dirt.GetComponentsInChildren<Collider>(true).Length != 0 || dirt.GetComponentsInChildren<MonoBehaviour>(true).Length != 0)
                throw new InvalidOperationException("Dirt visuals must be decorative only.");
            report.Add($"{id}: root preserved={spot.position:F4}; surface={point:F4}; visual bounds={bounds}; trigger center={target:F4}; support={(support == null ? "floor" : support.name)}");
        }
        var quest = AssetDatabase.LoadAssetAtPath<QuestData>("Assets/Project/Resources/Quests/Quest_01_DonMaiNha.asset");
        quest.objectives.RemoveAll(o => o.type == ObjectiveType.Custom && (o.targetId == QuestManager.SweepTarget || o.targetId == QuestManager.WipeTarget));
        quest.objectives.Add(new QuestObjective { type = ObjectiveType.Custom, targetId = QuestManager.SweepTarget, amount = 3, description = "Quét sạch ba chỗ bụi và lá khô" });
        quest.objectives.Add(new QuestObjective { type = ObjectiveType.Custom, targetId = QuestManager.WipeTarget, amount = 2, description = "Lau sạch bàn ăn và bàn bếp" });
        foreach (var o in quest.objectives) if (o.targetId == "broom" || o.targetId == "cleaning_cloth") o.consumeItems = false;
        EditorUtility.SetDirty(quest); AssetDatabase.SaveAssetIfDirty(quest);
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Cannot save 02_House.");
        scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var configured = All<HouseCleaningSpot>(scene).ToArray();
        if (configured.Length != 5 || configured.Select(s => s.SpotId).Distinct().Count() != 5 || configured.Any(s => !s.GetComponent<BoxCollider>().isTrigger))
            throw new InvalidOperationException("Cleaning spot validation failed.");
        File.WriteAllLines(Path.Combine(Output, "setup-report.txt"), report);
        Debug.Log("HOUSE CLEANING SETUP COMPLETE: five original DirtVisuals reused, scene saved/reopened.");
    }

    static Bounds VisualBounds(GameObject root)
    {
        var renderers = root.GetComponentsInChildren<Renderer>(true);
        var bounds = renderers[0].bounds; foreach (var r in renderers) bounds.Encapsulate(r.bounds);
        return bounds;
    }

    static Material StainMaterial(bool table = false)
    {
        string path = MaterialFolder + (table ? "/M_TableGrime.mat" : "/M_HouseDust.mat");
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        var shader = Shader.Find(table ? "TetIsHome/House Cleaning Grime" : "Universal Render Pipeline/Particles/Unlit");
        if (material == null) { material = new Material(shader); AssetDatabase.CreateAsset(material, path); }
        material.shader = shader;
        var particle = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Particle.mat");
        material.SetTexture("_BaseMap", table ? AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Project/Art/Environment/ResidentialArea/SurfaceSources/VillageDirt/textures/stony_dirt_path_diff_2k.jpg") : particle.mainTexture);
        material.SetColor("_BaseColor", table ? new Color(.36f, .28f, .16f, .82f) : new Color(.28f, .19f, .10f, .55f));
        if (!table)
        {
            material.SetFloat("_Surface", 1); material.SetFloat("_Blend", 0);
            material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
            material.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0); material.SetFloat("_Cull", 0);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        }
        material.renderQueue = 3000;
        EditorUtility.SetDirty(material); AssetDatabase.SaveAssetIfDirty(material);
        return material;
    }

    static void AddLeaves(Transform dirt, Vector3 surface)
    {
        var source = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Project/Prefabs/Environment/DongLeaf_Single.prefab");
        for (int i = 0; i < 6; i++)
        {
            var leaf = dirt.Find("DryLeaf_" + (i + 1));
            if (leaf == null)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(source);
                go.name = "DryLeaf_" + (i + 1); go.transform.SetParent(dirt, false); leaf = go.transform;
                foreach (var c in go.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
                foreach (var c in go.GetComponentsInChildren<MonoBehaviour>(true)) UnityEngine.Object.DestroyImmediate(c);
            }
            leaf.localPosition = Vector3.zero; leaf.localRotation = Quaternion.Euler(0, i * 67 + 18, 0); leaf.localScale = Vector3.one;
            float scale = (.14f + i * .012f) / Mathf.Max(VisualBounds(leaf.gameObject).size.x, VisualBounds(leaf.gameObject).size.z);
            leaf.localScale *= scale;
            float angle = i * 2.39996f;
            leaf.position = surface + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * (.10f + i * .024f);
            var bounds = VisualBounds(leaf.gameObject); leaf.position += Vector3.up * (surface.y + .004f - bounds.min.y);
            foreach (var renderer in leaf.GetComponentsInChildren<Renderer>(true))
            {
                renderer.sharedMaterials = renderer.sharedMaterials.Select(original =>
                {
                    if (AssetDatabase.GetAssetPath(original).StartsWith(MaterialFolder + "/")) { DryTint(original); return original; }
                    string name = System.Text.RegularExpressions.Regex.Replace(original.name, "[^A-Za-z0-9_]", "_");
                    string path = MaterialFolder + "/Dry_" + name + ".mat";
                    var dry = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (dry == null)
                    {
                        dry = new Material(original); dry.name = "Dry_" + name;
                        DryTint(dry);
                        AssetDatabase.CreateAsset(dry, path);
                    }
                    return dry;
                }).ToArray();
            }
        }
    }

    static void DryTint(Material material)
    {
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", material.name.Contains("stalk")
            ? new Color(.5f, .28f, .12f, 1) : new Color(4f, .35f, .07f, 1));
        if (AssetDatabase.Contains(material)) { EditorUtility.SetDirty(material); AssetDatabase.SaveAssetIfDirty(material); }
    }

    static ParticleSystem ConfigureDust(Transform spot, Vector3 position, Material material)
    {
        var t = spot.Find("CleaningDust");
        if (t == null) { t = new GameObject("CleaningDust").transform; t.SetParent(spot, false); }
        t.position = position + Vector3.up * .025f;
        t.rotation = Quaternion.Euler(-90, 0, 0);
        var ps = t.GetComponent<ParticleSystem>(); if (ps == null) ps = t.gameObject.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main; main.playOnAwake = false; main.loop = false; main.duration = .65f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(.35f, .8f); main.startSpeed = new ParticleSystem.MinMaxCurve(.04f, .18f);
        main.startSize = new ParticleSystem.MinMaxCurve(.035f, .09f); main.startColor = new Color(.7f, .55f, .35f, .25f);
        main.maxParticles = 30; main.simulationSpace = ParticleSystemSimulationSpace.World;
        var emission = ps.emission; emission.rateOverTime = 0; emission.SetBursts(new[] { new ParticleSystem.Burst(0, 18) });
        var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Hemisphere; shape.radius = .25f;
        var size = ps.sizeOverLifetime; size.enabled = true; size.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, .25f, 1, 1));
        var color = ps.colorOverLifetime; color.enabled = true;
        var gradient = new Gradient(); gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
            new[] { new GradientAlphaKey(.5f, 0), new GradientAlphaKey(0, 1) }); color.color = gradient;
        ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = material;
        return ps;
    }

    static Vector3 FloorAt(Vector3 point, Transform cleaningRoot)
    {
        var hits = Physics.RaycastAll(point + Vector3.up * .6f, Vector3.down, 1.4f, ~0, QueryTriggerInteraction.Ignore)
            .Where(h => h.normal.y > .65f && !h.collider.transform.IsChildOf(cleaningRoot) &&
                h.collider.GetComponentInParent<PlayerMovement>() == null && h.collider.GetComponentInParent<NPCController>() == null)
            .OrderBy(h => Mathf.Abs(h.point.y - point.y)).ToArray();
        if (hits.Length == 0) throw new InvalidOperationException("No floor surface at " + point);
        Vector3 best = hits[0].point;
        float difference = Mathf.Abs(best.y - point.y);
        // Some imported house floors are visible geometry without a matching collider.
        // Measure their actual triangles too, rather than putting dirt on the terrain below.
        foreach (var filter in UnityEngine.Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None))
        {
            if (filter.sharedMesh == null || filter.transform.IsChildOf(cleaningRoot) ||
                filter.GetComponentInParent<PlayerMovement>() != null || filter.GetComponentInParent<NPCController>() != null) continue;
            var renderer = filter.GetComponent<Renderer>(); if (renderer == null) continue;
            var bounds = renderer.bounds;
            if (point.x < bounds.min.x || point.x > bounds.max.x || point.z < bounds.min.z || point.z > bounds.max.z ||
                bounds.min.y > point.y + .2f || bounds.max.y < point.y - .65f) continue;
            using (var data = Mesh.AcquireReadOnlyMeshData(filter.sharedMesh))
            using (var verts = new Unity.Collections.NativeArray<Vector3>(data[0].vertexCount, Unity.Collections.Allocator.Temp))
            {
                data[0].GetVertices(verts);
                for (int s = 0; s < data[0].subMeshCount; s++)
                {
                    var sub = data[0].GetSubMesh(s); if (sub.topology != MeshTopology.Triangles) continue;
                    using (var indices = new Unity.Collections.NativeArray<int>(sub.indexCount, Unity.Collections.Allocator.Temp))
                    {
                        data[0].GetIndices(indices, s);
                        for (int i = 0; i + 2 < indices.Length; i += 3)
                        {
                            var a = filter.transform.TransformPoint(verts[indices[i]]); var b = filter.transform.TransformPoint(verts[indices[i + 1]]); var c = filter.transform.TransformPoint(verts[indices[i + 2]]);
                            if (Mathf.Abs(Vector3.Cross(b - a, c - a).normalized.y) < .85f) continue;
                            float y = Height(new Triangle { a = a, b = b, c = c }, point.x, point.z);
                            if (float.IsNaN(y) || y > point.y + .2f || Mathf.Abs(y - point.y) >= difference) continue;
                            best.y = y; difference = Mathf.Abs(y - point.y);
                        }
                    }
                }
            }
        }
        return best;
    }

    struct Triangle { public Vector3 a, b, c; }
    static Vector3 TablePoint(Transform support, Vector3 anchor, Vector2 footprint)
    {
        var surfaces = support.GetComponentsInChildren<MeshFilter>(true).Where(m => m.name == "Table_round_top" ||
            m.name == "Stone_countertop" || m.name == "Two_burner_black_glass").ToArray();
        var triangles = new List<Triangle>();
        foreach (var filter in surfaces)
        {
            using (var data = Mesh.AcquireReadOnlyMeshData(filter.sharedMesh))
            using (var verts = new Unity.Collections.NativeArray<Vector3>(data[0].vertexCount, Unity.Collections.Allocator.Temp))
            {
                data[0].GetVertices(verts);
                for (int s = 0; s < data[0].subMeshCount; s++)
                {
                    var sub = data[0].GetSubMesh(s);
                    using (var indices = new Unity.Collections.NativeArray<int>(sub.indexCount, Unity.Collections.Allocator.Temp))
                    {
                        data[0].GetIndices(indices, s);
                        for (int i = 0; i + 2 < indices.Length; i += 3)
                        {
                            var a = filter.transform.TransformPoint(verts[indices[i]]); var b = filter.transform.TransformPoint(verts[indices[i + 1]]); var c = filter.transform.TransformPoint(verts[indices[i + 2]]);
                            // Mirrored counter transforms reverse winding; geometric horizontal planes are still valid.
                            if (Mathf.Abs(Vector3.Cross(b - a, c - a).normalized.y) > .95f) triangles.Add(new Triangle { a = a, b = b, c = c });
                        }
                    }
                }
            }
        }
        var offsets = new List<Vector2>();
        for (int x = -7; x <= 7; x++) for (int z = -7; z <= 7; z++) offsets.Add(new Vector2(x, z) * .08f);
        foreach (var offset in offsets.OrderBy(o => o.sqrMagnitude))
        {
            var point = anchor + new Vector3(offset.x, 0, offset.y);
            var ys = triangles.Select(t => Height(t, point.x, point.z)).Where(y => !float.IsNaN(y) && y > anchor.y - .5f && y < anchor.y + .4f).ToArray();
            if (ys.Length == 0) continue;
            point.y = ys.Max();
            bool fits = true;
            foreach (float sx in new[] { -1f, 1f }) foreach (float sz in new[] { -1f, 1f })
                fits &= triangles.Any(t => Mathf.Abs(Height(t, point.x + sx * footprint.x * .5f, point.z + sz * footprint.y * .5f) - point.y) < .001f);
            if (!fits) continue;
            var area = new Bounds(point + Vector3.up * .03f, new Vector3(footprint.x, .05f, footprint.y));
            if (support.GetComponentsInChildren<Renderer>(true).Any(r => !surfaces.Any(f => f.GetComponent<Renderer>() == r) &&
                r.bounds.max.y > point.y + .02f && r.bounds.min.y < point.y + .15f && r.bounds.Intersects(area))) continue;
            return point;
        }
        throw new InvalidOperationException("Cannot fit a stain onto the measured table surface: " + support.name);
    }

    static float Height(Triangle t, float x, float z)
    {
        float denominator = (t.b.z - t.c.z) * (t.a.x - t.c.x) + (t.c.x - t.b.x) * (t.a.z - t.c.z);
        if (Mathf.Abs(denominator) < 1e-9f) return float.NaN;
        float a = ((t.b.z - t.c.z) * (x - t.c.x) + (t.c.x - t.b.x) * (z - t.c.z)) / denominator;
        float b = ((t.c.z - t.a.z) * (x - t.c.x) + (t.a.x - t.c.x) * (z - t.c.z)) / denominator;
        return a >= -.00001f && b >= -.00001f && a + b <= 1.00001f ? a * t.a.y + b * t.b.y + (1 - a - b) * t.c.y : float.NaN;
    }

    public static void Inspect()
    {
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var lines = new List<string>();
        foreach (var t in All<Transform>(scene).Where(t => t.name == "HouseCleaningQuest" || t.name.StartsWith("SweepSpot_") ||
                     t.name.StartsWith("WipeSpot_") || t.name == "DirtVisual" || t.name.Contains("RoundWoodDining") || t.name.Contains("KitchenCounter_GasStove")))
        {
            lines.Add($"OBJECT {PathOf(t)} | pos={t.position:F4} rot={t.eulerAngles:F3} scale={t.lossyScale:F4}");
            foreach (var c in t.GetComponents<Component>()) lines.Add(" COMPONENT " + (c != null ? c.GetType().Name : "MISSING"));
            foreach (var r in t.GetComponentsInChildren<Renderer>(true)) lines.Add($" RENDER {PathOf(r.transform)} bounds={r.bounds} materials={string.Join(",", r.sharedMaterials.Select(m => AssetDatabase.GetAssetPath(m)))}");
            foreach (var c in t.GetComponentsInChildren<Collider>(true)) lines.Add($" COLLIDER {PathOf(c.transform)} bounds={c.bounds} trigger={c.isTrigger}");
        }
        foreach (var pickup in All<PickupItem>(scene))
        {
            var so = new SerializedObject(pickup);
            lines.Add($"PICKUP {pickup.name} item={so.FindProperty("itemID").stringValue} qty={so.FindProperty("quantity").intValue} pos={pickup.transform.position}");
        }
        foreach (string guid in AssetDatabase.FindAssets("t:AnimationClip", new[] { "Assets/Project" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            foreach (var clip in AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__")))
                lines.Add("ANIMATION " + path + " | " + clip.name);
        }
        foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets/Project" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (System.Text.RegularExpressions.Regex.IsMatch(path, "leaf|leaves|dirt|dust|stain", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
                lines.Add("MATERIAL " + path);
        }
        Directory.CreateDirectory(Output);
        File.WriteAllLines(System.IO.Path.Combine(Output, "inspection.txt"), lines);
        Debug.Log("HOUSE CLEANING INSPECTION COMPLETE");
    }

    static IEnumerable<T> All<T>(Scene scene) where T : Component => scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<T>(true));
    static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;

    public static void RenderReview()
    {
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var previous = RenderTexture.active;
        foreach (var spot in All<HouseCleaningSpot>(scene))
        {
            var dirt = spot.transform.Find("DirtVisual");
            Vector3 focus = VisualBounds(dirt.gameObject).center;
            var go = new GameObject("Temporary cleaning review camera"); go.hideFlags = HideFlags.HideAndDontSave;
            var camera = go.AddComponent<Camera>(); camera.enabled = false;
            var rt = new RenderTexture(960, 720, 24, RenderTextureFormat.ARGB32); rt.Create();
            var image = new Texture2D(960, 720, TextureFormat.RGBA32, false);
            try
            {
                Vector3 offset = spot.SpotId.StartsWith("wipe_") ? new Vector3(-.85f, .90f, -1.05f) : new Vector3(.50f, .95f, -.75f);
                go.transform.position = focus + offset; go.transform.LookAt(focus);
                camera.fieldOfView = 50; camera.nearClipPlane = .02f; camera.farClipPlane = 60;
                camera.allowHDR = false; camera.targetTexture = rt;
                camera.Render(); RenderTexture.active = rt;
                image.ReadPixels(new Rect(0, 0, 960, 720), 0, 0); image.Apply();
                File.WriteAllBytes(Path.Combine(Output, spot.SpotId + ".png"), image.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = previous; camera.targetTexture = null;
                UnityEngine.Object.DestroyImmediate(image); rt.Release(); UnityEngine.Object.DestroyImmediate(rt);
                UnityEngine.Object.DestroyImmediate(go);
            }
        }
        Debug.Log("HOUSE CLEANING REVIEW IMAGES EXPORTED; scene not saved.");
    }

    public static void ApplyAndRender() { Apply(); RenderReview(); }
}
