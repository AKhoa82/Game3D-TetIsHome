using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Hang ban tren quay.</summary>
public enum StallGoods { None, Flowers, BanhChung, Fruit, Calligraphy, Food }

/// <summary>Tinh trang quay: Open = Tet tron ven, Plain = binh thuong, Damaged = mai rach / cu, Closed = buong manh tre, bo hoang.</summary>
public enum StallState { Open, Plain, Damaged, Closed }

/// <summary>
/// Dung quay hang mai la, cot tre, vach tre dan (giong 3 anh minh hoa ket thuc) bang khoi co ban.
/// Mat truoc (phia quay ban) huong +Z; nguoi ban dung ben trong (z ~ -0.35).
/// Co model Meshy tai Prefabs/Ending/Stalls/QuayLa.prefab (va QuayLa_Hu.prefab cho quay hu) thi dung model do thay the.
/// Texture / material tu tao mot lan o Art/Ending/Stalls.
/// </summary>
public static class EndingStallBuilder
{
    private const string ArtFolder = "Assets/Project/Art/Ending/Stalls";
    public const string MeshyStallPrefab = "Assets/Project/Prefabs/Ending/Stalls/QuayLa.prefab";
    public const string MeshyDamagedStallPrefab = "Assets/Project/Prefabs/Ending/Stalls/QuayLa_Hu.prefab";

    private const string BanhChungPrefab = "Assets/Project/Prefabs/Environment/BanhChung_Finished.prefab";
    private const string PorkPotPrefab = "Assets/Project/Prefabs/Environment/Pot_PorkBelly.prefab";

    // Kich thuoc (m)
    private const float Width = 3.0f;
    private const float HalfW = Width * 0.5f;
    private const float FrontZ = 0.85f;
    private const float BackZ = -0.85f;
    private const float FrontPostH = 2.25f;
    private const float BackPostH = 2.65f;
    private const float CounterH = 0.88f;

    public static Vector3 VendorLocalPosition => new Vector3(0f, 0f, -0.35f);
    public static float FootprintRadius => 1.8f;

    private class Mats
    {
        public Material bamboo, thatch, woven, blind, wood, red, paper, lantern, fruitGreen, fruitYellow, plate, ricecake;
    }

    private static Mats fresh, aged;

    // ------------------------------------------------------------------ dung quay

