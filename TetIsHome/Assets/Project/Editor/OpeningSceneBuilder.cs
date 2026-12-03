using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RiceFoliage;
using TetIsHome.Environment;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace TetIsHome.EditorTools
{
    /// <summary>
    /// Dung scene 01_Opening: con duong lang tuyen tinh dan ve nha ba.
    ///
    ///  Doan 1 (z 8-45)    Dau lang     : cay da, nha dan, bang ron Tet   | tutorial Di chuyen / Xoay camera / Doi goc nhin
    ///  Doan 2 (z 38-137)  Ruong lua    : lua non, nuoc ruong, tre, rom   | tutorial Chay (Shift)
    ///  Doan 3 (z ~146)    Cay do       : khuc go chan duong              | tutorial Nhay (Space)
    ///  Doan 4 (z 155-252) Xom nha dan  : nha, quat, dao, den long, bac Tu| tutorial Tuong tac (E), nhat li xi
    ///  Doan 5 (z 258+)    Cong nha ba  : cong, cay mai, cay neu, khoi bep| ScenePortal -> 02_House
    ///
    /// Chay lai bat ky luc nao: chi hai root [GENERATED] bi xoa va tao lai.
    /// Player, Main Camera, GuideHUD, Directional Light va moi thu ban tu them ngoai hai root nay duoc giu nguyen.
    /// Menu: Tools/Tet Is Home/Build Scene/01 Opening Village Road
    /// </summary>
    public static class OpeningSceneBuilder
    {
        // ------------------------------------------------------------------ duong dan

        private const string SceneFolder = "Assets/Project/Scenes/01_Opening";
        private const string ScenePath = SceneFolder + "/01_Opening.unity";
        private const string IntroScenePath = SceneFolder + "/01_Intro.unity";
        private const string GeneratedFolder = SceneFolder + "/Generated";
        private const string MaterialsFolder = GeneratedFolder + "/Materials";
        private const string TerrainDataPath = GeneratedFolder + "/OpeningTerrainData.asset";

        private const string EnvironmentRootName = "[GENERATED] Opening Environment";
        private const string GameplayRootName = "[GENERATED] Opening Gameplay";

        private const string NextSceneName = "02_House";
        private const string NextSpawnId = "FromAncestralHouse";

        private const string PlayerPrefabPath = "Assets/Project/Prefabs/Player/PlayerCharacter.prefab";
        private const string FontPath = "Assets/Project/Art/UI/Fonts/Philosopher-Bold.ttf";
        private const string SkyboxPath = "Assets/Fantasy Skybox FREE/Panoramics/FS002/FS002_Sunrise.mat";
        private const string RiceLibraryPath = "Assets/_Project/Art/Vegetation/Rice/RiceFoliageLibrary.asset";
        private const string RiceWaterMaterialPath = "Assets/Project/Materials/Mat_nuoc_ruong.mat";
        private const string BambooPrefab = "Assets/ThirdParty/Bamboo/Prefabs/BambusaVulgaris-Master.prefab";

        private const string EnvironmentRoot = "Assets/FantasyEnvironments/Environments";
        private const string TerrainLayerRoot = EnvironmentRoot + "/TerrainLayers";
        private const string EnvPrefabRoot = EnvironmentRoot + "/Prefabs";
        private const string TreePrefabRoot = EnvironmentRoot + "/Ambient-Occlusion-Trees/Prefabs";

        private const string ResidentialModels = "Assets/Project/Art/Environment/ResidentialArea/Models";
        private const string MeshyRoot = ResidentialModels + "/ResidentialExpansion";
        private const string ClayCottage = MeshyRoot + "/Meshy_AI_Rustic_Clay_Cottage_20261030_texture_fbx/Meshy_AI_Rustic_Clay_Cottage_20261030_texture.fbx";
        private const string YellowCottage = MeshyRoot + "/Meshy_AI_Rustic_Yellow_Cottage_20261030_texture_fbx/Meshy_AI_Rustic_Yellow_Cottage_20261030_texture.fbx";
        private const string SunlitCottage = MeshyRoot + "/Meshy_AI_Sunlit_Village_Cottage_20261030_texture_fbx/Meshy_AI_Sunlit_Village_Cottage_20261030_texture.fbx";
        private const string BananaGrove = MeshyRoot + "/Meshy_AI_Tropical_Banana_Grove_20261030_texture_fbx/Meshy_AI_Tropical_Banana_Grove_20261030_texture.fbx";
        private const string GardenGate = MeshyRoot + "/Meshy_AI_Rustic_Garden_Gate_20261030_texture_fbx/Meshy_AI_Rustic_Garden_Gate_20261030_texture.fbx";
        private const string GardenWall = MeshyRoot + "/Meshy_AI_Weathered_Garden_Wall_20261030_texture_fbx/Meshy_AI_Weathered_Garden_Wall_20261030_texture.fbx";
        private const string ChineseLamp = MeshyRoot + "/chinese_lamp_-_4096px2.glb";
        private const string CourtyardHome = ResidentialModels + "/Homesteads/Meshy_AI_Courtyard_Harvest_Hom_1009042613_texture.glb";
        private const string BanyanTree = ResidentialModels + "/Vegetation/chinese_banyan_ficus_microcarpa.glb";
        private const string Haystack = ResidentialModels + "/Vegetation/haystack.glb";
        private const string BambooFence = ResidentialModels + "/VillageDetails/bamboo_fence.glb";
        private const string WoodenBench = ResidentialModels + "/VillageDetails/old_wooden_bench_low-poly.glb";
        private const string GrandmaHouse = "Assets/Project/Prefabs/Environment/TetHouse.fbx";

        private const string MarketLandmarks = "Assets/Project/Prefabs/Market/Landmarks";
        private const string YellowMaiPot = MarketLandmarks + "/YellowMaiTree/PottedYellowMaiTree.prefab";
        private const string PeachBlossomPot = MarketLandmarks + "/PottedCherryBlossom/PottedCherryBlossom.prefab";
        private const string KumquatPot = MarketLandmarks + "/TetMarketAssets/Kumquat.prefab";
        private const string ChrysanthemumPot = MarketLandmarks + "/TetMarketAssets/Chrysanthemum.prefab";

        private static readonly string[] TreePrefabs =
        {
            TreePrefabRoot + "/Oak_tree1.prefab",
            TreePrefabRoot + "/Oak_tree2.prefab",
            TreePrefabRoot + "/Deciduous_tree1.prefab",
            TreePrefabRoot + "/Deciduous_tree2.prefab",
            TreePrefabRoot + "/Deciduous_tree3.prefab",
            TreePrefabRoot + "/Willow_tree1.prefab"
        };

        // ------------------------------------------------------------------ bo cuc

        private const float WorldWidth = 140f;
        private const float WorldLength = 300f;
        private const float WorldHeight = 30f;
        private const int HeightResolution = 513;
        private const int AlphaResolution = 512;

        private const float RoadHeight = 1.35f;
        private const float RoadHalfWidth = 2.6f;
        private const float FieldHeight = 0.8f;
        private const float BoundaryOffset = 31f;   // tuong vo hinh hai ben, tinh tu tim duong

        private const float SpawnZ = 12f;
        private const float FieldStartZ = 38f;
        private const float FieldRowLength = 15f;
        private const float FieldRowGap = 1.7f;
        private const int FieldRows = 6;
        private const float FieldInner = 5.6f;
        private const float FieldSplit = 14.4f;
        private const float FieldOuter = 23.5f;
        private const float LogZ = 146f;
        private const float GateZ = 258f;
        private const float GrandmaHouseZ = 279f;

        private static float FieldEndZ => FieldStartZ + FieldRows * (FieldRowLength + FieldRowGap) - FieldRowGap;

        private readonly struct HouseDef
        {
            public readonly string name;
            public readonly string path;
            public readonly int side;       // -1 trai, +1 phai (nhin theo huong di)
            public readonly float z;
            public readonly float offset;   // khoang cach tu tim duong
            public readonly float height;
            public readonly bool decorate;

            public HouseDef(string name, string path, int side, float z, float offset, float height, bool decorate)
            {
                this.name = name;
                this.path = path;
                this.side = side;
                this.z = z;
                this.offset = offset;
                this.height = height;
                this.decorate = decorate;
            }

            public Vector2 Center => new Vector2(RoadX(z) + side * offset, z);
        }

        private static readonly HouseDef[] Houses =
        {
            new HouseDef("Nha_Dau_Lang_Trai", YellowCottage, -1, 20f, 19f, 5.2f, false),
            new HouseDef("Nha_Dau_Lang_Phai", ClayCottage, +1, 25f, 21f, 5.0f, true),
            new HouseDef("Nha_Xom_01", ClayCottage, -1, 170f, 17f, 5.4f, true),
            new HouseDef("Nha_Bac_Tu", YellowCottage, +1, 190f, 17f, 5.6f, true),
            new HouseDef("Nha_Xom_03", CourtyardHome, -1, 207f, 18f, 5.6f, true),
            new HouseDef("Nha_Xom_04", SunlitCottage, +1, 222f, 17f, 5.4f, true),
        };

        private const float HousePadRadius = 7.5f;
        private const float GrandmaPadRadius = 13f;

        private static readonly Dictionary<string, Material> MaterialCache = new Dictionary<string, Material>();

        // ------------------------------------------------------------------ menu

        [MenuItem("Tools/Tet Is Home/Build Scene/01 Opening Village Road")]
        public static void BuildFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            try
            {
                BuildScene();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                EditorUtility.DisplayDialog("Build 01_Opening", "Loi khi dung scene:\n" + exception.Message, "OK");
            }
        }

        // Unity.exe -batchmode -projectPath ... -executeMethod TetIsHome.EditorTools.OpeningSceneBuilder.BuildBatch
        public static void BuildBatch()
        {
            try
            {
                BuildScene();
                EditorApplication.Exit(0);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                EditorApplication.Exit(1);
            }
        }

        public static void BuildScene()
        {
            ValidateRequiredAssets();
            EnsureFolders();
            MaterialCache.Clear();

            var sceneExists = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null;
            var scene = sceneExists
                ? EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single)
                : EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            DestroyRoot(EnvironmentRootName);
            DestroyRoot(GameplayRootName);

            var environmentRoot = new GameObject(EnvironmentRootName).transform;
            var gameplayRoot = new GameObject(GameplayRootName).transform;

            var terrain = BuildTerrain(environmentRoot);

            BuildRiceFields(terrain, Group("02_Ruong_Lua", environmentRoot));
            BuildVegetation(terrain, Group("00_Tre_Va_Cay", environmentRoot));
            BuildVillageEntrance(terrain, Group("01_Dau_Lang", environmentRoot));
            BuildFallenLog(terrain, Group("03_Cay_Do", environmentRoot), gameplayRoot);
            BuildHamlet(terrain, Group("04_Xom_Nha_Dan", environmentRoot));
            BuildGrandmaGate(terrain, Group("05_Cong_Nha_Ba", environmentRoot));
            BuildLanternPoles(terrain, Group("06_Den_Long", environmentRoot));

            ConvertLegacyMaterialsToUrp(environmentRoot.gameObject);

            BuildInvisibleWalls(terrain, Group("Tuong_Vo_Hinh", gameplayRoot));
            BuildGameplay(terrain, gameplayRoot);

            ConfigureLighting();
            var player = EnsurePlayer();
            EnsureCamera(player);
            EnsureGuideHud();

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new InvalidOperationException("Unity khong luu duoc " + ScenePath);

            AddToBuildSettingsAfterIntro();
            AssetDatabase.SaveAssets();
            Selection.activeGameObject = player.gameObject;

            Debug.Log("[01_Opening] Da dung xong " + ScenePath +
                      ". Map tuyen tinh ~" + (GateZ - SpawnZ).ToString("0") + " m, 5 doan, 6 tutorial, 5 doan loi dan. " +
                      "Cong cuoi duong dan sang " + NextSceneName + ".");
        }

        // ------------------------------------------------------------------ chuan bi

        private static void ValidateRequiredAssets()
        {
            var required = new[]
            {
                PlayerPrefabPath,
                TerrainLayerRoot + "/layer_ground_grass.terrainlayer",
                TerrainLayerRoot + "/layer_ground_soil.terrainlayer",
                TerrainLayerRoot + "/layer_ground_road.terrainlayer",
                TerrainLayerRoot + "/layer_ground_rock.terrainlayer"
            };

            var missing = required.Where(path => AssetDatabase.LoadMainAssetAtPath(path) == null).ToArray();
            if (missing.Length > 0)
                throw new FileNotFoundException("Thieu asset bat buoc:\n" + string.Join("\n", missing));
        }

        private static void EnsureFolders()
        {
            if (!AssetDatabase.IsValidFolder(GeneratedFolder))
                AssetDatabase.CreateFolder(SceneFolder, "Generated");

            if (!AssetDatabase.IsValidFolder(MaterialsFolder))
                AssetDatabase.CreateFolder(GeneratedFolder, "Materials");
        }

        private static void DestroyRoot(string name)
        {
            GameObject previous;
            while ((previous = GameObject.Find(name)) != null)
                UnityEngine.Object.DestroyImmediate(previous);
        }

        private static Transform Group(string name, Transform parent)
        {
            var group = new GameObject(name).transform;
            group.SetParent(parent, false);
            return group;
        }

        // ------------------------------------------------------------------ hinh hoc con duong

        /// <summary>Tim duong theo truc X tai do sau z: uon hinh chu S nhe.</summary>
        private static float RoadX(float z)
        {
            return 70f + Mathf.Sin(z * 0.021f + 0.4f) * 10f + Mathf.Sin(z * 0.057f) * 2.5f;
        }

        private static float RoadYaw(float z)
        {
            var dx = RoadX(z + 0.5f) - RoadX(z - 0.5f);
            return Mathf.Atan2(dx, 1f) * Mathf.Rad2Deg;
        }

        private static Vector3 RoadPoint(float z, int side = 0, float offset = 0f)
        {
            return new Vector3(RoadX(z) + side * offset, 0f, z);
        }

        /// <summary>Huong vuong goc voi con duong, chi sang ben phai.</summary>
        private static Vector3 RoadRight(float z)
        {
            return Quaternion.Euler(0f, RoadYaw(z), 0f) * Vector3.right;
        }

        private static float SmoothStep(float from, float to, float value)
        {
            return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, value));
        }

        private static float GroundHeight(Terrain terrain, float x, float z)
        {
            return terrain.SampleHeight(new Vector3(x, 0f, z)) + terrain.transform.position.y;
        }

        // ------------------------------------------------------------------ terrain

        private static Terrain BuildTerrain(Transform parent)
        {
            var data = AssetDatabase.LoadAssetAtPath<TerrainData>(TerrainDataPath);
            if (data == null)
            {
                data = new TerrainData { name = "OpeningTerrainData" };
                AssetDatabase.CreateAsset(data, TerrainDataPath);
            }

            data.heightmapResolution = HeightResolution;
            data.alphamapResolution = AlphaResolution;
            data.baseMapResolution = 512;
            data.size = new Vector3(WorldWidth, WorldHeight, WorldLength);
            data.SetHeights(0, 0, GenerateHeights());

            var layers = new[] { "layer_ground_grass", "layer_ground_soil", "layer_ground_road", "layer_ground_rock" }
                .Select(name => AssetDatabase.LoadAssetAtPath<TerrainLayer>(TerrainLayerRoot + "/" + name + ".terrainlayer"))
                .ToArray();
            data.terrainLayers = layers;
            data.SetAlphamaps(0, 0, GenerateSplatMap(layers.Length));
            EditorUtility.SetDirty(data);

            var terrainObject = Terrain.CreateTerrainGameObject(data);
            terrainObject.name = "Opening Terrain";
            terrainObject.transform.SetParent(parent, false);
            terrainObject.transform.position = Vector3.zero;
            terrainObject.isStatic = true;

            var terrain = terrainObject.GetComponent<Terrain>();
            terrain.drawInstanced = true;
            terrain.heightmapPixelError = 3f;
            terrain.basemapDistance = 600f;
            terrain.shadowCastingMode = ShadowCastingMode.On;
            terrain.allowAutoConnect = false;
            terrain.Flush();

            // Am thanh buoc chan theo lop dat
            var footsteps = terrainObject.AddComponent<FootstepSurface>();
            var so = new SerializedObject(footsteps);
            var rules = so.FindProperty("terrainSurfaceRules");
            var surfaces = new[] { FootstepSurfaceType.Grass, FootstepSurfaceType.Dirt, FootstepSurfaceType.Dirt, FootstepSurfaceType.Stone };
            rules.arraySize = layers.Length;
            for (var i = 0; i < layers.Length; i++)
            {
                var rule = rules.GetArrayElementAtIndex(i);
                rule.FindPropertyRelative("terrainLayer").objectReferenceValue = layers[i];
                rule.FindPropertyRelative("surface").enumValueIndex = (int)surfaces[i];
            }
            so.ApplyModifiedPropertiesWithoutUndo();

            return terrain;
        }

        private static float FieldMask(float z, float distanceFromRoad)
        {
            var zMask = SmoothStep(FieldStartZ - 1.5f, FieldStartZ + 0.5f, z) *
                        (1f - SmoothStep(FieldEndZ - 0.5f, FieldEndZ + 1.5f, z));
            var sideMask = SmoothStep(FieldInner - 1.4f, FieldInner + 0.1f, distanceFromRoad) *
                           (1f - SmoothStep(FieldOuter, FieldOuter + 2.5f, distanceFromRoad));
            return zMask * sideMask;
        }

        /// <summary>Bo ruong (bo dat nho) giua cac thua ruong.</summary>
        private static float BundMask(float z, float distanceFromRoad)
        {
            var stride = FieldRowLength + FieldRowGap;
            var phase = Mathf.Repeat(z - FieldStartZ, stride);
            var rowBund = phase > FieldRowLength
                ? 1f - SmoothStep(0.35f, FieldRowGap * 0.5f + 0.2f, Mathf.Abs(phase - (FieldRowLength + FieldRowGap * 0.5f)))
                : 0f;
            var columnBund = 1f - SmoothStep(0.4f, 0.95f, Mathf.Abs(distanceFromRoad - FieldSplit));
            return Mathf.Max(rowBund, columnBund);
        }

        private static IEnumerable<(Vector2 center, float radius)> FlatPads()
        {
            foreach (var house in Houses)
                yield return (house.Center, HousePadRadius);

            yield return (new Vector2(RoadX(GateZ), GrandmaHouseZ - 6f), GrandmaPadRadius);
        }

        private static float[,] GenerateHeights()
        {
            var pads = FlatPads().ToArray();
            var heights = new float[HeightResolution, HeightResolution];

            for (var zi = 0; zi < HeightResolution; zi++)
            {
                var z = zi / (float)(HeightResolution - 1) * WorldLength;
                var roadX = RoadX(z);

                for (var xi = 0; xi < HeightResolution; xi++)
                {
                    var x = xi / (float)(HeightResolution - 1) * WorldWidth;
                    var distance = Mathf.Abs(x - roadX);
                    var noise = Mathf.PerlinNoise(x * 0.03f + 3.1f, z * 0.03f + 7.7f);

                    var h = 1.15f + (noise - 0.5f) * 0.5f;

                    // Ruong lua: long chao thap hon mat duong, co bo ruong
                    var field = FieldMask(z, distance);
                    h = Mathf.Lerp(h, FieldHeight, field);
                    h = Mathf.Lerp(h, FieldHeight + 0.32f, BundMask(z, distance) * field);

                    // Doi thap hai ben va hai dau map lam bien tu nhien
                    var hill = SmoothStep(BoundaryOffset - 4f, BoundaryOffset + 16f, distance);
                    var hillNoise = Mathf.PerlinNoise(x * 0.05f + 11f, z * 0.05f + 5f);
                    h += hill * (4.5f + hillNoise * 5f);
                    h += (1f - SmoothStep(0f, 7f, z)) * 5f;
                    h += SmoothStep(WorldLength - 14f, WorldLength, z) * 6f;

                    // San phang cho nha
                    foreach (var pad in pads)
                    {
                        var padDistance = Vector2.Distance(new Vector2(x, z), pad.center);
                        var padBlend = 1f - SmoothStep(pad.radius, pad.radius + 5f, padDistance);
                        h = Mathf.Lerp(h, RoadHeight, padBlend);
                    }

                    // Mat duong dat
                    var roadZ = 1f - SmoothStep(GateZ, GateZ + 3f, z);
                    var road = (1f - SmoothStep(RoadHalfWidth, RoadHalfWidth + 2.8f, distance)) * roadZ;
                    h = Mathf.Lerp(h, RoadHeight + (noise - 0.5f) * 0.05f, road);

                    heights[zi, xi] = Mathf.Clamp01(h / WorldHeight);
                }
            }

            return heights;
        }

        private static float[,,] GenerateSplatMap(int layerCount)
        {
            var pads = FlatPads().ToArray();
            var map = new float[AlphaResolution, AlphaResolution, layerCount];
            var weights = new float[layerCount];

            for (var zi = 0; zi < AlphaResolution; zi++)
            {
                var z = zi / (float)(AlphaResolution - 1) * WorldLength;
                var roadX = RoadX(z);

                for (var xi = 0; xi < AlphaResolution; xi++)
                {
                    var x = xi / (float)(AlphaResolution - 1) * WorldWidth;
                    var distance = Mathf.Abs(x - roadX);
                    var noise = Mathf.PerlinNoise(x * 0.08f + 4f, z * 0.08f + 11f);

                    var roadZ = 1f - SmoothStep(GateZ, GateZ + 3f, z);
                    var road = (1f - SmoothStep(RoadHalfWidth - 0.6f, RoadHalfWidth + 0.5f + noise * 0.9f, distance)) * roadZ;
                    var field = FieldMask(z, distance);
                    var hill = SmoothStep(BoundaryOffset - 2f, BoundaryOffset + 12f, distance);

                    var pad = 0f;
                    foreach (var p in pads)
                        pad = Mathf.Max(pad, 1f - SmoothStep(p.radius - 2f, p.radius + 1f, Vector2.Distance(new Vector2(x, z), p.center)));

                    weights[0] = Mathf.Max(0.05f, 1.1f - road - field - pad * 0.6f);   // co
                    weights[1] = field * 1.5f + pad * 0.7f + noise * 0.08f;               // dat
                    weights[2] = road * 3f;                                             // duong
                    if (layerCount > 3)
                        weights[3] = hill * (0.2f + noise * 0.6f);                      // da

                    var sum = 0f;
                    for (var i = 0; i < layerCount; i++)
                        sum += weights[i];

                    for (var i = 0; i < layerCount; i++)
                        map[zi, xi, i] = weights[i] / sum;
                }
            }

            return map;
        }

        // ------------------------------------------------------------------ doan 2: ruong lua

        private static void BuildRiceFields(Terrain terrain, Transform parent)
        {
            var library = AssetDatabase.LoadAssetAtPath<RiceFoliageLibrary>(RiceLibraryPath);
            var waterMaterial = AssetDatabase.LoadAssetAtPath<Material>(RiceWaterMaterialPath);
            if (library == null)
            {
                Debug.LogWarning("[01_Opening] Khong tim thay " + RiceLibraryPath + " - bo qua lua.");
                return;
            }

            // Lua chiem vua cay dip Tet: chu yeu ma non, co nuoc
            var stages = new[] { 1, 0, 2, 1, 0, 2, 1, 3 };
            var maxStage = Mathf.Max(0, library.StageCount - 1);
            var waterRoot = Group("Nuoc_Ruong", parent);
            var index = 0;

            for (var side = -1; side <= 1; side += 2)
            {
                for (var row = 0; row < FieldRows; row++)
                {
                    var z0 = FieldStartZ + row * (FieldRowLength + FieldRowGap);
                    var z1 = z0 + FieldRowLength;

                    for (var column = 0; column < 2; column++)
                    {
                        var inner = column == 0 ? FieldInner : FieldSplit + 0.85f;
                        var outer = column == 0 ? FieldSplit - 0.85f : FieldOuter;

                        var polygon = new[]
                        {
                            new Vector2(RoadX(z0) + side * inner, z0),
                            new Vector2(RoadX(z0) + side * outer, z0),
                            new Vector2(RoadX(z1) + side * outer, z1),
                            new Vector2(RoadX(z1) + side * inner, z1)
                        };

                        var center = polygon.Aggregate(Vector2.zero, (sum, p) => sum + p) / polygon.Length;
                        var stage = Mathf.Min(stages[index % stages.Length], maxStage);
                        var name = "Thua_Ruong_" + (index + 1).ToString("00");

                        var field = new GameObject(name);
                        field.transform.SetParent(parent, false);
                        field.transform.position = new Vector3(center.x, 0f, center.y);
                        field.AddComponent<SuburbanRicePatchRenderer>().Configure(
                            library, stage, polygon.Select(p => p - center).ToArray(), 0.6f, 2800 + index * 53, terrain);

                        if (waterMaterial != null && stage <= 2)
                            BuildWater(waterRoot, name, polygon, waterMaterial);

                        index++;
                    }
                }
            }
        }

        private static void BuildWater(Transform parent, string name, Vector2[] polygon, Material material)
        {
            var level = FieldHeight + 0.07f;
            var vertices = polygon.Select(p => new Vector3(p.x, level, p.y)).ToArray();

            // Hai mat de khong phu thuoc chieu ve cua da giac
            var triangles = new List<int>();
            for (var i = 1; i < vertices.Length - 1; i++)
            {
                triangles.AddRange(new[] { 0, i, i + 1 });
                triangles.AddRange(new[] { 0, i + 1, i });
            }

            var mesh = new Mesh { name = "Water - " + name, vertices = vertices, triangles = triangles.ToArray() };
            mesh.normals = vertices.Select(_ => Vector3.up).ToArray();
            mesh.RecalculateBounds();

            var water = new GameObject("Nuoc - " + name);
            water.transform.SetParent(parent, false);
            water.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = water.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            water.isStatic = true;
        }

        // ------------------------------------------------------------------ tre, cay

        private static void BuildVegetation(Terrain terrain, Transform parent)
        {
            var rng = new System.Random(2801);
            var bambooRoot = Group("Rang_Tre", parent);
            var treeRoot = Group("Cay_Xa", parent);
            var pads = FlatPads().ToArray();

            // Rang tre chay doc hai ben, ngay truoc doi - "tuong" tu nhien cua map
            var count = 0;
            for (var z = 14f; z < GateZ + 20f; z += 11f + (float)rng.NextDouble() * 5f)
            {
                for (var side = -1; side <= 1; side += 2)
                {
                    var offset = 26.5f + (float)rng.NextDouble() * 3f;
                    var point = RoadPoint(z, side, offset);
                    if (pads.Any(p => Vector2.Distance(p.center, new Vector2(point.x, point.z)) < p.radius + 4f))
                        continue;

                    PlaceGrounded(BambooPrefab, bambooRoot, terrain, point.x, point.z,
                        (float)rng.NextDouble() * 360f, 8f + (float)rng.NextDouble() * 3f, "Bui_Tre_" + (++count).ToString("00"));
                }
            }

            // Cay lon tren doi phia sau
            count = 0;
            for (var z = 10f; z < WorldLength - 6f; z += 15f + (float)rng.NextDouble() * 6f)
            {
                for (var side = -1; side <= 1; side += 2)
                {
                    var offset = 36f + (float)rng.NextDouble() * 12f;
                    var point = RoadPoint(z, side, offset);
                    if (point.x < 3f || point.x > WorldWidth - 3f)
                        continue;

                    var prefab = TreePrefabs[rng.Next(TreePrefabs.Length)];
                    PlaceGrounded(prefab, treeRoot, terrain, point.x, point.z,
                        (float)rng.NextDouble() * 360f, 9f + (float)rng.NextDouble() * 5f, "Cay_" + (++count).ToString("00"));
                }
            }

            // Rom ra canh ruong
            var hayRoot = Group("Dong_Rom", parent);
            var hay = new[] { (1, 61f), (-1, 92f), (1, 117f), (-1, 49f), (-1, 128f) };
            for (var i = 0; i < hay.Length; i++)
            {
                var point = RoadPoint(hay[i].Item2, hay[i].Item1, 25.3f);
                PlaceGrounded(Haystack, hayRoot, terrain, point.x, point.z, rng.Next(0, 360), 2.2f, "Dong_Rom_" + (i + 1));
            }
        }

        // ------------------------------------------------------------------ doan 1: dau lang

        private static void BuildVillageEntrance(Terrain terrain, Transform parent)
        {
            var banyan = RoadPoint(15f, -1, 9.5f);
            PlaceGrounded(BanyanTree, parent, terrain, banyan.x, banyan.z, 35f, 10f, "Cay_Da_Dau_Lang");

            var bench = RoadPoint(13f, -1, 5.2f);
            PlaceGrounded(WoodenBench, parent, terrain, bench.x, bench.z, RoadYaw(13f) + 90f, 0.9f, "Ghe_Go_Goc_Da");

            BuildBanner(terrain, parent, 41f, "CHÚC MỪNG NĂM MỚI", "Bang_Ron_Dau_Lang");
        }

        private static void BuildBanner(Terrain terrain, Transform parent, float z, string text, string name)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.position = new Vector3(RoadX(z), RoadHeight, z);
            root.rotation = Quaternion.Euler(0f, RoadYaw(z), 0f);

            var bamboo = GetMaterial("Mat_Than_Tre", new Color(0.55f, 0.6f, 0.3f), 0.25f);
            var red = GetMaterial("Mat_Vai_Do", new Color(0.72f, 0.06f, 0.05f), 0.2f);
            const float halfSpan = 3.9f;
            const float poleHeight = 4.6f;

            for (var side = -1; side <= 1; side += 2)
            {
                var ground = GroundHeight(terrain, root.position.x + RoadRight(z).x * side * halfSpan,
                    z + RoadRight(z).z * side * halfSpan) - RoadHeight;
                Primitive(PrimitiveType.Cylinder, "Cot_Tre", root, new Vector3(side * halfSpan, ground + poleHeight * 0.5f, 0f),
                    Quaternion.identity, new Vector3(0.14f, poleHeight * 0.5f, 0.14f), bamboo, true);
            }

            Primitive(PrimitiveType.Cube, "Bang_Vai", root, new Vector3(0f, 3.75f, 0f), Quaternion.identity,
                new Vector3(halfSpan * 2f - 0.2f, 0.95f, 0.05f), red, false);

            CreateLabel(text, root, new Vector3(0f, 3.75f, -0.04f), 0.048f, new Color(1f, 0.84f, 0.3f));
            var back = CreateLabel(text, root, new Vector3(0f, 3.75f, 0.04f), 0.048f, new Color(1f, 0.84f, 0.3f));
            back.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        }

        // ------------------------------------------------------------------ doan 3: cay do

        private static void BuildFallenLog(Terrain terrain, Transform parent, Transform gameplayRoot)
        {
            var wood = GetMaterial("Mat_Go_Kho", new Color(0.36f, 0.25f, 0.16f), 0.15f);
            var across = RoadRight(LogZ);
            const float radius = 0.32f;
            const float length = 8.5f;

            Primitive(PrimitiveType.Cylinder, "Khuc_Go_Chan_Duong", parent,
                new Vector3(RoadX(LogZ), RoadHeight + radius - 0.05f, LogZ),
                Quaternion.FromToRotation(Vector3.up, across),
                new Vector3(radius * 2f, length * 0.5f, radius * 2f), wood, true);

            var stump = RoadPoint(LogZ + 1.2f, 1, 5.2f);
            PlaceGrounded(TreePrefabRoot + "/Deciduous_tree_stump.prefab", parent, terrain, stump.x, stump.z, 20f, 1.4f, "Goc_Cay_Gay");

            for (var side = -1; side <= 1; side += 2)
            {
                var stone = RoadPoint(LogZ, side, 4.6f);
                PlaceGrounded(EnvPrefabRoot + (side < 0 ? "/Stone1.prefab" : "/Stone2.prefab"), parent, terrain,
                    stone.x, stone.z, side * 40f, 1.1f, "Da_Ben_Go");

                // Hang rao tre hai ben de nguoi choi phai nhay qua khuc go
                for (var i = 0; i < 4; i++)
                {
                    var z = LogZ - 6f + i * 4f;
                    var fence = RoadPoint(z, side, 3.9f);
                    PlaceGrounded(BambooFence, parent, terrain, fence.x, fence.z, RoadYaw(z) + 90f, 1.2f,
                        "Rao_Tre_" + (side < 0 ? "Trai_" : "Phai_") + (i + 1));
                }

                var wallCenter = RoadPoint(LogZ, side, 4.1f);
                InvisibleWall(gameplayRoot, "Chan_Vong_Khuc_Go", new Vector3(wallCenter.x, RoadHeight + 1.5f, wallCenter.z),
                    RoadYaw(LogZ), new Vector3(0.6f, 3f, 16f));
            }
        }

        // ------------------------------------------------------------------ doan 4: xom nha dan

        private static void BuildHamlet(Terrain terrain, Transform parent)
        {
            BuildBanner(terrain, parent, 158f, "XUÂN SUM VẦY", "Bang_Ron_Vao_Xom");

            foreach (var house in Houses)
            {
                var center = house.Center;
                var yaw = RoadYaw(house.z) + (house.side < 0 ? 90f : -90f);   // mat nha quay ra duong
                var instance = PlaceGrounded(house.path, parent, terrain, center.x, center.y, yaw, house.height, house.name);
                if (instance != null)
                    AddBoundsCollider(instance, 0.85f);

                var behind = RoadPoint(house.z + 3f, house.side, house.offset + 8.5f);
                PlaceGrounded(BananaGrove, parent, terrain, behind.x, behind.z, house.z * 7f, 4.5f, house.name + "_Vuon_Chuoi");

                if (!house.decorate)
                    continue;

                // Do Tet truoc san: quat, dao, cuc
                var front = house.offset - 7.8f;
                var kumquat = RoadPoint(house.z - 2.4f, house.side, front);
                var peach = RoadPoint(house.z + 2.4f, house.side, front);
                var flower1 = RoadPoint(house.z - 1f, house.side, front - 0.4f);
                var flower2 = RoadPoint(house.z + 1f, house.side, front - 0.4f);
                PlaceGrounded(KumquatPot, parent, terrain, kumquat.x, kumquat.z, 0f, 1.6f, house.name + "_Chau_Quat");
                PlaceGrounded(PeachBlossomPot, parent, terrain, peach.x, peach.z, 0f, 2f, house.name + "_Chau_Dao");
                PlaceGrounded(ChrysanthemumPot, parent, terrain, flower1.x, flower1.z, 0f, 0.7f, house.name + "_Chau_Cuc_1");
                PlaceGrounded(ChrysanthemumPot, parent, terrain, flower2.x, flower2.z, 0f, 0.7f, house.name + "_Chau_Cuc_2");
            }
        }

        // ------------------------------------------------------------------ doan 5: cong nha ba

        private static void BuildGrandmaGate(Terrain terrain, Transform parent)
        {
            var gateX = RoadX(GateZ);
            var yaw = RoadYaw(GateZ);

            PlaceGrounded(GardenGate, parent, terrain, gateX, GateZ, yaw, 3.2f, "Cong_Nha_Ba");

            // Tuong rao hai ben cong
            for (var side = -1; side <= 1; side += 2)
            {
                for (var i = 0; i < 5; i++)
                {
                    var p = RoadPoint(GateZ, side, 4.6f + i * 5.4f);
                    PlaceGrounded(GardenWall, parent, terrain, p.x, p.z, yaw, 2f,
                        "Tuong_Rao_" + (side < 0 ? "Trai_" : "Phai_") + (i + 1));
                }

                var maiPot = RoadPoint(GateZ - 1.4f, side, 2.7f);
                PlaceGrounded(YellowMaiPot, parent, terrain, maiPot.x, maiPot.z, side * 30f, 2.2f, "Chau_Mai_Truoc_Cong");
            }

            // Cay mai lon trong san - moc dinh huong nhin thay tu xa
            PlaceGrounded(YellowMaiPot, parent, terrain, gateX + 5.5f, GateZ + 9f, 15f, 5.5f, "Cay_Mai_Lon_San_Nha_Ba");
            PlaceGrounded(KumquatPot, parent, terrain, gateX - 3.5f, GateZ + 6f, 0f, 1.7f, "Chau_Quat_San_Nha_Ba");

            // Nha ba
            var house = PlaceGrounded(GrandmaHouse, parent, terrain, gateX, GrandmaHouseZ, 180f, 6.5f, "Nha_Ba");
            if (house != null)
            {
                AddBoundsCollider(house, 0.85f);
                if (TryGetBounds(house, out var bounds))
                    BuildKitchenSmoke(parent, new Vector3(bounds.center.x + bounds.extents.x * 0.5f, bounds.max.y - 0.3f, bounds.center.z + 1f));
            }

            BuildCayNeu(terrain, parent, new Vector3(gateX - 6f, 0f, GateZ + 8f));
        }

        private static void BuildCayNeu(Terrain terrain, Transform parent, Vector3 position)
        {
            var root = new GameObject("Cay_Neu").transform;
            root.SetParent(parent, false);
            root.position = new Vector3(position.x, GroundHeight(terrain, position.x, position.z), position.z);

            const float height = 8f;
            Primitive(PrimitiveType.Cylinder, "Than_Neu", root, new Vector3(0f, height * 0.5f, 0f), Quaternion.identity,
                new Vector3(0.12f, height * 0.5f, 0.12f), GetMaterial("Mat_Than_Tre", new Color(0.55f, 0.6f, 0.3f), 0.25f), true);
            Primitive(PrimitiveType.Sphere, "Ngon_La_Tre", root, new Vector3(0f, height + 0.3f, 0f), Quaternion.identity,
                new Vector3(1.3f, 0.9f, 1.3f), GetMaterial("Mat_La_Tre", new Color(0.3f, 0.45f, 0.18f), 0.1f), false);

            var red = GetMaterial("Mat_Vai_Do", new Color(0.72f, 0.06f, 0.05f), 0.2f);
            var gold = GetMaterial("Mat_Vang_Kim", new Color(0.95f, 0.72f, 0.2f), 0.5f);
            for (var i = 0; i < 4; i++)
            {
                var y = height - 1.2f - i * 0.55f;
                Primitive(PrimitiveType.Cube, "Dai_Treo_" + (i + 1), root, new Vector3(0.22f, y, 0f), Quaternion.identity,
                    new Vector3(0.18f, 0.4f, 0.02f), i % 2 == 0 ? red : gold, false);
            }
        }

        private static void BuildKitchenSmoke(Transform parent, Vector3 position)
        {
            var go = new GameObject("Khoi_Bep");
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);

            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = true;
            main.duration = 5f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 0.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(1.2f, 2.4f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new Color(0.78f, 0.76f, 0.72f, 0.35f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 60;
            main.prewarm = true;

            var emission = ps.emission;
            emission.rateOverTime = 4f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 8f;
            shape.radius = 0.25f;

            var velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(0.15f, 0.35f);
            velocity.y = new ParticleSystem.MinMaxCurve(0f, 0f);
            velocity.z = new ParticleSystem.MinMaxCurve(0f, 0f);

            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 2.2f));

            var color = ps.colorOverLifetime;
            color.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
            color.color = gradient;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = GetSmokeMaterial();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        // ------------------------------------------------------------------ den long doc duong

        private static void BuildLanternPoles(Terrain terrain, Transform parent)
        {
            var wood = GetMaterial("Mat_Go_Cot", new Color(0.32f, 0.22f, 0.14f), 0.2f);
            var fallbackLantern = GetMaterial("Mat_Den_Long_Do", new Color(0.85f, 0.1f, 0.05f), 0.4f, new Color(1f, 0.25f, 0.08f) * 1.6f);
            var index = 0;

            for (var z = 163f; z <= GateZ - 4f; z += 10f)
            {
                var side = index % 2 == 0 ? 1 : -1;
                var basePoint = RoadPoint(z, side, 3.8f);
                var ground = GroundHeight(terrain, basePoint.x, basePoint.z);
                var root = new GameObject("Cot_Den_" + (++index).ToString("00")).transform;
                root.SetParent(parent, false);
                root.position = new Vector3(basePoint.x, ground, basePoint.z);
                root.rotation = Quaternion.Euler(0f, RoadYaw(z), 0f);

                const float poleHeight = 3.3f;
                Primitive(PrimitiveType.Cylinder, "Cot", root, new Vector3(0f, poleHeight * 0.5f, 0f), Quaternion.identity,
                    new Vector3(0.12f, poleHeight * 0.5f, 0.12f), wood, true);
                Primitive(PrimitiveType.Cube, "Tay_Treo", root, new Vector3(-side * 0.45f, poleHeight - 0.08f, 0f), Quaternion.identity,
                    new Vector3(0.9f, 0.07f, 0.07f), wood, false);

                var lanternPos = root.TransformPoint(new Vector3(-side * 0.8f, poleHeight - 0.55f, 0f));
                var lantern = PlaceAt(ChineseLamp, root, lanternPos, RoadYaw(z), 0.75f, "Den_Long");
                if (lantern == null)
                {
                    var sphere = Primitive(PrimitiveType.Sphere, "Den_Long", root, Vector3.zero, Quaternion.identity,
                        new Vector3(0.45f, 0.55f, 0.45f), fallbackLantern, false);
                    sphere.transform.position = lanternPos;
                }

                var lightGO = new GameObject("Anh_Den");
                lightGO.transform.SetParent(root, false);
                lightGO.transform.position = lanternPos + Vector3.down * 0.2f;
                var light = lightGO.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = new Color(1f, 0.55f, 0.28f);
                light.range = 7f;
                light.intensity = 1.6f;
                light.shadows = LightShadows.None;
            }
        }

        // ------------------------------------------------------------------ gameplay

        private static void BuildInvisibleWalls(Terrain terrain, Transform parent)
        {
            const float step = 8f;
            for (var z = 3f; z < WorldLength - 3f; z += step)
            {
                for (var side = -1; side <= 1; side += 2)
                {
                    var a = RoadPoint(z, side, BoundaryOffset);
                    var b = RoadPoint(z + step, side, BoundaryOffset);
                    var mid = (a + b) * 0.5f;
                    var direction = b - a;
                    var yaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
                    mid.y = GroundHeight(terrain, mid.x, mid.z) + 4f;
                    InvisibleWall(parent, "Bien_" + (side < 0 ? "Trai" : "Phai"), mid, yaw,
                        new Vector3(1f, 12f, direction.magnitude + 0.6f));
                }
            }

            var width = BoundaryOffset * 2f + 4f;
            InvisibleWall(parent, "Bien_Dau_Map", new Vector3(RoadX(5f), RoadHeight + 3f, 5f), RoadYaw(5f),
                new Vector3(width, 10f, 1f));

            // Cong nha ba dong: phai nhan E de vao
            InvisibleWall(parent, "Bien_Cong_Nha_Ba", new Vector3(RoadX(GateZ), RoadHeight + 3f, GateZ + 0.7f), RoadYaw(GateZ),
                new Vector3(width, 8f, 1f));
        }

        private static void InvisibleWall(Transform parent, string name, Vector3 center, float yaw, Vector3 size)
        {
            var wall = new GameObject(name);
            wall.transform.SetParent(parent, false);
            wall.transform.SetPositionAndRotation(center, Quaternion.Euler(0f, yaw, 0f));
            wall.AddComponent<BoxCollider>().size = size;
            wall.isStatic = true;
        }

        private static void BuildGameplay(Terrain terrain, Transform parent)
        {
            var tutorials = Group("Tutorials", parent);
            var stories = Group("Story", parent);
            var interactables = Group("Interactables", parent);
            string Key(string key) => "<color=" + GuideHUD.KeyColor + ">" + key + "</color>";

            // Spawn
            var spawn = new GameObject("SpawnPoint_OpeningStart");
            spawn.transform.SetParent(parent, false);
            spawn.transform.SetPositionAndRotation(new Vector3(RoadX(SpawnZ), RoadHeight + 0.05f, SpawnZ), Quaternion.Euler(0f, RoadYaw(SpawnZ), 0f));
            var spawnPoint = spawn.AddComponent<SceneSpawnPoint>();
            var spawnSo = new SerializedObject(spawnPoint);
            spawnSo.FindProperty("spawnId").stringValue = "OpeningStart";
            spawnSo.ApplyModifiedPropertiesWithoutUndo();

            // ---- Tutorials
            var move = Zone<TutorialTrigger>(tutorials, "T1_Di_Chuyen", SpawnZ, 14f);
            move.Configure(TutorialTrigger.TutorialAction.Move, Key("[W] [A] [S] [D]") + "   Di chuyển");

            var look = Zone<TutorialTrigger>(tutorials, "T2_Xoay_Camera", 24f, 30f);
            look.Configure(TutorialTrigger.TutorialAction.Look, Key("[Chuột]") + "   Xoay góc nhìn", move);

            var view = Zone<TutorialTrigger>(tutorials, "T3_Doi_Goc_Nhin", 44f, 10f);
            view.Configure(TutorialTrigger.TutorialAction.ToggleView, Key("[V]") + "   Đổi góc nhìn thứ nhất / thứ ba", look);

            var sprint = Zone<TutorialTrigger>(tutorials, "T4_Chay", 60f, 12f);
            sprint.Configure(TutorialTrigger.TutorialAction.Sprint, "Giữ " + Key("[Shift]") + "   để chạy  —  chạy lâu sẽ hết thể lực");

            var jump = Zone<TutorialTrigger>(tutorials, "T5_Nhay", LogZ - 6f, 8f);
            jump.Configure(TutorialTrigger.TutorialAction.Jump, Key("[Space]") + "   Nhảy qua khúc gỗ chắn đường");

            var interact = Zone<TutorialTrigger>(tutorials, "T6_Tuong_Tac", 182f, 14f);
            interact.Configure(TutorialTrigger.TutorialAction.Interact, "Đến gần người hoặc đồ vật, nhấn " + Key("[E]") + "  để tương tác");

            // ---- Loi dan cot truyen
            var start = Zone<StoryTrigger>(stories, "S1_Mo_Dau", SpawnZ, 4f);
            start.Configure(true, "Đi theo đường làng về nhà bà",
                new GuideLine("", "Hai mươi tám Tết... Cuối cùng cũng về tới đầu làng.", 3.8f),
                new GuideLine("", "Ba năm rồi mới về quê. Không biết bà có còn khỏe không...", 4.2f));

            Zone<StoryTrigger>(stories, "S2_Ruong_Lua", 80f, 6f).Configure(false, "",
                new GuideLine("", "Ruộng lúa vẫn xanh như ngày nào. Hồi bé mình hay theo bà ra đồng bắt cào cào.", 4.5f));

            Zone<StoryTrigger>(stories, "S3_Duong_Vang", 124f, 6f).Configure(false, "",
                new GuideLine("", "Đường làng vắng hơn mình nhớ... Tết đến nơi rồi mà chẳng thấy mấy ai.", 4.2f));

            Zone<StoryTrigger>(stories, "S4_Vao_Xom", 163f, 6f).Configure(false, "Chào bác Tư hàng xóm",
                new GuideLine("", "Xóm mình đây rồi. Nhà nào cũng treo đèn lồng, bày chậu quất.", 4f),
                new GuideLine("", "Kia có phải bác Tư không nhỉ?", 3f));

            Zone<StoryTrigger>(stories, "S5_Cong_Nha_Ba", 243f, 6f).Configure(false, "Vào nhà bà — nhấn E trước cổng",
                new GuideLine("", "Cổng nhà bà đây rồi! Cây mai trước sân vẫn vàng rực như hồi bé.", 4.5f));

            // ---- NPC bac Tu (placeholder, thay bang model NPC that sau)
            var npc = BuildNpcPlaceholder(terrain, interactables, RoadPoint(188f, 1, 5f), RoadYaw(188f) - 90f);
            var npcInteract = npc.AddComponent<SimpleInteractable>();
            npcInteract.Configure("bác Tư", "Nói chuyện với", "Về nhà bà ở cuối xóm",
                new GuideLine("Bác Tư", "Ơ kìa, cháu về đấy à? Bà cháu ngóng mãi, ngày nào cũng ra đầu ngõ đứng trông.", 4.6f),
                new GuideLine("Bác Tư", "Năm nay chợ Tết vắng lắm. Thanh niên trong làng đi làm xa hết, chẳng mấy đứa về.", 4.6f),
                new GuideLine("Bác Tư", "Lại nghe đâu người ta tính chặt cây mai cổ thụ ở sân đình... Buồn lắm cháu ạ.", 4.6f),
                new GuideLine("Bác Tư", "Thôi, cháu về với bà đi kẻo bà đợi. Rảnh thì qua bác uống chén trà.", 4f));
            npcInteract.SetRepeatLines(
                new GuideLine("Bác Tư", "Về với bà đi cháu. Nhà cuối xóm, chỗ có cây mai to ấy.", 3.6f));

            // ---- Bao li xi roi tren duong
            var lixi = BuildLiXi(interactables, new Vector3(RoadX(201f) - RoadRight(201f).x * 1.6f, RoadHeight + 0.45f, 201f - RoadRight(201f).z * 1.6f));
            var lixiInteract = lixi.AddComponent<SimpleInteractable>();
            lixiInteract.Configure("bao lì xì", "Nhặt", "",
                new GuideLine("", "Bao lì xì ai đánh rơi đây... Lát nữa hỏi bà xem của nhà ai.", 4f));
            lixiInteract.ConfigureItem(10, 70f, 0.06f);

            // ---- Cong sang 02_House
            var portalGO = new GameObject("Portal_To_" + NextSceneName);
            portalGO.transform.SetParent(parent, false);
            portalGO.transform.SetPositionAndRotation(new Vector3(RoadX(GateZ - 1f), RoadHeight + 1f, GateZ - 1f), Quaternion.Euler(0f, RoadYaw(GateZ), 0f));
            var portal = portalGO.AddComponent<ScenePortal>();
            var portalSo = new SerializedObject(portal);
            portalSo.FindProperty("targetSceneName").stringValue = NextSceneName;
            portalSo.FindProperty("targetSpawnId").stringValue = NextSpawnId;
            portalSo.FindProperty("interactDistance").floatValue = 3.5f;
            portalSo.ApplyModifiedPropertiesWithoutUndo();
        }

        private static T Zone<T>(Transform parent, string name, float z, float depth) where T : GuideZone
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(new Vector3(RoadX(z), RoadHeight + 2f, z), Quaternion.Euler(0f, RoadYaw(z), 0f));
            var zone = go.AddComponent<T>();
            zone.Size = new Vector3(BoundaryOffset * 2f + 4f, 14f, depth);
            return zone;
        }

        private static GameObject BuildNpcPlaceholder(Terrain terrain, Transform parent, Vector3 point, float yaw)
        {
            var root = new GameObject("NPC_Bac_Tu (placeholder)");
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(new Vector3(point.x, GroundHeight(terrain, point.x, point.z), point.z), Quaternion.Euler(0f, yaw, 0f));

            var shirt = GetMaterial("Mat_NPC_Ao_Nau", new Color(0.35f, 0.24f, 0.17f), 0.1f);
            var trousers = GetMaterial("Mat_NPC_Quan", new Color(0.12f, 0.12f, 0.12f), 0.1f);
            var skin = GetMaterial("Mat_NPC_Da", new Color(0.86f, 0.66f, 0.5f), 0.3f);
            var hat = GetMaterial("Mat_NPC_Non_La", new Color(0.86f, 0.78f, 0.55f), 0.2f);

            Primitive(PrimitiveType.Capsule, "Chan", root.transform, new Vector3(0f, 0.45f, 0f), Quaternion.identity, new Vector3(0.42f, 0.45f, 0.36f), trousers, false);
            Primitive(PrimitiveType.Capsule, "Than", root.transform, new Vector3(0f, 1.12f, 0f), Quaternion.identity, new Vector3(0.52f, 0.38f, 0.4f), shirt, false);
            Primitive(PrimitiveType.Sphere, "Dau", root.transform, new Vector3(0f, 1.62f, 0.02f), Quaternion.identity, new Vector3(0.27f, 0.3f, 0.27f), skin, false);
            Primitive(PrimitiveType.Sphere, "Non_La", root.transform, new Vector3(0f, 1.8f, 0f), Quaternion.identity, new Vector3(0.62f, 0.13f, 0.62f), hat, false);

            var collider = root.AddComponent<CapsuleCollider>();
            collider.center = new Vector3(0f, 0.9f, 0f);
            collider.height = 1.8f;
            collider.radius = 0.3f;
            return root;
        }

        private static GameObject BuildLiXi(Transform parent, Vector3 position)
        {
            var root = new GameObject("Bao_Li_Xi");
            root.transform.SetParent(parent, false);
            root.transform.position = position;

            var red = GetMaterial("Mat_Li_Xi_Do", new Color(0.85f, 0.05f, 0.05f), 0.4f, new Color(0.35f, 0.02f, 0.01f));
            var gold = GetMaterial("Mat_Vang_Kim", new Color(0.95f, 0.72f, 0.2f), 0.5f);
            Primitive(PrimitiveType.Cube, "Phong_Bi", root.transform, Vector3.zero, Quaternion.identity, new Vector3(0.24f, 0.36f, 0.03f), red, false);
            Primitive(PrimitiveType.Cube, "Hoa_Van", root.transform, new Vector3(0f, 0.05f, -0.017f), Quaternion.identity, new Vector3(0.14f, 0.14f, 0.005f), gold, false);
            Primitive(PrimitiveType.Cube, "Hoa_Van_Sau", root.transform, new Vector3(0f, 0.05f, 0.017f), Quaternion.identity, new Vector3(0.14f, 0.14f, 0.005f), gold, false);
            return root;
        }

        // ------------------------------------------------------------------ player, camera, HUD, anh sang

        private static Transform EnsurePlayer()
        {
            var movement = UnityEngine.Object.FindFirstObjectByType<PlayerMovement>();
            GameObject player;

            if (movement != null)
            {
                player = movement.gameObject;
            }
            else
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
                player = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                player.name = "PlayerRoot";
            }

            player.transform.SetPositionAndRotation(
                new Vector3(RoadX(SpawnZ), RoadHeight + 0.05f, SpawnZ),
                Quaternion.Euler(0f, RoadYaw(SpawnZ), 0f));
            return player.transform;
        }

        private static void EnsureCamera(Transform player)
        {
            var camera = Camera.main;
            if (camera == null)
            {
                var go = new GameObject("Main Camera") { tag = "MainCamera" };
                camera = go.AddComponent<Camera>();
            }

            if (camera.GetComponent<AudioListener>() == null)
                camera.gameObject.AddComponent<AudioListener>();

            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 450f;
            camera.fieldOfView = 55f;
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.transform.position = player.position - player.forward * 4f + Vector3.up * 2.2f;
            camera.transform.rotation = Quaternion.LookRotation(player.position + Vector3.up * 1.4f - camera.transform.position);

            var controller = camera.GetComponent<PlayerCameraController>();
            if (controller == null)
                controller = camera.gameObject.AddComponent<PlayerCameraController>();
            controller.target = player;
            EditorUtility.SetDirty(controller);
        }

        private static void EnsureGuideHud()
        {
            var hud = UnityEngine.Object.FindFirstObjectByType<GuideHUD>();
            if (hud == null)
                hud = new GameObject("GuideHUD").AddComponent<GuideHUD>();

            var font = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
            if (font != null)
            {
                var so = new SerializedObject(hud);
                so.FindProperty("font").objectReferenceValue = font;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void ConfigureLighting()
        {
            // Chieu cuoi nam: nang vang thap, suong nhe lam mo cuoi duong
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.86f, 0.74f, 0.6f);
            RenderSettings.fogDensity = 0.0075f;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.78f, 0.7f, 0.6f);
            RenderSettings.ambientEquatorColor = new Color(0.55f, 0.47f, 0.38f);
            RenderSettings.ambientGroundColor = new Color(0.2f, 0.17f, 0.13f);
            RenderSettings.reflectionIntensity = 0.6f;

            var skybox = AssetDatabase.LoadAssetAtPath<Material>(SkyboxPath);
            if (skybox != null)
                RenderSettings.skybox = skybox;

            var sun = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None)
                .FirstOrDefault(l => l.type == LightType.Directional);
            if (sun == null)
            {
                sun = new GameObject("Directional Light").AddComponent<Light>();
                sun.type = LightType.Directional;
            }

            // Nang chieu tu phia sau nguoi choi -> canh phia truoc duoc chieu sang
            sun.name = "Directional Light - Nang Chieu Cuoi Nam";
            sun.transform.rotation = Quaternion.Euler(24f, 25f, 0f);
            sun.color = new Color(1f, 0.79f, 0.56f);
            sun.intensity = 1.25f;
            sun.shadows = LightShadows.Soft;
            RenderSettings.sun = sun;
        }

        private static void AddToBuildSettingsAfterIntro()
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            scenes.RemoveAll(s => s.path == ScenePath);

            var introIndex = scenes.FindIndex(s => s.path == IntroScenePath);
            scenes.Insert(introIndex >= 0 ? introIndex + 1 : scenes.Count, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        // ------------------------------------------------------------------ dat model

        private static GameObject InstantiateAsset(string path, Transform parent, string name)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset == null)
            {
                Debug.LogWarning("[01_Opening] Khong tim thay asset, bo qua: " + path);
                return null;
            }

            var instance = PrefabUtility.InstantiatePrefab(asset, parent.gameObject.scene) as GameObject;
            if (instance == null)
                instance = UnityEngine.Object.Instantiate(asset);

            instance.name = name;
            instance.transform.SetParent(parent, true);
            return instance;
        }

        /// <summary>Dat model len mat terrain, scale theo chieu cao mong muon.</summary>
        private static GameObject PlaceGrounded(string path, Transform parent, Terrain terrain, float x, float z,
            float yaw, float targetHeight, string name)
        {
            var instance = InstantiateAsset(path, parent, name);
            if (instance == null)
                return null;

            instance.transform.SetPositionAndRotation(new Vector3(x, 0f, z), Quaternion.Euler(0f, yaw, 0f));
            ScaleToHeight(instance, targetHeight);

            var ground = GroundHeight(terrain, x, z);
            if (TryGetBounds(instance, out var bounds))
                instance.transform.position += Vector3.up * (ground - bounds.min.y);
            else
                instance.transform.position = new Vector3(x, ground, z);

            return instance;
        }

        /// <summary>Dat model sao cho tam bounds nam dung vi tri (dung cho vat treo).</summary>
        private static GameObject PlaceAt(string path, Transform parent, Vector3 position, float yaw, float targetHeight, string name)
        {
            var instance = InstantiateAsset(path, parent, name);
            if (instance == null)
                return null;

            instance.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            ScaleToHeight(instance, targetHeight);

            if (TryGetBounds(instance, out var bounds))
                instance.transform.position += position - bounds.center;

            return instance;
        }

        private static void ScaleToHeight(GameObject instance, float targetHeight)
        {
            if (TryGetBounds(instance, out var bounds) && bounds.size.y > 0.001f)
                instance.transform.localScale *= Mathf.Clamp(targetHeight / bounds.size.y, 0.01f, 50f);
        }

        private static bool TryGetBounds(GameObject go, out Bounds bounds)
        {
            var renderers = go.GetComponentsInChildren<Renderer>(true).Where(r => r.enabled && !(r is ParticleSystemRenderer)).ToArray();
            if (renderers.Length == 0)
            {
                bounds = default;
                return false;
            }

            bounds = renderers[0].bounds;
            for (var i = 1; i < renderers.Length; i++)
                bounds.Encapsulate(renderers[i].bounds);
            return true;
        }

        /// <summary>Model Meshy/FBX thuong khong co collider: them hop va cham theo bounds.</summary>
        private static void AddBoundsCollider(GameObject instance, float shrink)
        {
            if (instance.GetComponentInChildren<Collider>() != null || !TryGetBounds(instance, out var bounds))
                return;

            var child = new GameObject("Collider_Bounds");
            child.transform.position = bounds.center;
            child.transform.SetParent(instance.transform, true);
            child.AddComponent<BoxCollider>().size = new Vector3(bounds.size.x * shrink, bounds.size.y, bounds.size.z * shrink);
        }

        private static GameObject Primitive(PrimitiveType type, string name, Transform parent, Vector3 localPosition,
            Quaternion localRotation, Vector3 localScale, Material material, bool keepCollider)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localRotation = localRotation;
            go.transform.localScale = localScale;
            go.GetComponent<Renderer>().sharedMaterial = material;

            if (!keepCollider)
                UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());

            return go;
        }

        private static TextMesh CreateLabel(string text, Transform parent, Vector3 localPosition, float characterSize, Color color)
        {
            var go = new GameObject("Chu");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;

            var font = AssetDatabase.LoadAssetAtPath<Font>(FontPath) ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var mesh = go.AddComponent<TextMesh>();
            mesh.font = font;
            mesh.text = text;
            mesh.fontSize = 100;
            mesh.characterSize = characterSize;
            mesh.anchor = TextAnchor.MiddleCenter;
            mesh.alignment = TextAlignment.Center;
            mesh.color = color;
            go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            return mesh;
        }

        // ------------------------------------------------------------------ material

        private static Material GetMaterial(string name, Color color, float smoothness, Color? emission = null)
        {
            if (MaterialCache.TryGetValue(name, out var cached))
                return cached;

            var path = MaterialsFolder + "/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
                AssetDatabase.CreateAsset(material, path);
            }

            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", smoothness);
            if (emission.HasValue)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", emission.Value);
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }

            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            MaterialCache[name] = material;
            return material;
        }

        private static Material GetSmokeMaterial()
        {
            const string path = MaterialsFolder + "/Mat_Khoi_Bep.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                material = new Material(shader) { name = "Mat_Khoi_Bep" };
                AssetDatabase.CreateAsset(material, path);
            }

            material.SetTexture("_BaseMap", AssetDatabase.GetBuiltinExtraResource<Texture2D>("Default-Particle.psd"));
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetOverrideTag("RenderType", "Transparent");
            material.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>Doi material Standard/Legacy (asset FantasyEnvironments) sang URP Lit de khong bi hong.</summary>
        private static void ConvertLegacyMaterialsToUrp(GameObject root)
        {
            var urpLit = Shader.Find("Universal Render Pipeline/Lit");
            var converted = new Dictionary<Material, Material>();

            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer is ParticleSystemRenderer)
                    continue;

                var materials = renderer.sharedMaterials;
                var changed = false;

                for (var i = 0; i < materials.Length; i++)
                {
                    var source = materials[i];
                    if (source == null || !IsLegacyShader(source.shader))
                        continue;

                    if (!converted.TryGetValue(source, out var replacement))
                    {
                        replacement = CreateUrpCopy(source, urpLit);
                        converted[source] = replacement;
                    }

                    materials[i] = replacement;
                    changed = true;
                }

                if (changed)
                    renderer.sharedMaterials = materials;
            }
        }

        private static bool IsLegacyShader(Shader shader)
        {
            if (shader == null)
                return true;

            var name = shader.name;
            return name == "Standard" || name == "Standard (Specular setup)" ||
                   name.StartsWith("Legacy Shaders/", StringComparison.Ordinal) ||
                   name.StartsWith("Nature/", StringComparison.Ordinal) ||
                   name == "Hidden/InternalErrorShader";
        }

        private static Material CreateUrpCopy(Material source, Shader urpLit)
        {
            var sourcePath = AssetDatabase.GetAssetPath(source);
            var guid = string.IsNullOrEmpty(sourcePath) ? "embedded" : AssetDatabase.AssetPathToGUID(sourcePath);
            var safeName = string.Concat(source.name.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
            var path = MaterialsFolder + "/" + safeName + "_" + guid.Substring(0, Mathf.Min(8, guid.Length)) + "_URP.mat";

            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(urpLit) { name = Path.GetFileNameWithoutExtension(path) };
                AssetDatabase.CreateAsset(material, path);
            }

            Texture GetTexture(params string[] names) =>
                names.Where(n => source.HasProperty(n)).Select(n => source.GetTexture(n)).FirstOrDefault(t => t != null);

            var baseMap = GetTexture("_BaseMap", "_MainTex");
            var normal = GetTexture("_BumpMap", "_NormalMap");
            var color = source.HasProperty("_Color") ? source.GetColor("_Color") : Color.white;
            var lower = source.name.ToLowerInvariant();
            var cutout = lower.Contains("leav") || lower.Contains("grass") || lower.Contains("flower") ||
                         lower.Contains("fern") || lower.Contains("plant") ||
                         (source.shader != null && source.shader.name.ToLowerInvariant().Contains("cutout"));

            material.SetTexture("_BaseMap", baseMap);
            material.SetColor("_BaseColor", color);
            material.SetTexture("_BumpMap", normal);
            material.SetFloat("_Smoothness", source.HasProperty("_Glossiness") ? source.GetFloat("_Glossiness") : 0.18f);
            if (normal != null) material.EnableKeyword("_NORMALMAP");

            if (cutout)
            {
                material.SetFloat("_AlphaClip", 1f);
                material.SetFloat("_Cutoff", 0.4f);
                material.SetFloat("_Cull", (float)CullMode.Off);
                material.EnableKeyword("_ALPHATEST_ON");
                material.renderQueue = (int)RenderQueue.AlphaTest;
            }

            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }
    }
}
