using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TetIsHome.Editor
{
    /// <summary>Adds surrounding terrain without rebuilding the existing suburban scene.</summary>
    [InitializeOnLoad]
    public static class SuburbanTerrainExtension
    {
        private const string ScenePath = "Assets/Project/Scenes/05_Suburban/05_Suburban.unity";
        private const string GeneratedFolder = "Assets/Project/Scenes/05_Suburban/Generated";
        private const string RootName = "[GENERATED] Suburban Outer Terrain";
        private const float Margin = 60f;
        private const int HeightResolution = 129;
        private const int AlphaResolution = 128;

        static SuburbanTerrainExtension()
        {
            EditorApplication.delayCall += TryExtendActiveScene;
            EditorSceneManager.sceneOpened += OnSceneOpened;
        }

        private static void OnSceneOpened(Scene scene, OpenSceneMode mode)
        {
            EditorApplication.delayCall += TryExtendActiveScene;
        }

        private static void TryExtendActiveScene()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return;

            var scene = SceneManager.GetActiveScene();
            if (scene.path != ScenePath)
                return;

            var terrain = FindMainTerrain(scene);
            if (terrain == null)
                return;

            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name == RootName && root.transform.childCount == 8)
                    return;
            }

            try
            {
                Extend(terrain);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                Debug.Log("[05_Suburban] Added and saved 60 m of terrain around the existing terrain.");
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
        }

        private static void Extend(Terrain main)
        {
            if (main == null || main.terrainData == null)
                throw new ArgumentNullException(nameof(main));

            if (!AssetDatabase.IsValidFolder(GeneratedFolder))
                AssetDatabase.CreateFolder("Assets/Project/Scenes/05_Suburban", "Generated");

            var source = main.terrainData;
            var sourcePosition = main.transform.position;
            var sourceSize = source.size;
            var sourceAlpha = source.alphamapLayers > 0
                ? source.GetAlphamaps(0, 0, source.alphamapWidth, source.alphamapHeight)
                : null;

            GameObject root = null;
            foreach (var candidate in main.gameObject.scene.GetRootGameObjects())
            {
                if (candidate.name == RootName)
                {
                    root = candidate;
                    break;
                }
            }
            if (root == null)
                root = new GameObject(RootName);

            var terrains = new Terrain[3, 3];
            terrains[1, 1] = main;

            for (var row = 0; row < 3; row++)
            {
                for (var column = 0; column < 3; column++)
                {
                    if (row == 1 && column == 1)
                        continue;

                    var name = "Outer Terrain " + column + " " + row;
                    var x = sourcePosition.x + (column == 0 ? -Margin : column == 1 ? 0f : sourceSize.x);
                    var z = sourcePosition.z + (row == 0 ? -Margin : row == 1 ? 0f : sourceSize.z);
                    var width = column == 1 ? sourceSize.x : Margin;
                    var length = row == 1 ? sourceSize.z : Margin;
                    var assetPath = GeneratedFolder + "/SuburbanOuterTerrain_" + column + "_" + row + ".asset";
                    var data = AssetDatabase.LoadAssetAtPath<TerrainData>(assetPath);
                    if (data == null)
                    {
                        data = new TerrainData { name = name };
                        AssetDatabase.CreateAsset(data, assetPath);
                    }

                    data.heightmapResolution = HeightResolution;
                    data.alphamapResolution = AlphaResolution;
                    data.size = new Vector3(width, sourceSize.y, length);
                    data.terrainLayers = source.terrainLayers;
                    data.SetHeights(0, 0, BuildHeights(source, sourcePosition, x, z, width, length));
                    if (sourceAlpha != null)
                        data.SetAlphamaps(0, 0, BuildAlphamaps(source, sourcePosition, sourceAlpha, x, z, width, length));
                    EditorUtility.SetDirty(data);

                    var child = root.transform.Find(name);
                    Terrain tile;
                    if (child == null)
                    {
                        var terrainObject = Terrain.CreateTerrainGameObject(data);
                        terrainObject.name = name;
                        terrainObject.transform.SetParent(root.transform, false);
                        tile = terrainObject.GetComponent<Terrain>();
                    }
                    else
                    {
                        tile = child.GetComponent<Terrain>();
                        if (tile == null)
                            throw new InvalidOperationException(name + " has no Terrain component.");
                        tile.terrainData = data;
                        var collider = tile.GetComponent<TerrainCollider>();
                        if (collider != null)
                            collider.terrainData = data;
                    }

                    tile.transform.position = new Vector3(x, sourcePosition.y, z);
                    tile.drawInstanced = main.drawInstanced;
                    tile.materialTemplate = main.materialTemplate;
                    tile.heightmapPixelError = main.heightmapPixelError;
                    tile.basemapDistance = main.basemapDistance;
                    tile.shadowCastingMode = main.shadowCastingMode;
                    tile.allowAutoConnect = false;
                    terrains[column, row] = tile;
                }
            }

            for (var row = 0; row < 3; row++)
            {
                for (var column = 0; column < 3; column++)
                {
                    var terrain = terrains[column, row];
                    terrain.SetNeighbors(
                        column > 0 ? terrains[column - 1, row] : null,
                        row < 2 ? terrains[column, row + 1] : null,
                        column < 2 ? terrains[column + 1, row] : null,
                        row > 0 ? terrains[column, row - 1] : null);
                    terrain.Flush();
                }
            }

            AssetDatabase.SaveAssets();
        }

        private static Terrain FindMainTerrain(Scene scene)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var terrain in root.GetComponentsInChildren<Terrain>(true))
                {
                    if (terrain.name == "Suburban Terrain")
                        return terrain;
                }
            }

            return null;
        }

        private static float[,] BuildHeights(TerrainData source, Vector3 origin,
            float tileX, float tileZ, float width, float length)
        {
            var heights = new float[HeightResolution, HeightResolution];
            for (var row = 0; row < HeightResolution; row++)
            {
                var z = tileZ + length * row / (HeightResolution - 1);
                for (var column = 0; column < HeightResolution; column++)
                {
                    var x = tileX + width * column / (HeightResolution - 1);
                    var sourceX = Mathf.Clamp01((x - origin.x) / source.size.x);
                    var sourceZ = Mathf.Clamp01((z - origin.z) / source.size.z);
                    var baseHeight = source.GetInterpolatedHeight(sourceX, sourceZ);
                    var outsideX = Mathf.Max(origin.x - x, 0f, x - origin.x - source.size.x);
                    var outsideZ = Mathf.Max(origin.z - z, 0f, z - origin.z - source.size.z);
                    var distance = Mathf.Max(outsideX, outsideZ);
                    var blend = Mathf.SmoothStep(0f, 1f, distance / 18f);
                    var noise = (Mathf.PerlinNoise(x * 0.028f + 13.7f, z * 0.028f + 5.1f) - 0.5f) * 3f;
                    var ridgeOffset = (distance - 37f) / 16f;
                    var ridge = 8f * Mathf.Exp(-ridgeOffset * ridgeOffset);
                    var rise = 2f * distance / Margin;
                    heights[row, column] = Mathf.Clamp01((baseHeight + blend * (noise + ridge + rise)) / source.size.y);
                }
            }

            return heights;
        }

        private static float[,,] BuildAlphamaps(TerrainData source, Vector3 origin, float[,,] sourceAlpha,
            float tileX, float tileZ, float width, float length)
        {
            var layers = source.alphamapLayers;
            var map = new float[AlphaResolution, AlphaResolution, layers];
            var maxX = source.alphamapWidth - 1;
            var maxZ = source.alphamapHeight - 1;
            for (var row = 0; row < AlphaResolution; row++)
            {
                var z = tileZ + length * row / (AlphaResolution - 1);
                var sourceZ = Mathf.Clamp01((z - origin.z) / source.size.z) * maxZ;
                var z0 = Mathf.FloorToInt(sourceZ);
                var z1 = Mathf.Min(z0 + 1, maxZ);
                var tz = sourceZ - z0;
                for (var column = 0; column < AlphaResolution; column++)
                {
                    var x = tileX + width * column / (AlphaResolution - 1);
                    var sourceX = Mathf.Clamp01((x - origin.x) / source.size.x) * maxX;
                    var x0 = Mathf.FloorToInt(sourceX);
                    var x1 = Mathf.Min(x0 + 1, maxX);
                    var tx = sourceX - x0;
                    for (var layer = 0; layer < layers; layer++)
                    {
                        var bottom = Mathf.Lerp(sourceAlpha[z0, x0, layer], sourceAlpha[z0, x1, layer], tx);
                        var top = Mathf.Lerp(sourceAlpha[z1, x0, layer], sourceAlpha[z1, x1, layer], tx);
                        map[row, column, layer] = Mathf.Lerp(bottom, top, tz);
                    }
                }
            }

            return map;
        }
    }
}