    public static GameObject Build(Scene scene, string name, StallGoods goods, StallState state, int seed)
    {
        // Model Meshy (neu da co) thay cho quay dung bang khoi
        string meshyPath = state == StallState.Damaged || state == StallState.Closed ? MeshyDamagedStallPrefab : MeshyStallPrefab;
        var meshy = AssetDatabase.LoadAssetAtPath<GameObject>(meshyPath) ?? AssetDatabase.LoadAssetAtPath<GameObject>(MeshyStallPrefab);
        if (meshy != null)
        {
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(meshy, scene);
            inst.name = name;
            if (state == StallState.Open || state == StallState.Plain)
                AddGoods(inst.transform, goods, state, Materials(false), new System.Random(seed));
            return inst;
        }

        bool old = state == StallState.Damaged || state == StallState.Closed;
        var m = Materials(old);
        var rng = new System.Random(seed);

        var root = new GameObject(name);
        SceneManager.MoveGameObjectToScene(root, scene);
        var t = root.transform;

        // Cot tre
        Cyl(t, new Vector3(-HalfW, 0f, FrontZ), new Vector3(-HalfW, FrontPostH, FrontZ), 0.055f, m.bamboo);
        Cyl(t, new Vector3(HalfW, 0f, FrontZ), new Vector3(HalfW, FrontPostH, FrontZ), 0.055f, m.bamboo);
        Cyl(t, new Vector3(-HalfW, 0f, BackZ), new Vector3(-HalfW, BackPostH, BackZ), 0.055f, m.bamboo);
        Cyl(t, new Vector3(HalfW, 0f, BackZ), new Vector3(HalfW, BackPostH, BackZ), 0.055f, m.bamboo);

        // Xa ngang tren
        Cyl(t, new Vector3(-HalfW - 0.1f, FrontPostH - 0.05f, FrontZ), new Vector3(HalfW + 0.1f, FrontPostH - 0.05f, FrontZ), 0.045f, m.bamboo);
        Cyl(t, new Vector3(-HalfW - 0.1f, BackPostH - 0.05f, BackZ), new Vector3(HalfW + 0.1f, BackPostH - 0.05f, BackZ), 0.045f, m.bamboo);
        foreach (float x in new[] { -HalfW, HalfW })
            Cyl(t, new Vector3(x, BackPostH - 0.05f, BackZ - 0.1f), new Vector3(x, FrontPostH - 0.05f, FrontZ + 0.1f), 0.04f, m.bamboo);

        // Vach hai ben: song tre ngang (quay hu: rot mot thanh)
        for (int side = -1; side <= 1; side += 2)
        {
            float x = side * HalfW;
            for (int i = 0; i < 3; i++)
            {
                float y = 1.0f + i * 0.45f;
                if (state == StallState.Damaged && side == 1 && i == 1)
                {
                    // thanh roi xuong dat, nam cheo
                    Cyl(t, new Vector3(x + 0.3f, 0.04f, BackZ + 0.2f), new Vector3(x + 0.1f, 0.04f, FrontZ + 0.3f), 0.03f, m.bamboo);
                    continue;
                }
                Cyl(t, new Vector3(x, y, BackZ), new Vector3(x, y, FrontZ), 0.03f, m.bamboo);
            }
        }

        BuildRoof(t, m, state, rng);

        // Vach sau: tre dan
        Box(t, new Vector3(0f, (CounterH + BackPostH - 0.1f) * 0.5f, BackZ), new Vector3(Width - 0.08f, BackPostH - 0.1f - CounterH, 0.04f), Quaternion.identity, m.woven);

        // Quay ban: than dan may, mat go
        Box(t, new Vector3(0f, CounterH * 0.5f, FrontZ - 0.25f), new Vector3(Width - 0.1f, CounterH, 0.5f), Quaternion.identity, m.woven);
        Box(t, new Vector3(0f, CounterH + 0.025f, FrontZ - 0.25f), new Vector3(Width + 0.05f, 0.05f, 0.62f), Quaternion.identity, m.wood);

        // Quay dong: buong manh tre che kin mat truoc
        if (state == StallState.Closed)
        {
            Box(t, new Vector3(0f, (CounterH + FrontPostH) * 0.5f + 0.05f, FrontZ + 0.04f),
                new Vector3(Width - 0.1f, FrontPostH - CounterH - 0.1f, 0.03f), Quaternion.Euler(4f, 0f, 0f), m.blind);
        }

        if (state == StallState.Open || state == StallState.Plain)
            AddGoods(t, goods, state, m, rng);

        // Den long do treo hai goc truoc (chi Tet tron ven)
        if (state == StallState.Open)
        {
            AddLantern(t, new Vector3(-HalfW + 0.25f, FrontPostH - 0.5f, FrontZ + 0.15f), m);
            AddLantern(t, new Vector3(HalfW - 0.25f, FrontPostH - 0.5f, FrontZ + 0.15f), m);
        }

        // Mot khoi va cham bao ca quay (de do khac khong dat chong len; nguoi ban dat thang vao trong)
        var col = root.AddComponent<BoxCollider>();
        col.center = new Vector3(0f, 1.2f, 0f);
        col.size = new Vector3(Width + 0.3f, 2.4f, FrontZ - BackZ + 0.4f);
        return root;
    }

