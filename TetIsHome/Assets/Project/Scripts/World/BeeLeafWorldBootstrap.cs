using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

/// <summary>Additive encounter setup; never rebuilds or changes existing scene objects.</summary>
public static class BeeLeafWorldBootstrap
{
    private static readonly HashSet<int> ConfiguredScenes = new HashSet<int>();
    private static readonly Vector2[] ForestBushSites =
    {
        new Vector2(135f, 34f), new Vector2(166f, 57f),
        new Vector2(143f, 86f), new Vector2(181f, 100f),
        new Vector2(155f, 130f), new Vector2(180f, 152f)
    };
    private static readonly Vector2[] ExtraBeeSites =
    {
        new Vector2(155f, 65f), new Vector2(178f, 143f)
    };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Install()
    {
        ConfiguredScenes.Clear();
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void SetupInitialScene()
    {
        for (int i = 0; i < SceneManager.sceneCount; i++)
            OnSceneLoaded(SceneManager.GetSceneAt(i), LoadSceneMode.Single);
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (!scene.IsValid() || !scene.isLoaded || !ConfiguredScenes.Add(scene.handle)) return;
        PopulateScene(scene);
    }

    public static void PopulateScene(Scene scene)
    {
        if (!scene.IsValid() || !scene.isLoaded) return;
        bool residential = scene.name == "03_ResidentialArea";
        bool forest = scene.name == "05_Suburban";
        if (!residential && !forest) return;
        string groupName = residential ? "Bee_AtLuckyBranch" : "WildDongLeaves_AndBees";
        Transform existing = FindInScene(scene, groupName);
        if (existing != null)
        {
            if (forest && existing.Find("Bee_Forest_03") == null)
            {
                SpreadExistingForestBushes(scene);
                AddExtraForestBees(scene);
            }
            return;
        }

        var assets = Resources.Load<BeeLeafWorldAssets>("World/BeeLeafWorldAssets");
        if (assets == null || assets.beeVisualPrefab == null ||
            (forest && assets.dongLeafVisualPrefab == null))
        {
            Debug.LogError("Thiếu BeeLeafWorldAssets hoặc prefab ong/lá dong trong Resources.");
            return;
        }

        Transform anchor = FindInScene(scene, residential ? "Pickup_CanhLoc" : "ENCOUNTER_Bee_Hive");
        if (anchor == null)
        {
            Debug.LogWarning("Không tìm thấy mốc đặt ong/lá dong trong scene " + scene.name);
            return;
        }

        var group = new GameObject(groupName);
        SceneManager.MoveGameObjectToScene(group, scene);
        group.transform.position = anchor.position;
        if (residential)
        {
            SpawnBee(assets.beeVisualPrefab, group.transform,
                GroundAt(anchor.position + new Vector3(2.5f, 0f, 1.5f)) + Vector3.up * 1.35f,
                "Bee_LuckyBranch");
            return;
        }

        for (int i = 0; i < ForestBushSites.Length; i++)
        {
            Vector3 position = FindClearForestSite(ForestBushSites[i]);
            SpawnBush(assets.dongLeafVisualPrefab, group.transform, position, i);
        }
        SpawnBee(assets.beeVisualPrefab, group.transform,
            GroundAt(anchor.position + new Vector3(-2f, 0f, -2f)) + Vector3.up * 1.35f,
            "Bee_Forest_01");
        SpawnBee(assets.beeVisualPrefab, group.transform,
            GroundAt(anchor.position + new Vector3(6f, 0f, 3f)) + Vector3.up * 1.35f,
            "Bee_Forest_02");
        AddExtraForestBees(group.transform, assets.beeVisualPrefab);
    }

    /// <summary>Move the six existing bushes without replacing their save IDs.</summary>
    public static void SpreadExistingForestBushes(Scene scene)
    {
        Transform group = FindInScene(scene, "WildDongLeaves_AndBees");
        if (group == null) return;
        for (int i = 0; i < ForestBushSites.Length; i++)
        {
            Transform bush = group.Find("DongLeaf_Bush_" + (i + 1).ToString("00"));
            if (bush != null) bush.position = FindClearForestSite(ForestBushSites[i]);
        }
    }

    public static void AddExtraForestBees(Scene scene)
    {
        Transform group = FindInScene(scene, "WildDongLeaves_AndBees");
        var assets = Resources.Load<BeeLeafWorldAssets>("World/BeeLeafWorldAssets");
        if (group != null && assets != null && assets.beeVisualPrefab != null)
            AddExtraForestBees(group, assets.beeVisualPrefab);
    }

    private static void AddExtraForestBees(Transform group, GameObject prefab)
    {
        for (int i = 0; i < ExtraBeeSites.Length; i++)
        {
            string name = "Bee_Forest_" + (i + 3).ToString("00");
            if (group.Find(name) != null) continue;
            SpawnBee(prefab, group, FindClearForestSite(ExtraBeeSites[i]) + Vector3.up * 1.35f, name);
        }
    }

    private static Vector3 ForestGroundAt(Vector2 site)
    {
        return GroundAt(new Vector3(site.x, 0f, site.y));
    }

    private static Vector3 FindClearForestSite(Vector2 requested)
    {
        for (int ring = 0; ring <= 4; ring++)
        {
            int attempts = ring == 0 ? 1 : 8;
            for (int step = 0; step < attempts; step++)
            {
                float angle = step * Mathf.PI * 2f / attempts;
                Vector2 candidate = requested + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (ring * 2f);
                Vector3 ground = ForestGroundAt(candidate);
                if (NavMesh.SamplePosition(ground + Vector3.up * 0.4f,
                    out NavMeshHit walkable, 2.5f, NavMesh.AllAreas))
                {
                    if (Vector2.Distance(candidate, new Vector2(walkable.position.x,
                        walkable.position.z)) > 2.5f) continue;
                    ground = ForestGroundAt(new Vector2(walkable.position.x, walkable.position.z));
                }
                bool blocked = false;
                foreach (Collider other in Physics.OverlapSphere(ground + Vector3.up * 0.7f,
                    0.75f, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (other is TerrainCollider || other.GetComponentInParent<RegrowingDongLeafBush>() != null ||
                        other.GetComponentInParent<BeeAI>() != null) continue;
                    blocked = true;
                    break;
                }
                if (!blocked) return ground;
            }
        }
        return ForestGroundAt(requested);
    }

    private static Transform FindInScene(Scene scene, string name)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
                if (child.name == name) return child;
        return null;
    }

    private static Vector3 GroundAt(Vector3 point)
    {
        RaycastHit[] hits = Physics.RaycastAll(point + Vector3.up * 40f,
            Vector3.down, 100f, ~0, QueryTriggerInteraction.Ignore);
        bool found = false;
        float bestY = float.NegativeInfinity;
        foreach (var hit in hits)
        {
            if (hit.normal.y < 0.65f || hit.collider.GetComponentInParent<EnemyHealth>() != null)
                continue;
            if (hit.collider is TerrainCollider) return hit.point;
            if (hit.point.y > bestY && hit.point.y <= point.y + 2f)
            {
                found = true;
                bestY = hit.point.y;
            }
        }
        return found ? new Vector3(point.x, bestY, point.z) : point;
    }

    private static void SpawnBee(GameObject prefab, Transform parent, Vector3 position, string name)
    {
        var bee = Object.Instantiate(prefab, position, Quaternion.identity, parent);
        bee.name = name;
        bee.transform.localScale *= 0.35f;
        if (bee.GetComponent<EnemyHealth>() == null) bee.AddComponent<EnemyHealth>();
        SphereCollider collider = bee.GetComponent<SphereCollider>();
        if (collider == null) collider = bee.AddComponent<SphereCollider>();
        collider.radius = 1f; // 0.35m after the visual's 0.35 scale.
        if (bee.GetComponent<BeeAI>() == null) bee.AddComponent<BeeAI>();
    }

    private static void SpawnBush(GameObject leafPrefab, Transform parent, Vector3 position, int index)
    {
        var bush = new GameObject("DongLeaf_Bush_" + (index + 1).ToString("00"));
        bush.transform.SetParent(parent, true);
        bush.transform.position = position;
        int interactable = LayerMask.NameToLayer("Interactable");
        if (interactable >= 0) bush.layer = interactable;
        SphereCollider collider = bush.AddComponent<SphereCollider>();
        collider.center = new Vector3(0f, 0.65f, 0f);
        collider.radius = 0.72f;
        var source = bush.AddComponent<RegrowingDongLeafBush>();
        RebuildBushVisuals(source, leafPrefab, index);
    }

    /// <summary>Replace only generated foliage; keep the bush object, position and saved ID.</summary>
    public static void RebuildBushVisuals(RegrowingDongLeafBush source, GameObject leafPrefab, int index)
    {
        Transform bush = source.transform;
        for (int childIndex = bush.childCount - 1; childIndex >= 0; childIndex--)
        {
            Transform child = bush.GetChild(childIndex);
            if (child.name == "Stalks" || child.name.StartsWith("Leaf_"))
                RemoveGameObject(child.gameObject);
        }

        var leaves = new List<Renderer>();
        var visualRoots = new List<Transform>();
        for (int i = 0; i < 15; i++)
        {
            float angle = i * 137.5f;
            float radians = angle * Mathf.Deg2Rad;
            float radius = i < 5 ? 0.14f : (i < 10 ? 0.31f : 0.45f);
            Vector3 outward = new Vector3(Mathf.Cos(radians), 0f, Mathf.Sin(radians));
            var leaf = Object.Instantiate(leafPrefab, bush);
            leaf.name = "Leaf_" + i;
            leaf.transform.localPosition = outward * radius;
            // The prefab's stalk is at its +Z end. A positive X tilt places
            // that end at the ground and lifts the leaf blade above it.
            leaf.transform.localRotation = Quaternion.Euler(
                i < 5 ? 79f : (i < 10 ? 67f : 48f), angle, 0f);
            leaf.transform.localScale = Vector3.one * (i < 5 ? 1.26f : 1.14f);
            foreach (var part in leaf.GetComponentsInChildren<Collider>(true))
                RemoveComponent(part);
            var parts = leaf.GetComponentsInChildren<Renderer>(true);
            leaves.AddRange(parts);
            Renderer stalk = null;
            foreach (var part in parts)
                if (part.sharedMaterial != null && part.sharedMaterial.name == "Dong_leaf_stalk")
                {
                    stalk = part;
                    break;
                }
            if (stalk != null)
                leaf.transform.localPosition += Vector3.up *
                    (bush.position.y + 0.02f - stalk.bounds.min.y);
            visualRoots.Add(leaf.transform);
        }

        // Match two-thirds of the 1.8 m player while retaining the leaf's proportions.
        float top = 0f;
        foreach (var leaf in leaves)
            if (leaf != null) top = Mathf.Max(top, leaf.bounds.max.y - bush.position.y);
        if (top > 0.01f)
        {
            float factor = 1.2f / top;
            foreach (Transform leaf in visualRoots)
            {
                leaf.localPosition *= factor;
                leaf.localScale *= factor;
            }
        }
        source.Configure("05_suburban_bush_" + index, leaves.ToArray());
    }

    private static void RemoveGameObject(GameObject target)
    {
        if (Application.isPlaying) Object.Destroy(target);
        else Object.DestroyImmediate(target);
    }

    private static void RemoveComponent(Component component)
    {
        if (component == null) return;
        if (Application.isPlaying) Object.Destroy(component);
        else Object.DestroyImmediate(component);
    }
}
