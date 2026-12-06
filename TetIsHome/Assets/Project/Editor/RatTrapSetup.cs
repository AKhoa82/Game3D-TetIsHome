using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class RatTrapSetup
{
    const string PrefabPath = "Assets/Project/Prefabs/Traps/RatTrap.prefab";
    public static readonly string ReportFolder = Path.GetFullPath(Path.Combine(Application.dataPath, "../../SceneLayoutReview/RatTrapFix_20261206"));

    [MenuItem("Tools/TetIsHome/Rat Trap/Inspect model and house")]
    public static void Inspect()
    {
        Directory.CreateDirectory(ReportFolder);
        var report = new StringBuilder();
        var root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                report.AppendLine($"{AnimationUtility.CalculateTransformPath(t, root.transform)} p={t.localPosition:F5} q={t.localEulerAngles:F3} scale={t.localScale:F5}");
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                report.AppendLine($"RENDER {r.name} world={r.bounds} rootBounds={LocalBounds(root.transform, r)}");
            foreach (var c in root.GetComponentsInChildren<Collider>(true))
                report.AppendLine($"COLLIDER {c.name} layer={c.gameObject.layer} trigger={c.isTrigger} bounds={c.bounds}");
            // Check whether the old model has front bars crossing the lowered doorway.
            foreach(var r in root.GetComponentsInChildren<MeshRenderer>().Where(r=>r.transform.parent.name=="bars_GEO"))
            {
                var probe=r.gameObject.AddComponent<MeshCollider>();probe.sharedMesh=r.GetComponent<MeshFilter>().sharedMesh;Physics.SyncTransforms();
                for(float y=.02f;y<.27f;y+=.04f)
                {
                    var ray=new Ray(root.transform.TransformPoint(new Vector3(0,y,-1)),root.transform.forward);
                    if(probe.Raycast(ray,out var h,2))report.AppendLine("Front bars ray y="+y+" first z="+root.transform.InverseTransformPoint(h.point).z);
                }
                UnityEngine.Object.DestroyImmediate(probe);
            }
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        var scene = EditorSceneManager.OpenScene("Assets/Project/Scenes/02_House/02_House.unity", OpenSceneMode.Single);
        foreach (var go in scene.GetRootGameObjects()) foreach (var p in go.GetComponentsInChildren<PlayerMovement>(true))
        {
            report.AppendLine($"PLAYER {p.name} health={p.GetComponents<PlayerHealth>().Length} stamina={p.GetComponents<PlayerStamina>().Length} trap={p.GetComponents<PlayerRatTrapPlacement>().Length}");
            foreach(var stat in p.GetComponents<MonoBehaviour>().Where(c=>c is PlayerHealth || c is PlayerStamina))
            {
                report.AppendLine("STAT "+stat.GetType().Name+" sceneAdded="+PrefabUtility.IsAddedComponentOverride(stat)+" source="+AssetDatabase.GetAssetPath(PrefabUtility.GetCorrespondingObjectFromSource(stat)));
                foreach(var sceneRoot in scene.GetRootGameObjects()) foreach(var component in sceneRoot.GetComponentsInChildren<Component>(true))
                {
                    if(component==null)continue;
                    var so=new SerializedObject(component);var prop=so.GetIterator();
                    while(prop.Next(true)) if(prop.propertyType==SerializedPropertyType.ObjectReference && prop.objectReferenceValue==stat)
                        report.AppendLine("REFERENCE "+component.name+" "+component.GetType().Name+"."+prop.propertyPath);
                }
            }
        }
        int solid = LayerMask.NameToLayer("RatTrapSolid");
        for (int i = 0; i < 32; i++) if (!Physics.GetIgnoreLayerCollision(solid, i)) report.AppendLine("Solid collides with " + i + " " + LayerMask.LayerToName(i));
        File.WriteAllText(Path.Combine(ReportFolder, "inspection.txt"), report.ToString());
        Debug.Log(report.ToString());
    }

    public static Bounds LocalBounds(Transform root, Renderer renderer)
    {
        var mf = renderer.GetComponent<MeshFilter>();
        if (mf == null || mf.sharedMesh == null) throw new InvalidOperationException("Expected mesh on " + renderer.name);
        var result = new Bounds(); bool first = true;
        foreach(var vertex in mf.sharedMesh.vertices)
        {
            var v = root.InverseTransformPoint(renderer.transform.TransformPoint(vertex));
            if (first) { result = new Bounds(v, Vector3.zero); first = false; } else result.Encapsulate(v);
        }
        return result;
    }
    [MenuItem("Tools/TetIsHome/Rat Trap/Configure measured cage prefab")]
    public static void Configure()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play Mode first.");
        var root=PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            if(root.transform.Find("GateHinge")!=null) throw new InvalidOperationException("Already configured; restore backup before reconfiguring.");
            var visual=root.transform.Find("TrapVisual");
            visual.localRotation=Quaternion.Euler(90,0,0);
            // Imported mesh is a prison cage. Make it a rat-sized floor cage using its
            // measured height, leaving horizontal footprint and source GLB unchanged.
            var renderers=visual.GetComponentsInChildren<MeshRenderer>();
            var body=renderers.Where(r=>r.transform.parent.name!="gate_GEO" && r.transform.parent.name!="door_frame_GEO").ToArray();
            Bounds bodyBounds=LocalBounds(root.transform,body[0]);foreach(var r in body)bodyBounds.Encapsulate(LocalBounds(root.transform,r));
            var rat=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Project/Prefabs/Enemy/HouseRat.prefab");
            var ratSize=Vector3.Scale(rat.GetComponent<BoxCollider>().size,rat.transform.localScale);
            var scale=visual.localScale;
            scale.z*=ratSize.y*1.5f/bodyBounds.size.y;
            scale.y*=(ratSize.z+.10f)/bodyBounds.size.z;
            visual.localScale=scale;
            bodyBounds=LocalBounds(root.transform,body[0]);foreach(var r in body)bodyBounds.Encapsulate(LocalBounds(root.transform,r));
            visual.localPosition-=new Vector3(bodyBounds.center.x,bodyBounds.min.y,bodyBounds.center.z);
            bodyBounds=LocalBounds(root.transform,body[0]);foreach(var r in body)bodyBounds.Encapsulate(LocalBounds(root.transform,r));
            var frame=renderers.Single(r=>r.transform.parent.name=="door_frame_GEO");
            var fb=LocalBounds(root.transform,frame);
            frame.transform.parent.position+=root.transform.up*(bodyBounds.min.y+.004f-fb.min.y);
            fb=LocalBounds(root.transform,frame);
            var original=renderers.Single(r=>r.transform.parent.name=="gate_GEO");
            var panel=new GameObject("DoorPanel"); panel.transform.SetParent(root.transform,false);
            var clone=UnityEngine.Object.Instantiate(original.transform.parent.gameObject);
            clone.name="ReusedGateMesh";clone.transform.SetPositionAndRotation(original.transform.parent.position,original.transform.parent.rotation);clone.transform.localScale=original.transform.parent.lossyScale;clone.transform.SetParent(panel.transform,true);
            // Find the panel's horizontal principal axis from actual transformed vertices.
            var mesh=original.GetComponent<MeshFilter>().sharedMesh;var verts=mesh.vertices.Select(v=>root.transform.InverseTransformPoint(original.transform.TransformPoint(v))).ToArray();
            var mean=verts.Aggregate(Vector3.zero,(a,v)=>a+v)/verts.Length;float xx=0,xz=0,zz=0;
            foreach(var v in verts){var d=v-mean;xx+=d.x*d.x;xz+=d.x*d.z;zz+=d.z*d.z;}
            float angle=.5f*Mathf.Atan2(2*xz,xx-zz)*Mathf.Rad2Deg;
            panel.transform.localRotation=Quaternion.Euler(0,angle,0);
            var gateRenderer=clone.GetComponentInChildren<MeshRenderer>();var gb=LocalBounds(root.transform,gateRenderer);
            var ps=panel.transform.localScale;ps.x*=(fb.size.x-.025f)/gb.size.x;panel.transform.localScale=ps;
            gb=LocalBounds(root.transform,gateRenderer);
            panel.transform.localPosition+=new Vector3(fb.center.x-gb.center.x,bodyBounds.min.y+.008f-gb.min.y,fb.center.z-.012f-gb.center.z);
            original.transform.parent.gameObject.SetActive(false);
            gb=LocalBounds(root.transform,gateRenderer);
            var hinge=new GameObject("GateHinge");hinge.transform.SetParent(root.transform,false);hinge.transform.localPosition=new Vector3(gb.min.x,gb.min.y,gb.center.z);panel.transform.SetParent(hinge.transform,true);
            int layer=LayerMask.NameToLayer("RatTrapSolid");int playerLayer=LayerMask.NameToLayer("Player");if(layer<0||playerLayer<0)throw new InvalidOperationException("Required layers missing.");
            var solid=root.transform.Find("SolidCollider").GetComponent<BoxCollider>();solid.gameObject.layer=layer;solid.center=bodyBounds.center;solid.size=bodyBounds.size;solid.isTrigger=false;
            solid.includeLayers=1<<playerLayer;solid.excludeLayers=~(1<<playerLayer);solid.layerOverridePriority=1;
            var inner=bodyBounds;inner.SetMinMax(bodyBounds.min+new Vector3(.015f,-.02f,.015f),bodyBounds.max-new Vector3(.015f,.015f,.015f));
            var trigger=root.GetComponent<BoxCollider>();var detection=bodyBounds;detection.Encapsulate(new Vector3(fb.center.x,bodyBounds.center.y,gb.center.z-.35f));trigger.center=detection.center;trigger.size=detection.size;trigger.isTrigger=true;
            var rb=root.GetComponent<Rigidbody>();rb.isKinematic=true;rb.useGravity=false;
            var so=new SerializedObject(root.GetComponent<RatTrap>());
            so.FindProperty("cageBounds").boundsValue=bodyBounds;so.FindProperty("captureBounds").boundsValue=inner;so.FindProperty("solidCollider").objectReferenceValue=solid;
            so.FindProperty("gate").objectReferenceValue=hinge.transform;so.FindProperty("gateOpenEuler").vector3Value=new Vector3(0,100,0);so.FindProperty("gateCloseDuration").floatValue=.35f;
            so.FindProperty("entranceZ").floatValue=gb.center.z;so.FindProperty("entranceCenterX").floatValue=gb.center.x;so.FindProperty("entranceWidth").floatValue=gb.size.x;
            float floorY=bodyBounds.min.y;
            foreach(var r in body)
            {
                var m=r.GetComponent<MeshFilter>().sharedMesh;var vs=m.vertices.Select(v=>root.transform.InverseTransformPoint(r.transform.TransformPoint(v))).ToArray();var tris=m.triangles;
                for(int i=0;i<tris.Length;i+=3)
                {
                    var a=vs[tris[i]];var b=vs[tris[i+1]];var c=vs[tris[i+2]];
                    if(Mathf.Abs(a.y-b.y)<.0002f && Mathf.Abs(a.y-c.y)<.0002f && a.y<bodyBounds.min.y+.025f) floorY=Mathf.Max(floorY,a.y);
                }
            }
            so.FindProperty("captureFloorY").floatValue=floorY;
            so.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(root,PrefabPath);
            Render(root,"configured-closed");hinge.transform.localRotation=Quaternion.Euler(0,100,0);Render(root,"configured-open");
            File.WriteAllText(Path.Combine(ReportFolder,"configured.txt"),"Body "+bodyBounds+"\nCapture "+inner+"\nDoor closed "+gb+"\nPanel source plane angle "+angle+"\nSolid "+solid.size+"\nSource GLB unchanged; existing gate mesh reused, original gate hidden.\n");
        } finally {PrefabUtility.UnloadPrefabContents(root);}
    }
    public static void ConfigureBatch(){try{Configure();EditorApplication.Exit(0);}catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}}
    [MenuItem("Tools/TetIsHome/Rat Trap/Lower entrance sill on mesh copy")]
    public static void CorrectEntranceSill()
    {
        const string path="Assets/Project/Prefabs/Traps/RatTrapBars_Entrance.asset";
        if(AssetDatabase.LoadMainAssetAtPath(path)!=null)throw new InvalidOperationException("Sill mesh already exists; refusing to overwrite.");
        var root=PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            var bars=root.GetComponentsInChildren<MeshRenderer>().Single(r=>r.transform.parent.name=="bars_GEO");
            var filter=bars.GetComponent<MeshFilter>();var mesh=UnityEngine.Object.Instantiate(filter.sharedMesh);mesh.name="RatTrapBars_Entrance";
            var verts=mesh.vertices;var bounds=root.GetComponent<RatTrap>().CageBounds;int changed=0;
            // Only the low front sill is lowered. Keep side/back bars, roof, materials,
            // topology and the source GLB untouched. The original window-like opening
            // otherwise requires a rat to pass through metal below the door.
            for(int i=0;i<verts.Length;i++)
            {
                var v=root.transform.InverseTransformPoint(filter.transform.TransformPoint(verts[i]));
                if(v.z<bounds.min.z+.025f && v.y<.08f && v.y>.006f)
                {v.y=.006f;verts[i]=filter.transform.InverseTransformPoint(root.transform.TransformPoint(v));changed++;}
            }
            if(changed==0){UnityEngine.Object.DestroyImmediate(mesh);throw new InvalidOperationException("No front sill vertices found.");}
            mesh.vertices=verts;mesh.RecalculateBounds();AssetDatabase.CreateAsset(mesh,path);filter.sharedMesh=mesh;PrefabUtility.SaveAsPrefabAsset(root,PrefabPath);
            File.WriteAllText(Path.Combine(ReportFolder,"entrance-sill.txt"),"Lowered front sill vertices: "+changed+"; height 6 mm. New mesh: "+path+". Source GLB unchanged.\n");
            Render(root,"final-closed");root.transform.Find("GateHinge").localRotation=Quaternion.Euler(0,100,0);Render(root,"final-open");
        }finally{PrefabUtility.UnloadPrefabContents(root);}
    }
    public static void CorrectEntranceSillBatch(){try{CorrectEntranceSill();Inspect();EditorApplication.Exit(0);}catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}}
    public static void InspectBatch() { try { Inspect(); EditorApplication.Exit(0); } catch(Exception e) { Debug.LogException(e); EditorApplication.Exit(1); } }
    public static void StudyOrientationBatch()
    {
        try
        {
            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                root.transform.Find("TrapVisual").localRotation = Quaternion.Euler(90, 0, 0);
                var text = new StringBuilder();
                foreach(var r in root.GetComponentsInChildren<MeshRenderer>()) text.AppendLine(r.transform.parent.name+" "+LocalBounds(root.transform,r));
                File.WriteAllText(Path.Combine(ReportFolder,"orientation.txt"),text.ToString());
                Render(root,"orientation");
            } finally { PrefabUtility.UnloadPrefabContents(root); }
            EditorApplication.Exit(0);
        } catch(Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }
    public static void Render(GameObject root, string prefix)
    {
        var preview = new PreviewRenderUtility();
        try
        {
            var copy=UnityEngine.Object.Instantiate(root); preview.AddSingleGO(copy);
            var b=new Bounds(copy.transform.position,Vector3.zero);foreach(var r in copy.GetComponentsInChildren<Renderer>())b.Encapsulate(r.bounds);
            var c=preview.camera;c.clearFlags=CameraClearFlags.SolidColor;c.backgroundColor=new Color(.22f,.25f,.28f);c.nearClipPlane=.01f;c.farClipPlane=30;c.orthographic=true;c.orthographicSize=Mathf.Max(b.extents.magnitude,.6f)*1.1f;
            preview.lights[0].intensity=1.4f;preview.lights[0].transform.rotation=Quaternion.Euler(45,30,0);preview.lights[1].intensity=1;
            var dirs=new[]{new Vector3(1,.7f,-2),new Vector3(0,.1f,-2),new Vector3(2,.3f,0)};var names=new[]{"45","front","side"};
            for(int i=0;i<dirs.Length;i++) {c.transform.position=b.center+dirs[i]*2;c.transform.LookAt(b.center);preview.BeginStaticPreview(new Rect(0,0,700,700));preview.Render(true);var tex=preview.EndStaticPreview();File.WriteAllBytes(Path.Combine(ReportFolder,prefix+"-"+names[i]+".png"),tex.EncodeToPNG());UnityEngine.Object.DestroyImmediate(tex);}
        }finally{preview.Cleanup();}
    }
}