    private static void BuildRoof(Transform t, Mats m, StallState state, System.Random rng)
    {
        // Mai doc ve phia truoc, chia o de quay hu co cho thung / sup
        var back = new Vector3(0f, BackPostH + 0.02f, BackZ - 0.3f);
        var front = new Vector3(0f, FrontPostH - 0.12f, FrontZ + 0.4f);
        var along = front - back;
        float length = along.magnitude;
        var rot = Quaternion.LookRotation(along.normalized, Vector3.up);

        var roof = new GameObject("Mai la").transform;
        roof.SetParent(t, false);

        const int nx = 7, nz = 5;
        float tileW = (Width + 0.5f) / nx;
        float tileL = length / nz;
        for (int ix = 0; ix < nx; ix++)
        for (int iz = 0; iz < nz; iz++)
        {
            bool hole = state == StallState.Damaged && rng.NextDouble() < 0.22 && iz > 0;
            if (hole)
                continue;
            float sag = state == StallState.Damaged && ix >= 4 && iz >= 2 ? 0.08f * (iz - 1) : 0f;
            var center = back + along * ((iz + 0.5f) / nz) + Vector3.right * (-(Width + 0.5f) * 0.5f + tileW * (ix + 0.5f)) + Vector3.down * sag;
            Box(roof, center + rot * Vector3.up * 0.03f, new Vector3(tileW + 0.01f, 0.07f, tileL + 0.01f), rot, m.thatch);
        }

        // Thanh tre nep mai (giong anh: tre buoc doc mai)
        for (int i = 0; i < 6; i++)
        {
            float x = -HalfW + i * (Width / 5f);
            Cyl(roof, back + Vector3.right * x + rot * Vector3.up * 0.08f, front + Vector3.right * x + rot * Vector3.up * 0.08f, 0.022f, m.bamboo);
        }

        // Tua la ru o mep truoc
        int fringe = state == StallState.Damaged ? 22 : 40;
        for (int i = 0; i < fringe; i++)
        {
            float x = -(Width + 0.5f) * 0.5f + (float)rng.NextDouble() * (Width + 0.5f);
            float len = 0.12f + (float)rng.NextDouble() * (state == StallState.Damaged ? 0.35f : 0.18f);
            var top = front + Vector3.right * x;
            Box(roof, top + Vector3.down * len * 0.5f, new Vector3(0.05f, len, 0.015f),
                Quaternion.Euler(0f, 0f, ((float)rng.NextDouble() - 0.5f) * 20f), m.thatch);
        }
    }

    // ------------------------------------------------------------------ hang hoa

