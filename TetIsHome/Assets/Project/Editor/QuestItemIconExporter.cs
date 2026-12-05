
using UnityEngine;
using UnityEditor;
using System.IO;

public static class QuestItemIconExporter
{
    private const string SourceFolder =
        "Assets/Project/Prefabs/QuestItems";

    internal const string OutputFolder =
        "Assets/Project/ItemIcons";

    private const int IconSize = 512;
    private const int PreviewLayer = 31;

    // Vat pham chiem 85% khung anh
    private const float FillRatio = 0.85f;

    [MenuItem("Tools/TetIsHome/Export Quest Item Icons")]
    public static void ExportIcons()
    {
        Directory.CreateDirectory(OutputFolder);

        string[] guids = AssetDatabase.FindAssets(
            "t:Prefab", new[] { SourceFolder });

        int exported = 0;

        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);

            GameObject prefab =
                AssetDatabase.LoadAssetAtPath<GameObject>(path);

            if (prefab != null && ExportPrefabIcon(prefab))
                exported++;
        }

        AssetDatabase.Refresh();

        Debug.Log("Da xuat " + exported + " icon!");
    }

    /// <summary>
    /// Chup icon cho prefab, luu PNG vao OutputFolder (ten file = fileName hoac ten prefab)
    /// va import thanh Sprite. ItemIconTools dung lai ham nay cho prefab ngoai thu muc QuestItems.
    /// </summary>
    internal static bool ExportPrefabIcon(GameObject prefab, string fileName = null)
    {
        GameObject instance = null;
        GameObject cameraGO = null;
        GameObject lightA = null;
        GameObject lightB = null;

        Camera cam = null;
        RenderTexture rt = null;
        Texture2D image = null;

        RenderTexture previous = RenderTexture.active;

        try
        {
            instance = PrefabUtility.InstantiatePrefab(prefab)
                as GameObject;

            if (instance == null)
                return false;

            instance.hideFlags = HideFlags.HideAndDontSave;

            SetLayerRecursively(instance, PreviewLayer);

            Renderer[] renderers =
                instance.GetComponentsInChildren<Renderer>();

            Bounds bounds = new Bounds();
            bool hasBounds = false;

            foreach (Renderer renderer in renderers)
            {
                if (!renderer.enabled)
                    continue;

                if (!(renderer is MeshRenderer) &&
                    !(renderer is SkinnedMeshRenderer))
                    continue;

                if (!hasBounds)
                {
                    bounds = renderer.bounds;
                    hasBounds = true;
                }
                else
                {
                    bounds.Encapsulate(renderer.bounds);
                }
            }

            if (!hasBounds)
            {
                Debug.LogWarning(
                    "Khong co mesh hien thi: " + prefab.name);

                return false;
            }

            cameraGO = new GameObject("IconCamera");
            cameraGO.hideFlags = HideFlags.HideAndDontSave;

            cam = cameraGO.AddComponent<Camera>();

            cam.enabled = false;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.clear;
            cam.orthographic = true;
            cam.aspect = 1f;
            cam.cullingMask = 1 << PreviewLayer;
            cam.allowHDR = false;
            cam.allowMSAA = false;

            lightA = CreateLight(
                "IconLightA",
                new Vector3(35f, -35f, 0f),
                1.5f);

            lightB = CreateLight(
                "IconLightB",
                new Vector3(340f, 218f, 177f),
                0.9f);

            rt = new RenderTexture(
                IconSize, IconSize, 24,
                RenderTextureFormat.ARGB32);

            rt.antiAliasing = 1;
            rt.Create();

            cam.targetTexture = rt;

            image = new Texture2D(
                IconSize, IconSize,
                TextureFormat.RGBA32, false);

            Vector3[] angles =
            {
                new Vector3(35f, -45f, 0f),
                new Vector3(10f, 45f, 0f),
                new Vector3(0f, 90f, 0f),
                new Vector3(60f, 0f, 0f)
            };

            RectInt visibleRect = new RectInt();

            bool found = false;

            foreach (Vector3 angle in angles)
            {
                PositionCamera(cam, bounds, angle);

                RenderImage(cam, rt, image);

                if (FindVisibleRect(image, out visibleRect))
                {
                    found = true;
                    break;
                }
            }

            if (!found)
            {
                Debug.LogWarning(
                    "Icon khong co pixel hien thi: "
                    + prefab.name);

                return false;
            }

            // Can giua va phong to vat pham
            FitVisibleImage(cam, visibleRect);

            RenderImage(cam, rt, image);

            if (!FindVisibleRect(image, out visibleRect))
            {
                Debug.LogWarning(
                    "Icon trong sau khi zoom: " + prefab.name);

                return false;
            }

            string outputPath =
                OutputFolder + "/" + (string.IsNullOrEmpty(fileName) ? prefab.name : fileName) + ".png";

            File.WriteAllBytes(
                outputPath, image.EncodeToPNG());

            AssetDatabase.ImportAsset(
                outputPath, ImportAssetOptions.ForceUpdate);

            TextureImporter importer =
                AssetImporter.GetAtPath(outputPath)
                as TextureImporter;

            if (importer != null)
            {
                importer.textureType =
                    TextureImporterType.Sprite;

                importer.spriteImportMode =
                    SpriteImportMode.Single;

                importer.alphaSource =
                    TextureImporterAlphaSource.FromInput;

                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.filterMode = FilterMode.Bilinear;

                importer.textureCompression =
                    TextureImporterCompression.Uncompressed;

                importer.SaveAndReimport();
            }

            Debug.Log("Da xuat icon: " + prefab.name);

            return true;
        }
        catch (System.Exception e)
        {
            Debug.LogException(e);
            return false;
        }
        finally
        {
            // Ngat camera khoi RenderTexture truoc khi huy
            if (cam != null)
                cam.targetTexture = null;

            RenderTexture.active = previous;

            if (rt != null)
            {
                rt.Release();
                Object.DestroyImmediate(rt);
            }

            if (image != null)
                Object.DestroyImmediate(image);

            if (cameraGO != null)
                Object.DestroyImmediate(cameraGO);

            if (lightA != null)
                Object.DestroyImmediate(lightA);

            if (lightB != null)
                Object.DestroyImmediate(lightB);

            if (instance != null)
                Object.DestroyImmediate(instance);
        }
    }

    private static void PositionCamera(
        Camera cam, Bounds bounds, Vector3 angle)
    {
        float radius = Mathf.Max(
            bounds.extents.magnitude, 0.001f);

        cam.transform.rotation = Quaternion.Euler(angle);

        cam.transform.position =
            bounds.center -
            cam.transform.forward * radius * 4f;

        cam.orthographicSize = radius * 1.2f;

        cam.nearClipPlane = 0.001f;
        cam.farClipPlane = radius * 10f + 1f;
    }

    private static void RenderImage(
        Camera cam, RenderTexture rt, Texture2D image)
    {
        RenderTexture old = RenderTexture.active;

        try
        {
            cam.Render();

            RenderTexture.active = rt;

            image.ReadPixels(
                new Rect(0, 0, IconSize, IconSize),
                0, 0);

            image.Apply();
        }
        finally
        {
            RenderTexture.active = old;
        }
    }

    private static bool FindVisibleRect(
        Texture2D image, out RectInt rect)
    {
        Color32[] pixels = image.GetPixels32();

        int minX = image.width;
        int minY = image.height;
        int maxX = -1;
        int maxY = -1;

        for (int y = 0; y < image.height; y++)
        {
            for (int x = 0; x < image.width; x++)
            {
                Color32 pixel = pixels[y * image.width + x];

                if (pixel.a <= 8)
                    continue;

                minX = Mathf.Min(minX, x);
                minY = Mathf.Min(minY, y);
                maxX = Mathf.Max(maxX, x);
                maxY = Mathf.Max(maxY, y);
            }
        }

        if (maxX < minX || maxY < minY)
        {
            rect = new RectInt();
            return false;
        }

        rect = new RectInt(
            minX, minY,
            maxX - minX + 1,
            maxY - minY + 1);

        return true;
    }

    private static void FitVisibleImage(
        Camera cam, RectInt rect)
    {
        float oldSize = cam.orthographicSize;

        float centerX =
            (rect.x + rect.width * 0.5f) / IconSize;

        float centerY =
            (rect.y + rect.height * 0.5f) / IconSize;

        Vector3 offset =
            cam.transform.right *
            ((centerX - 0.5f) * oldSize * 2f)
            +
            cam.transform.up *
            ((centerY - 0.5f) * oldSize * 2f);

        cam.transform.position += offset;

        float visibleRatio =
            Mathf.Max(rect.width, rect.height)
            / (float)IconSize;

        cam.orthographicSize = Mathf.Max(
            oldSize * visibleRatio / FillRatio,
            0.00001f);
    }

    private static GameObject CreateLight(
        string name, Vector3 angle, float intensity)
    {
        GameObject obj = new GameObject(name);
        obj.hideFlags = HideFlags.HideAndDontSave;

        Light light = obj.AddComponent<Light>();

        light.type = LightType.Directional;
        light.intensity = intensity;
        light.color = Color.white;
        light.cullingMask = 1 << PreviewLayer;
        light.shadows = LightShadows.None;

        obj.transform.rotation = Quaternion.Euler(angle);

        return obj;
    }

    private static void SetLayerRecursively(
        GameObject obj, int layer)
    {
        obj.layer = layer;

        foreach (Transform child in obj.transform)
        {
            SetLayerRecursively(child.gameObject, layer);
        }
    }
}
