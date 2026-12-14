using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class FlowerMarketSetup
{
    const string ScenePath = "Assets/Project/Scenes/04_Market/MapCho.unity";
    const string Output = "../SceneLayoutReview/FlowerMarket_20261214";
    const string Items = "Assets/Project/Resources/Items/";
    const string ShopPath = "Assets/Project/Resources/Shops/Shop_Flower.asset";

    [MenuItem("Tools/TetIsHome/Quests/Configure Flower Market Choices")]
    public static void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play Mode first.");
        var active = SceneManager.GetActiveScene();
        if (active.isDirty) throw new InvalidOperationException("Save the open scene before configuring flower choices.");
        Directory.CreateDirectory(Output);
        if (!File.Exists(Path.Combine(Output, "MapCho.before-setup.unity")))
            File.Copy(ScenePath, Path.Combine(Output, "MapCho.before-setup.unity"));
        var standard = AssetDatabase.LoadAssetAtPath<ItemData>(Items + "Item_CanhDao.asset");
        var premium = AssetDatabase.LoadAssetAtPath<ItemData>(Items + "Item_CanhDao_Dep.asset");
        if (premium == null)
        {
            premium = UnityEngine.Object.Instantiate(standard);
            premium.name = "Item_CanhDao_Dep";
            AssetDatabase.CreateAsset(premium, Items + "Item_CanhDao_Dep.asset");
        }
        standard.displayName = "Cành đào thường";
        standard.description = "Cành đào có ít hoa và nụ, giá cả phải chăng, phù hợp để chưng Tết.";
        standard.price = 15;
        premium.id = QuestManager.PremiumPeachItemId;
        premium.displayName = "Cành đào đẹp";
        premium.description = "Cành đào có nhiều hoa và nụ, dáng đẹp, tượng trưng cho may mắn và sung túc.";
        premium.price = 25;
        standard.icon = RenderBranchIcon(false);
        premium.icon = RenderBranchIcon(true);
        foreach (var item in new[] { standard, premium }) { EditorUtility.SetDirty(item); AssetDatabase.SaveAssetIfDirty(item); }
        var shop = AssetDatabase.LoadAssetAtPath<ShopData>(ShopPath);
        shop.greeting = "Cành đào thường 15 xu (+5 Niềm Tin); cành đào đẹp 25 xu (+10 Niềm Tin). Cháu chọn hoa chưng Tết nhé!";
        shop.items = new List<ShopItem>
        {
            new ShopItem { item = standard, buyPrice = 15, canSell = false, sellPrice = 0 },
            new ShopItem { item = premium, buyPrice = 25, canSell = false, sellPrice = 0 }
        };
        EditorUtility.SetDirty(shop); AssetDatabase.SaveAssetIfDirty(shop);
        var quest = AssetDatabase.LoadAssetAtPath<QuestData>("Assets/Project/Resources/Quests/Quest_03_ChoHoa.asset");
        quest.description = "Đến chợ Tết, hỏi Cô bán hoa rồi mua một cành đào thường hoặc cành đào đẹp về chưng cùng bà.";
        var final = quest.objectives[quest.objectives.Count - 1];
        final.type = ObjectiveType.Custom; final.targetId = QuestManager.FlowerPurchaseTarget; final.amount = 1;
        final.description = "Mua cành đào thường (15 xu, +5 Niềm Tin) hoặc cành đào đẹp (25 xu, +10 Niềm Tin)";
        final.consumeItems = false;
        EditorUtility.SetDirty(quest); AssetDatabase.SaveAssetIfDirty(quest);

        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var npc = All<NPCController>(scene).Single(n => n.NpcId == "nguoi_ban_hoa");
        var bridge = npc.GetComponent<ShopDialogueBridge>();
        if (bridge == null) bridge = Undo.AddComponent<ShopDialogueBridge>(npc.gameObject);
        var stall = All<ShopNPC>(scene).Single(n => n.Shop == shop);
        var bridgeData = new SerializedObject(bridge);
        bridgeData.FindProperty("shopNPC").objectReferenceValue = stall;
        bridgeData.FindProperty("shopChoiceIndex").intValue = 0;
        bridgeData.ApplyModifiedPropertiesWithoutUndo();
        PrefabUtility.RecordPrefabInstancePropertyModifications(bridge);
        var data = new SerializedObject(npc);
        var dialogues = data.FindProperty("dialogues");
        for (int i = 0; i < dialogues.arraySize; i++)
        {
            var dialogue = dialogues.GetArrayElementAtIndex(i);
            string id = dialogue.FindPropertyRelative("questId").stringValue;
            if (id != "cho_hoa" && !string.IsNullOrEmpty(id)) continue;
            bool completed = dialogue.FindPropertyRelative("condition").enumValueIndex == (int)NpcQuestCondition.Completed;
            SetLines(dialogue.FindPropertyRelative("lines"), completed
                ? "Cành đào cháu chọn đã nở chưa? Cô vẫn có cả hai loại để cháu mua thêm chưng Tết nhé!"
                : "Đào Nhật Tân mới về đây cháu ơi! Cháu muốn chọn cành nào mang về chưng cùng bà?",
                "Cành thường 15 xu, ít hoa nụ mà vừa túi tiền. Cành đẹp 25 xu, nhiều hoa và nụ, dáng đầy đặn, mang lộc đầu năm.");
            var choices = dialogue.FindPropertyRelative("choices");
            choices.arraySize = 2;
            for (int c = 0; c < 2; c++)
            {
                var choice = choices.GetArrayElementAtIndex(c);
                choice.FindPropertyRelative("text").stringValue = c == 0 ? "Cho cháu xem hai loại cành đào ạ." : "Cháu xem một chút rồi quay lại ạ.";
                choice.FindPropertyRelative("trustDelta").intValue = 0;
                foreach (string name in new[] { "eventId", "itemId", "trustKey", "trustReason" })
                    choice.FindPropertyRelative(name).stringValue = "";
                choice.FindPropertyRelative("reply").ClearArray();
            }
            var gifts = dialogue.FindPropertyRelative("giveItems");
            for (int g = gifts.arraySize - 1; g >= 0; g--)
                if (gifts.GetArrayElementAtIndex(g).FindPropertyRelative("itemId").stringValue == QuestManager.StandardPeachItemId ||
                    gifts.GetArrayElementAtIndex(g).FindPropertyRelative("itemId").stringValue == QuestManager.PremiumPeachItemId)
                    gifts.DeleteArrayElementAtIndex(g);
        }
        SetLines(data.FindProperty("defaultLines"), "Cô có cành đào thường 15 xu và cành đào đẹp 25 xu. Cháu cứ chọn cành hợp ý nhé!");
        var calls = data.FindProperty("onTalkFinished.m_PersistentCalls.m_Calls");
        var bridgeCall = Enumerable.Range(0, calls.arraySize).Select(calls.GetArrayElementAtIndex)
            .FirstOrDefault(c => c.FindPropertyRelative("m_MethodName").stringValue == "OnDialogueFinished");
        if (bridgeCall == null) { calls.InsertArrayElementAtIndex(calls.arraySize); bridgeCall = calls.GetArrayElementAtIndex(calls.arraySize - 1); }
        bridgeCall.FindPropertyRelative("m_Target").objectReferenceValue = bridge;
        bridgeCall.FindPropertyRelative("m_TargetAssemblyTypeName").stringValue = "ShopDialogueBridge, Assembly-CSharp";
        bridgeCall.FindPropertyRelative("m_MethodName").stringValue = "OnDialogueFinished";
        bridgeCall.FindPropertyRelative("m_Mode").intValue = 0; // Dynamic int, not a static argument.
        bridgeCall.FindPropertyRelative("m_CallState").intValue = 2; // Runtime Only.
        data.ApplyModifiedPropertiesWithoutUndo();
        PrefabUtility.RecordPrefabInstancePropertyModifications(npc);
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new IOException("MapCho could not be saved.");
        Validate();
    }

    static void SetLines(SerializedProperty lines, params string[] texts)
    {
        lines.arraySize = texts.Length;
        for (int i = 0; i < texts.Length; i++)
        {
            var line = lines.GetArrayElementAtIndex(i);
            line.FindPropertyRelative("speaker").stringValue = "Cô bán hoa";
            line.FindPropertyRelative("text").stringValue = texts[i];
            line.FindPropertyRelative("duration").floatValue = 4;
        }
    }

    public static void Validate()
    {
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var shop = AssetDatabase.LoadAssetAtPath<ShopData>(ShopPath);
        if (shop.items.Count != 2 || shop.items[0].item.id != QuestManager.StandardPeachItemId ||
            shop.items[1].item.id != QuestManager.PremiumPeachItemId || shop.items[0].buyPrice != 15 || shop.items[1].buyPrice != 25 ||
            shop.items.Any(s => s.item.icon == null)) throw new InvalidOperationException("Flower shop data/icon validation failed.");
        var npc = All<NPCController>(scene).Single(n => n.NpcId == "nguoi_ban_hoa");
        var bridge = npc.GetComponent<ShopDialogueBridge>();
        if (bridge == null || new SerializedObject(bridge).FindProperty("shopNPC").objectReferenceValue == null)
            throw new InvalidOperationException("Flower shop bridge reference is missing.");
        var ui = All<ShopUI>(scene).Single();
        foreach (var field in typeof(ShopUI).GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic))
            if (field.IsDefined(typeof(SerializeField), true) && typeof(UnityEngine.Object).IsAssignableFrom(field.FieldType) &&
                (UnityEngine.Object)field.GetValue(ui) == null) throw new InvalidOperationException("Shop UI missing reference: " + field.Name);
        var notes = new List<string> { "MapCho saved/reopened. Two products, prices 15/25, separate icons, vendor bridge and all serialized ShopUI references valid." };
        foreach (string name in new[] { "detailNameText", "detailDescriptionText", "greetingText", "messageText" })
        {
            var text = (TMPro.TMP_Text)typeof(ShopUI).GetField(name, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(ui);
            notes.Add(name + " rect=" + text.rectTransform.rect + " font=" + text.fontSize + " autoSize=" + text.enableAutoSizing + " overflow=" + text.overflowMode);
        }
        foreach (var zone in All<QuestZone>(scene)) notes.Add("Quest zone " + zone.ZoneId + " position=" + zone.transform.position);
        File.WriteAllLines(Path.Combine(Output, "validation.txt"), notes);
        Debug.Log("FLOWER MARKET SETUP AND REFERENCES VERIFIED");
    }

    public static void Inspect()
    {
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var report = new List<string>();
        foreach (var npc in All<NPCController>(scene).Where(n => n.NpcId == "nguoi_ban_hoa"))
        {
            report.Add("NPC " + npc.name + " at " + npc.transform.position + "\n" + EditorJsonUtility.ToJson(npc, true));
            foreach (var bridge in npc.GetComponents<ShopDialogueBridge>()) report.Add("BRIDGE " + EditorJsonUtility.ToJson(bridge, true));
        }
        foreach (var shop in All<ShopNPC>(scene).Where(n => n.Shop != null && n.Shop.shopId == "flower_shop"))
            report.Add("SHOP " + shop.name + " at " + shop.transform.position + "\n" + EditorJsonUtility.ToJson(shop, true));
        foreach (var zone in All<QuestZone>(scene)) report.Add("ZONE " + EditorJsonUtility.ToJson(zone, true));
        foreach (var ui in All<ShopUI>(scene)) report.Add("UI " + EditorJsonUtility.ToJson(ui, true));
        foreach (var ui in All<ShopUI>(scene))
            foreach (var field in typeof(ShopUI).GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic))
                if (typeof(UnityEngine.Object).IsAssignableFrom(field.FieldType))
                    report.Add("UI REF " + field.Name + "=" + ((UnityEngine.Object)field.GetValue(ui) != null));
        foreach (var npc in All<NPCController>(scene).Where(n => n.NpcId == "nguoi_ban_hoa"))
        {
            var bridge = npc.GetComponent<ShopDialogueBridge>();
            report.Add("BRIDGE REF valid=" + (new SerializedObject(bridge).FindProperty("shopNPC").objectReferenceValue != null));
        }
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Project/Prefabs/QuestItems/Pickup_CanhLoc.prefab");
        foreach (var mesh in prefab.GetComponentsInChildren<MeshFilter>(true))
            report.Add("BRANCH MESH " + mesh.name + " bounds=" + mesh.sharedMesh.bounds + " local=" + mesh.transform.localEulerAngles);
        Directory.CreateDirectory(Output);
        File.WriteAllLines(Path.Combine(Output, "inspection.txt"), report);
        Debug.Log("FLOWER MARKET INSPECTION COMPLETE");
    }

    static IEnumerable<T> All<T>(Scene scene) where T : Component =>
        scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<T>(true));

    static Sprite RenderBranchIcon(bool premium)
    {
        string path = "Assets/Project/ItemIcons/" + (premium ? "Item_CanhDao_Dep.png" : "Item_CanhDao_Thuong.png");
        var source = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Project/Prefabs/QuestItems/Pickup_CanhLoc.prefab");
        var preview = new PreviewRenderUtility();
        var previewMaterials = new List<Material>();
        Texture2D image = null;
        var previous = RenderTexture.active;
        try
        {
            var holder = new GameObject("Flower icon preview");
            preview.AddSingleGO(holder);
            var main = UnityEngine.Object.Instantiate(source, holder.transform);
            main.transform.localPosition = Vector3.zero;
            main.transform.localRotation = Quaternion.identity;
            foreach (var script in main.GetComponentsInChildren<MonoBehaviour>(true)) UnityEngine.Object.DestroyImmediate(script);
            var renderers = main.GetComponentsInChildren<Renderer>(true);
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            if (premium)
            {
                // Only the preview is fuller: reuse the existing Vietnamese Tet branch mesh,
                // root three overlapping sprays at a shared stem. Never change the source prefab/model.
                Vector3 stem = MeasureStem(main, Quaternion.Euler(35, -45, 0));
                foreach (float angle in new[] { -13f, 13f })
                {
                    var copy = UnityEngine.Object.Instantiate(main, holder.transform);
                    var rotation = Quaternion.Euler(0, angle * .6f, angle);
                    copy.transform.localScale *= .88f;
                    copy.transform.localRotation = rotation;
                    copy.transform.position = stem + rotation * (main.transform.position - stem) * .88f;
                }
                foreach (var renderer in holder.GetComponentsInChildren<Renderer>(true)) bounds.Encapsulate(renderer.bounds);
            }
            // Neutral matte studio rendering avoids metallic glints from imported model shaders.
            // These materials exist only in the preview; the original model/material assets are untouched.
            foreach (var renderer in holder.GetComponentsInChildren<Renderer>(true))
            {
                renderer.sharedMaterials = renderer.sharedMaterials.Select(original =>
                {
                    var material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                    var texture = original.HasProperty("_BaseMap") ? original.GetTexture("_BaseMap") : original.mainTexture;
                    material.SetTexture("_BaseMap", texture);
                    material.SetColor("_BaseColor", Color.white);
                    material.SetFloat("_Metallic", 0); material.SetFloat("_Smoothness", 0);
                    previewMaterials.Add(material); return material;
                }).ToArray();
            }
            var camera = preview.camera;
            var rotationView = Quaternion.Euler(35, -45, 0);
            camera.transform.SetPositionAndRotation(bounds.center - rotationView * Vector3.forward * 5, rotationView);
            camera.orthographic = true;
            camera.orthographicSize = bounds.size.magnitude;
            camera.nearClipPlane = .01f; camera.farClipPlane = 30; camera.allowHDR = false;
            preview.lights[0].transform.rotation = Quaternion.Euler(35, -35, 0); preview.lights[0].intensity = 2.3f;
            preview.lights[1].transform.rotation = Quaternion.Euler(340, 218, 177); preview.lights[1].intensity = 1.4f;
            preview.ambientColor = new Color(.65f, .65f, .65f, 1);
            image = new Texture2D(512, 512, TextureFormat.RGBA32, false);
            for (int pass = 0; pass < 4; pass++)
            {
                var position = camera.transform.position; var rotation = camera.transform.rotation; float size = camera.orthographicSize;
                preview.BeginPreview(new Rect(0, 0, 512, 512), GUIStyle.none);
                camera.transform.SetPositionAndRotation(position, rotation); camera.orthographic = true;
                camera.orthographicSize = size; camera.aspect = 1;
                camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = Color.clear;
                var target = camera.targetTexture; preview.Render(true, false);
                RenderTexture.active = target; image.ReadPixels(new Rect(0, 0, 512, 512), 0, 0); image.Apply();
                camera.targetTexture = target; preview.EndPreview();
                var pixels = image.GetPixels32(); int minX = 512, minY = 512, maxX = -1, maxY = -1;
                for (int y = 0; y < 512; y++) for (int x = 0; x < 512; x++) if (pixels[y * 512 + x].a > 8)
                { minX = Mathf.Min(minX, x); minY = Mathf.Min(minY, y); maxX = Mathf.Max(maxX, x); maxY = Mathf.Max(maxY, y); }
                if (maxX < 0) throw new InvalidOperationException("Empty branch icon.");
                if (pass == 3) break;
                float units = camera.orthographicSize * 2 / 512;
                camera.transform.position += camera.transform.right * (((minX + maxX + 1) * .5f - 256) * units) +
                    camera.transform.up * (((minY + maxY + 1) * .5f - 256) * units);
                if (minX < 3 || minY < 3 || maxX > 508 || maxY > 508) camera.orthographicSize *= 1.4f;
                else camera.orthographicSize *= Mathf.Max(maxY - minY + 1, maxX - minX + 1) / (512f * .86f);
            }
            File.WriteAllBytes(path, image.EncodeToPNG());
        }
        finally
        {
            RenderTexture.active = previous;
            if (image != null) UnityEngine.Object.DestroyImmediate(image);
            preview.Cleanup();
            foreach (var material in previewMaterials) UnityEngine.Object.DestroyImmediate(material);
        }
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        var settings = new TextureImporterSettings(); importer.ReadTextureSettings(settings);
        settings.spriteMeshType = SpriteMeshType.FullRect; importer.SetTextureSettings(settings);
        importer.maxTextureSize = 512; importer.mipmapEnabled = false; importer.alphaIsTransparency = true;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    static Vector3 MeasureStem(GameObject branch, Quaternion view)
    {
        // The existing branch's cut stem is at the lower-left extreme in this view.
        // Measure it from actual vertices so the fuller variant shares one cut end.
        var points = new List<Vector3>();
        foreach (var filter in branch.GetComponentsInChildren<MeshFilter>(true))
        {
            using (var data = Mesh.AcquireReadOnlyMeshData(filter.sharedMesh))
            using (var vertices = new Unity.Collections.NativeArray<Vector3>(data[0].vertexCount, Unity.Collections.Allocator.Temp))
            {
                data[0].GetVertices(vertices);
                for (int i = 0; i < vertices.Length; i++) points.Add(filter.transform.TransformPoint(vertices[i]));
            }
        }
        var inverse = Quaternion.Inverse(view);
        float Score(Vector3 point) { var p = inverse * point; return p.x + p.y; }
        float min = points.Min(Score), max = points.Max(Score);
        var tip = points.Where(p => Score(p) <= min + (max - min) * .012f).ToArray();
        return tip.Aggregate(Vector3.zero, (sum, p) => sum + p) / tip.Length;
    }
}