    private static void AddGoods(Transform t, StallGoods goods, StallState state, Mats m, System.Random rng)
    {
        float top = CounterH + 0.05f;
        float z = FrontZ - 0.25f;
        var g = new GameObject("Hang hoa").transform;
        g.SetParent(t, false);
        int count = state == StallState.Open ? 1 : 0; // Plain: it hang hon

        switch (goods)
        {
            case StallGoods.BanhChung:
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BanhChungPrefab);
                int n = 4 + count * 3;
                for (int i = 0; i < n; i++)
                {
                    var pos = new Vector3(-0.9f + (i % 4) * 0.32f, top + (i / 4) * 0.14f, z + (i % 2) * 0.08f);
                    if (prefab != null) Prop(g, prefab, pos, rng, 0.25f);
                    else Box(g, pos + Vector3.up * 0.06f, new Vector3(0.22f, 0.12f, 0.22f), Quaternion.identity, m.fruitGreen);
                }
                Disc(g, new Vector3(0.6f, top + 0.01f, z), 0.45f, m.plate);
                for (int i = 0; i < 5; i++)
                    Sphere(g, new Vector3(0.45f + (i % 3) * 0.14f, top + 0.06f, z - 0.08f + (i / 3) * 0.14f), new Vector3(0.12f, 0.08f, 0.12f), m.ricecake);
                break;
            }
            case StallGoods.Fruit:
            {
                int n = 4 + count * 4;
                for (int i = 0; i < n; i++)
                {
                    float x = -1.1f + (i % 6) * 0.42f;
                    float y = top + 0.17f + (i / 6) * 0.25f;
                    Sphere(g, new Vector3(x, y, z + ((i / 6) == 1 ? -0.1f : 0f)), new Vector3(0.34f, 0.3f, 0.3f), m.fruitGreen);
                }
                for (int i = 0; i < 3 + count * 3; i++)
                    Sphere(g, new Vector3(0.6f + (i % 3) * 0.2f, top + 0.09f + (i / 3) * 0.16f, z - 0.15f), Vector3.one * 0.18f, m.fruitYellow);
                break;
            }
            case StallGoods.Flowers:
            {
                // Canh dao / cuc: bo hoa vang, do tren quay
                for (int i = 0; i < 5 + count * 4; i++)
                {
                    var basePos = new Vector3(-1.1f + (i % 9) * 0.27f, top, z + ((i % 2) == 0 ? 0.05f : -0.1f));
                    Cyl(g, basePos, basePos + Vector3.up * 0.18f, 0.08f, m.woven);
                    Sphere(g, basePos + Vector3.up * 0.26f, new Vector3(0.24f, 0.18f, 0.24f), i % 3 == 0 ? m.red : m.fruitYellow);
                }
                break;
            }
            case StallGoods.Calligraphy:
            {
                // Cau doi do treo vach sau + giay do tren quay
                for (int i = 0; i < 4; i++)
                    Box(g, new Vector3(-1.0f + i * 0.66f, 1.75f, BackZ + 0.04f), new Vector3(0.28f, 0.95f, 0.01f), Quaternion.identity, m.red);
                for (int i = 0; i < 3 + count * 2; i++)
                    Box(g, new Vector3(-0.8f + i * 0.35f, top + 0.005f + i * 0.004f, z),
                        new Vector3(0.3f, 0.008f, 0.42f), Quaternion.Euler(0f, ((float)rng.NextDouble() - 0.5f) * 20f, 0f), i % 2 == 0 ? m.red : m.paper);
                Disc(g, new Vector3(1.0f, top + 0.01f, z), 0.18f, m.plate);
                break;
            }
            case StallGoods.Food:
            {
                var pot = AssetDatabase.LoadAssetAtPath<GameObject>(PorkPotPrefab);
                if (pot != null) Prop(g, pot, new Vector3(-0.8f, top, z), rng, 0f);
                Disc(g, new Vector3(0.0f, top + 0.01f, z), 0.5f, m.plate);
                for (int i = 0; i < 6; i++)
                    Sphere(g, new Vector3(-0.15f + (i % 3) * 0.15f, top + 0.06f, z - 0.08f + (i / 3) * 0.15f), new Vector3(0.13f, 0.09f, 0.13f), m.ricecake);
                Disc(g, new Vector3(0.75f, top + 0.01f, z), 0.4f, m.plate);
                for (int i = 0; i < 4; i++)
                    Sphere(g, new Vector3(0.65f + (i % 2) * 0.18f, top + 0.07f, z - 0.06f + (i / 2) * 0.14f), Vector3.one * 0.14f, m.fruitGreen);
                break;
            }
        }
    }

    private static void AddLantern(Transform t, Vector3 pos, Mats m)
    {
        var lantern = new GameObject("Den long quay").transform;
        lantern.SetParent(t, false);
        lantern.localPosition = pos;
        Cyl(lantern, new Vector3(0f, 0.22f, 0f), new Vector3(0f, 0.5f, 0f), 0.006f, m.wood);
        Sphere(lantern, Vector3.zero, new Vector3(0.3f, 0.36f, 0.3f), m.lantern);
        Cyl(lantern, new Vector3(0f, 0.17f, 0f), new Vector3(0f, 0.22f, 0f), 0.08f, m.wood);
        Cyl(lantern, new Vector3(0f, -0.22f, 0f), new Vector3(0f, -0.17f, 0f), 0.08f, m.wood);
        Box(lantern, new Vector3(0f, -0.33f, 0f), new Vector3(0.03f, 0.18f, 0.03f), Quaternion.identity, m.red);

        var light = new GameObject("Anh den").AddComponent<Light>();
        light.transform.SetParent(lantern, false);
        light.type = LightType.Point;
        light.color = new Color(1f, 0.55f, 0.28f);
        light.range = 3.5f;
        light.intensity = 1.6f;
        light.shadows = LightShadows.None;
    }

    // ------------------------------------------------------------------ khoi co ban

    private static void Cyl(Transform parent, Vector3 a, Vector3 b, float radius, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.name = "Tre";
        go.transform.SetParent(parent, false);
        var dir = b - a;
        go.transform.localPosition = (a + b) * 0.5f;
        go.transform.localRotation = Quaternion.FromToRotation(Vector3.up, dir.normalized);
        go.transform.localScale = new Vector3(radius * 2f, dir.magnitude * 0.5f, radius * 2f);
        go.GetComponent<Renderer>().sharedMaterial = mat;
    }

    private static void Box(Transform parent, Vector3 center, Vector3 size, Quaternion rotation, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.name = "Tam";
        go.transform.SetParent(parent, false);
        go.transform.localPosition = center;
        go.transform.localRotation = rotation;
        go.transform.localScale = size;
        go.GetComponent<Renderer>().sharedMaterial = mat;
    }

    private static void Sphere(Transform parent, Vector3 center, Vector3 size, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.name = "Qua";
        go.transform.SetParent(parent, false);
        go.transform.localPosition = center;
        go.transform.localScale = size;
        go.GetComponent<Renderer>().sharedMaterial = mat;
    }

    private static void Disc(Transform parent, Vector3 center, float diameter, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.name = "Dia";
        go.transform.SetParent(parent, false);
        go.transform.localPosition = center;
        go.transform.localScale = new Vector3(diameter, 0.01f, diameter);
        go.GetComponent<Renderer>().sharedMaterial = mat;
    }

    private static void Prop(Transform parent, GameObject prefab, Vector3 pos, System.Random rng, float randomYaw)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent.gameObject.scene);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = Quaternion.Euler(0f, ((float)rng.NextDouble() - 0.5f) * 360f * randomYaw, 0f);
        foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true))
            if (mb != null && mb.GetType().Assembly.GetName().Name == "Assembly-CSharp")
                Object.DestroyImmediate(mb);
        foreach (var c in go.GetComponentsInChildren<Collider>(true))
            Object.DestroyImmediate(c);
        // Day cham mat quay
        var renderers = go.GetComponentsInChildren<Renderer>();
        if (renderers.Length > 0)
        {
            var b = renderers[0].bounds;
            foreach (var r in renderers) b.Encapsulate(r.bounds);
            float worldTop = parent.TransformPoint(pos).y;
            go.transform.position += Vector3.up * (worldTop - b.min.y);
        }
    }

    // ------------------------------------------------------------------ texture / material (tao mot lan)

    private static Mats Materials(bool old)
    {
        if (old && aged != null && aged.bamboo != null) return aged;
        if (!old && fresh != null && fresh.bamboo != null) return fresh;

        Directory.CreateDirectory(ArtFolder);
        string suffix = old ? "_Cu" : "";
        float tone = old ? 0.62f : 1f;   // quay cu: toi, xam hon
        float sat = old ? 0.55f : 1f;

        var m = new Mats
        {
            bamboo = Lit("Tre" + suffix, Tex("Tre" + suffix, 64, 256, (x, y) => BambooPixel(x, y), tone, sat), 0.25f),
            thatch = Lit("MaiLa" + suffix, Tex("MaiLa" + suffix, 256, 256, ThatchPixel, tone, sat), 0.05f),
            woven = Lit("TreDan" + suffix, Tex("TreDan" + suffix, 256, 256, WovenPixel, tone, sat), 0.1f),
            blind = Lit("ManhTre" + suffix, Tex("ManhTre" + suffix, 128, 256, BlindPixel, tone, sat), 0.1f),
            wood = Lit("Go" + suffix, Tex("Go" + suffix, 256, 64, WoodPixel, tone, sat), 0.2f),
            red = Solid("GiayDo" + suffix, Desat(new Color(0.75f, 0.08f, 0.06f), tone, sat)),
            paper = Solid("GiayVang" + suffix, Desat(new Color(0.95f, 0.85f, 0.55f), tone, sat)),
            lantern = Emissive("DenLong", new Color(0.9f, 0.15f, 0.05f), new Color(1f, 0.35f, 0.1f) * 2.2f),
            fruitGreen = Solid("DuaHau" + suffix, Desat(new Color(0.16f, 0.42f, 0.14f), tone, sat)),
            fruitYellow = Solid("BuoiCuc" + suffix, Desat(new Color(0.95f, 0.75f, 0.15f), tone, sat)),
            plate = Solid("Dia", new Color(0.82f, 0.78f, 0.7f)),
            ricecake = Solid("BanhTrang", new Color(0.95f, 0.93f, 0.88f)),
        };
        AssetDatabase.SaveAssets();
        if (old) aged = m; else fresh = m;
        return m;
    }

    private static Color Desat(Color c, float tone, float sat)
    {
        float g = c.grayscale;
        var d = Color.Lerp(new Color(g, g, g), c, sat) * tone;
        d.a = 1f;
        return d;
    }

    private delegate Color PixelFn(int x, int y);

    private static Texture2D Tex(string name, int w, int h, PixelFn fn, float tone, float sat)
    {
        string path = ArtFolder + "/" + name + ".png";
        var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (existing != null)
            return existing;

        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
            tex.SetPixel(x, y, Desat(fn(x, y), tone, sat));
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path);
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    private static Material Lit(string name, Texture2D tex, float smoothness)
    {
        string path = ArtFolder + "/" + name + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null)
            return mat;
        mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
        mat.SetTexture("_BaseMap", tex);
        mat.SetColor("_BaseColor", UnityEngine.Color.white);
        mat.SetFloat("_Smoothness", smoothness);
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }

    private static Material Solid(string name, Color color)
    {
        string path = ArtFolder + "/" + name + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null)
            return mat;
        mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
        mat.SetColor("_BaseColor", color);
        mat.SetFloat("_Smoothness", 0.2f);
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }

    private static Material Emissive(string name, Color color, Color emission)
    {
        string path = ArtFolder + "/" + name + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null)
            return mat;
        mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
        mat.SetColor("_BaseColor", color);
        mat.EnableKeyword("_EMISSION");
        mat.SetColor("_EmissionColor", emission);
        mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }

    // Hoa van don gian, co nhieu de khong bi phang
    private static float Noise(int x, int y, int seed) => Mathf.PerlinNoise(x * 0.071f + seed * 13.1f, y * 0.053f + seed * 7.7f);
    private static float Hash(int x, int seed) => Mathf.Repeat(Mathf.Sin(x * 12.9898f + seed * 78.233f) * 43758.5453f, 1f);

    private static Color BambooPixel(int x, int y)
    {
        var baseC = new Color(0.80f, 0.66f, 0.40f);
        float stripe = 0.9f + 0.1f * Mathf.Sin(x * 0.6f);
        float node = Mathf.Abs((y % 64) - 32) > 29 ? 0.65f : 1f;     // dot tre
        float n = 0.88f + 0.12f * Noise(x, y, 1);
        return baseC * stripe * node * n;
    }

    private static Color ThatchPixel(int x, int y)
    {
        // Soi la / rom chay doc, mau vang nau xen nau dam
        float strand = Hash(x / 3, 2);
        float n = Noise(x * 4, y, 3);
        var light = new Color(0.78f, 0.64f, 0.40f);
        var dark = new Color(0.45f, 0.33f, 0.18f);
        var c = Color32Lerp(dark, light, 0.35f + 0.65f * strand * (0.7f + 0.3f * n));
        float gap = (x % 3 == 0) ? 0.8f : 1f;
        float band = (y % 48) < 3 ? 0.7f : 1f;                        // day buoc
        return c * gap * band;
    }

    private static Color WovenPixel(int x, int y)
    {
        // Tre dan: o ke so le ngang / doc
        const int cell = 24;
        int cx = x / cell, cy = y / cell;
        bool horizontal = ((cx + cy) & 1) == 0;
        float t = horizontal ? (y % cell) / (float)cell : (x % cell) / (float)cell;
        float shade = 0.75f + 0.25f * Mathf.Sin(t * Mathf.PI);
        float edge = (horizontal ? x % cell : y % cell) < 2 ? 0.7f : 1f;
        var c = new Color(0.74f, 0.60f, 0.38f) * (0.9f + 0.1f * Noise(x, y, 4));
        return c * shade * edge;
    }

    private static Color BlindPixel(int x, int y)
    {
        // Manh tre: nan ngang, day buoc doc
        float slat = 0.8f + 0.2f * Mathf.Sin((y % 10) / 10f * Mathf.PI);
        float gap = (y % 10) == 0 ? 0.5f : 1f;
        float tie = Mathf.Abs((x % 64) - 32) < 2 ? 0.6f : 1f;
        return new Color(0.70f, 0.56f, 0.34f) * slat * gap * tie * (0.9f + 0.1f * Noise(x, y, 5));
    }

    private static Color WoodPixel(int x, int y)
    {
        float grain = 0.85f + 0.15f * Mathf.Sin(y * 0.35f + Noise(x, y, 6) * 6f);
        return new Color(0.48f, 0.32f, 0.18f) * grain;
    }

    private static Color Color32Lerp(Color a, Color b, float t) => UnityEngine.Color.Lerp(a, b, Mathf.Clamp01(t));
}
