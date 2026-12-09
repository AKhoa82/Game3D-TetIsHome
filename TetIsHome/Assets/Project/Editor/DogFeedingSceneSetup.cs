using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class DogFeedingSceneSetup
{
    public const string ScenePath = "Assets/Project/Scenes/05_Suburban/05_Suburban.unity";
    public const string FoodPath = "Assets/Project/Prefabs/Items/DogFoodVisual.prefab";
    private static readonly string[] Names = { "WildDog_Enemy", "WildDog_Enemy_02", "WildDog_Enemy_03", "WildDog_Enemy_04", "WildDog_Enemy_05" };
    private static string Output => Path.GetFullPath(Path.Combine(Application.dataPath,"../../SceneLayoutReview/DogFeedingFix_20261208"));

    private sealed class Preserve
    {
        public Component component; public string json;
        public Transform transform, parent; public Vector3 position, scale; public Quaternion rotation; public int sibling;
    }
    private static string StableJson(Component c)
    {
        var json = EditorJsonUtility.ToJson(c);
        if(c is WildDogAI) json=Regex.Replace(json,"\"(calmDuration|eatingDuration|feedingDistance)\":[-+0-9.eE]+", "");
        return json;
    }
    private static List<Preserve> Capture(IEnumerable<GameObject> objects)
    {
        var result=new List<Preserve>();
        foreach(var go in objects) foreach(var c in go.GetComponentsInChildren<Component>(true))
        {
            if(c==null)throw new InvalidOperationException("Missing script under "+go.name);
            if(c is DogFeedingInteraction || c is DogFeedingVisual)continue;
            if(c is Transform t)
            {
                if(t.name=="FoodSpawnPoint")continue;
                result.Add(new Preserve{transform=t,parent=t.parent,position=t.localPosition,rotation=t.localRotation,scale=t.localScale,sibling=t.GetSiblingIndex()});
            }
            else result.Add(new Preserve{component=c,json=StableJson(c)});
        }
        return result;
    }
    private static void VerifyPreserved(List<Preserve> values)
    {
        foreach(var v in values)
        {
            if(v.transform!=null)
            {
                var t=v.transform;
                if(t.parent!=v.parent || t.localPosition!=v.position || t.localRotation!=v.rotation || t.localScale!=v.scale || t.GetSiblingIndex()!=v.sibling)
                    throw new InvalidOperationException("Unexpected Transform change: "+t.name);
            }
            else if(v.component==null || StableJson(v.component)!=v.json)throw new InvalidOperationException("Unexpected component change: "+v.component);
        }
    }
    private static bool SetFloat(SerializedObject so,string field,float value)
    {
        var p=so.FindProperty(field);if(p==null)throw new InvalidOperationException(field);
        if(p.floatValue==value)return false;p.floatValue=value;return true;
    }
    private static bool SetReference(SerializedObject so,string field,UnityEngine.Object value)
    {
        var p=so.FindProperty(field);if(p.objectReferenceValue==value)return false;p.objectReferenceValue=value;return true;
    }
    [MenuItem("Tools/TetIsHome/Dog Feeding/Configure Scene 05")]
    public static void ConfigureMenu()
    {
        Apply();Debug.Log("Dog feeding configured. See SceneLayoutReview/DogFeedingFix_20261208/scene-configuration.txt");
    }
    private static int Apply()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Exit Play Mode first.");
        var scene=SceneManager.GetSceneByPath(ScenePath);
        if(scene.IsValid() && scene.isLoaded && scene.isDirty)throw new InvalidOperationException("Save the pending edits in Scene 05 before running this tool.");
        if(!scene.IsValid() || !scene.isLoaded)scene=EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Additive);
        var transforms=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Transform>(true)).ToArray();
        var dogs=Names.Select(name=>transforms.Single(t=>t.name==name).gameObject).ToArray();
        var pickup=transforms.Where(t=>t.name=="TEST_DogFoodPickUp").Select(t=>t.gameObject).ToArray();
        var preserved=Capture(dogs.Concat(pickup));
        var food=AssetDatabase.LoadAssetAtPath<GameObject>(FoodPath);if(food==null)throw new InvalidOperationException("DogFoodVisual prefab missing.");
        int changes=0;var report=new StringBuilder();
        foreach(var go in dogs)
        {
            if(go.GetComponents<WildDogAI>().Length!=1 || go.GetComponents<DogFeedingInteraction>().Length>1 || go.GetComponents<DogFeedingVisual>().Length>1)
                throw new InvalidOperationException("Duplicate or missing AI on "+go.name);
            var ai=go.GetComponent<WildDogAI>();var interaction=go.GetComponent<DogFeedingInteraction>();
            if(interaction==null){interaction=Undo.AddComponent<DogFeedingInteraction>(go);changes++;}
            var visual=go.GetComponent<DogFeedingVisual>();if(visual==null){visual=Undo.AddComponent<DogFeedingVisual>(go);changes++;}
            var points=go.GetComponentsInChildren<Transform>(true).Where(t=>t.name=="FoodSpawnPoint").ToArray();
            if(points.Length>1)throw new InvalidOperationException("Duplicate FoodSpawnPoint on "+go.name);
            Transform point;
            if(points.Length==0)
            {
                var p=new GameObject("FoodSpawnPoint");Undo.RegisterCreatedObjectUndo(p,"Add FoodSpawnPoint");point=p.transform;point.SetParent(go.transform,false);changes++;
            }
            else point=points[0];
            if(point.parent!=go.transform || point.localPosition!=new Vector3(0,.05f,.8f) || point.localRotation!=Quaternion.identity || point.localScale!=Vector3.one)
            {
                Undo.RecordObject(point,"Configure food spawn point");point.SetParent(go.transform,false);point.localPosition=new Vector3(0,.05f,.8f);point.localRotation=Quaternion.identity;point.localScale=Vector3.one;changes++;
            }
            var so=new SerializedObject(ai);
            bool modified=SetFloat(so,"calmDuration",30)|SetFloat(so,"eatingDuration",2)|SetFloat(so,"feedingDistance",3);
            if(modified){so.ApplyModifiedProperties();changes++;}
            so=new SerializedObject(interaction);var id=so.FindProperty("foodItemId");if(id.stringValue!="dog_food"){id.stringValue="dog_food";so.ApplyModifiedProperties();changes++;}
            so=new SerializedObject(visual);modified=SetReference(so,"foodPrefab",food)|SetReference(so,"foodSpawnPoint",point)|SetFloat(so,"groundOffset",.01f);
            var mask=so.FindProperty("groundMask");if(mask.intValue!=-1){mask.intValue=-1;modified=true;}
            if(modified){so.ApplyModifiedProperties();changes++;}
            report.AppendLine(go.name+": Interaction=1; Visual=1; FoodSpawnPoint=1; food=DogFoodVisual; local=(0,0.05,0.8); eat=2; calm=30; distance=3; layerMask=Everything; offset=0.01; position="+go.transform.position);
        }
        VerifyPreserved(preserved);
        report.AppendLine("All original dog Transforms, non-feeding serialized component settings and pickup components preserved. TEST_DogFoodPickUp count="+pickup.Length);
        if(changes>0){EditorSceneManager.MarkSceneDirty(scene);if(!EditorSceneManager.SaveScene(scene))throw new InvalidOperationException("Scene save failed.");}
        Directory.CreateDirectory(Output);File.WriteAllText(Path.Combine(Output,"scene-configuration.txt"),report.ToString());return changes;
    }
    public static void ApplyBatch()
    {
        try
        {
            int first=Apply(),second=Apply();if(second!=0)throw new InvalidOperationException("Setup is not idempotent.");
            File.AppendAllText(Path.Combine(Output,"scene-configuration.txt"),"First pass changes="+first+"; second pass changes="+second+". Scene saved using Unity API only.\n");
            EditorApplication.Exit(0);
        }catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
}
