using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.Collections;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Playables;
using UnityEngine.Animations;

public static class FireBucketSetup
{
    const string ScenePath = "Assets/Project/Scenes/03_ResidentialArea/03_ResidentialArea.unity";
    const string BucketPath = "Assets/Project/Art/Props/WaterBucket/PF_WaterBucket.prefab";
    static string ReportDir => Path.GetFullPath(Path.Combine(Application.dataPath, "../../SceneLayoutReview/FireBucket_20261215"));
    static GameObject Find(Scene scene, string name) => scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).Single(t => t.name == name).gameObject;
    static Bounds LocalBounds(GameObject root)
    {
        var bounds = new Bounds(); bool first = true;
        foreach (var mesh in root.GetComponentsInChildren<MeshFilter>(true))
        {
            using var data = Mesh.AcquireReadOnlyMeshData(mesh.sharedMesh);
            using var verts = new NativeArray<Vector3>(mesh.sharedMesh.vertexCount, Allocator.Temp);
            data[0].GetVertices(verts);
            foreach (var v in verts)
            {
                var point = root.transform.InverseTransformPoint(mesh.transform.TransformPoint(v));
                if (first) { bounds = new Bounds(point, Vector3.zero); first = false; } else bounds.Encapsulate(point);
            }
        }
        return bounds;
    }

    static void Set(UnityEngine.Object obj, string property, UnityEngine.Object value)
    {
        var so = new SerializedObject(obj); so.FindProperty(property).objectReferenceValue = value; so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(obj);
    }
    static void Vector(UnityEngine.Object obj, string property, Vector3 value)
    {
        var so = new SerializedObject(obj); so.FindProperty(property).vector3Value = value; so.ApplyModifiedPropertiesWithoutUndo();
    }
    static void Float(UnityEngine.Object obj, string property, float value)
    {
        var so = new SerializedObject(obj); so.FindProperty(property).floatValue = value; so.ApplyModifiedPropertiesWithoutUndo();
    }
    static T Component<T>(GameObject go) where T:Component
    {
        // Native components can return Unity's fake null in the Editor; do not use ??.
        var existing=go.GetComponent<T>();return existing!=null?existing:go.AddComponent<T>();
    }
    static GameObject Child(Transform parent, string name)
    {
        var existing = parent.Find(name); if (existing != null) return existing.gameObject;
        var go = new GameObject(name); Undo.RegisterCreatedObjectUndo(go,"Configure fire bucket"); go.transform.SetParent(parent,false); return go;
    }
    static void Folder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        Folder(Path.GetDirectoryName(path).Replace('\\','/'));
        AssetDatabase.CreateFolder(Path.GetDirectoryName(path).Replace('\\','/'),Path.GetFileName(path));
    }
    static Material MakeMaterial(string name, string shader, Color color, bool particles)
    {
        const string folder="Assets/Project/Art/Effects/FireBucket";
        Folder(folder); string path=folder+"/"+name+".mat";
        var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat!=null) return mat;
        var sh=Shader.Find(shader); if (sh==null) throw new InvalidOperationException("Missing shader "+shader);
        mat=new Material(sh){name=name}; mat.SetColor("_BaseColor",color);
        mat.SetFloat("_Surface",1); mat.SetFloat("_Blend",0); mat.SetFloat("_ZWrite",0);
        mat.SetFloat("_SrcBlend",(float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        mat.SetFloat("_DstBlend",(float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        mat.SetFloat("_Cull",0); mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.SetOverrideTag("RenderType","Transparent"); mat.renderQueue=3000;
        if (particles)
        {
            var dust=AssetDatabase.LoadAssetAtPath<Material>("Assets/Project/Art/Props/HouseCleaning/M_HouseDust.mat");
            if (dust!=null) mat.SetTexture("_BaseMap",dust.GetTexture("_BaseMap"));
        }
        else { mat.SetFloat("_Smoothness",.92f); mat.SetFloat("_Metallic",.08f); }
        AssetDatabase.CreateAsset(mat,path); return mat;
    }
    static ParticleSystem Particles(Transform root, string name, Material material, bool steam)
    {
        var go=Child(root,name); var ps=Component<ParticleSystem>(go);
        ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        var main=ps.main; main.loop=false; main.playOnAwake=false; main.duration=1.5f;
        main.simulationSpace=ParticleSystemSimulationSpace.World; main.maxParticles=512;
        main.startLifetime=steam?new ParticleSystem.MinMaxCurve(.4f,.85f):new ParticleSystem.MinMaxCurve(.54f);
        main.startSize=steam?new ParticleSystem.MinMaxCurve(.10f,.22f):new ParticleSystem.MinMaxCurve(.022f,.045f);
        main.startSpeed=steam?new ParticleSystem.MinMaxCurve(.25f,.7f):new ParticleSystem.MinMaxCurve(0);
        main.gravityModifier=steam?-.03f:1f;
        main.startColor=steam?new Color(.85f,.91f,.94f,.45f):new Color(.55f,.86f,.96f,.9f);
        var emission=ps.emission; emission.enabled=false;
        var shape=ps.shape; shape.enabled=steam; shape.shapeType=ParticleSystemShapeType.Cone; shape.angle=20; shape.radius=.15f;
        if(steam)go.transform.localRotation=Quaternion.Euler(-90,0,0);
        var fade=ps.colorOverLifetime; fade.enabled=true;
        var grad=new Gradient(); grad.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},
            new[]{new GradientAlphaKey(steam ? .3f : .95f,0),new GradientAlphaKey(steam ? .25f : .85f,.65f),new GradientAlphaKey(0,1)});
        fade.color=new ParticleSystem.MinMaxGradient(grad);
        var size=ps.sizeOverLifetime; size.enabled=true; size.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.Linear(0,steam ? .4f : 1,1,steam ? 1.7f : .5f));
        var renderer=ps.GetComponent<ParticleSystemRenderer>(); renderer.sharedMaterial=material;
        renderer.renderMode=ParticleSystemRenderMode.Billboard; renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off; renderer.receiveShadows=false;
        return ps;
    }
    static AnimationClip IdleClip => AssetDatabase.LoadAllAssetsAtPath("Assets/Project/Animations/Player/SourceFBX/Standing Idle.fbx").OfType<AnimationClip>().First(c=>!c.name.StartsWith("__preview__"));
    static PlayableGraph IdlePose(Animator animator)
    {
        animator.applyRootMotion=false; animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
        var graph=PlayableGraph.Create("Bucket rig inspection"); graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
        var clip=AnimationClipPlayable.Create(graph,IdleClip); clip.SetApplyFootIK(false); clip.SetApplyPlayableIK(false);clip.SetTime(.3);
        AnimationPlayableOutput.Create(graph,"Player preview",animator).SetSourcePlayable(clip);graph.Play();graph.Evaluate(0);return graph;
    }

    [MenuItem("Tools/TetIsHome/Fire Incident/Configure Fire Bucket")]
    public static void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play Mode first.");
        for(int i=0;i<SceneManager.sceneCount;i++) if(SceneManager.GetSceneAt(i).isDirty) throw new InvalidOperationException("Save open scene changes first; setup will not overwrite them.");
        var scene=EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);
        var incidentGO=Find(scene,"FireIncident"); var incident=incidentGO.GetComponent<FireIncidentController>();
        if(incident==null)throw new InvalidOperationException("Missing existing FireIncidentController.");
        var player=Find(scene,"PlayerRoot"); var animator=player.GetComponentInChildren<Animator>();
        if(animator==null||!animator.isHuman||animator.avatar==null||!animator.avatar.isValid)throw new InvalidOperationException("Player requires valid Humanoid Avatar.");
        var hand=animator.GetBoneTransform(HumanBodyBones.RightHand);
        if(hand==null)throw new InvalidOperationException("RightHand mapping missing.");
        var carrier=Component<PlayerWaterBucket>(player);var ik=Component<BucketArmIK>(animator.gameObject);
        var hold=Child(hand,"BucketHoldPoint").transform;
        // Sample only an isolated clone. Never save changed poses/transforms on the real Player.
        var previewScene=EditorSceneManager.NewPreviewScene(); var clone=UnityEngine.Object.Instantiate(player); SceneManager.MoveGameObjectToScene(clone,previewScene);
        PlayableGraph graph=default;
        try
        {
            var a=clone.GetComponentInChildren<Animator>();graph=IdlePose(a);
            var h=a.GetBoneTransform(HumanBodyBones.RightHand);var middle=a.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
            var palm=middle!=null?Vector3.Lerp(h.position,middle.position,.55f):h.position;
            hold.localPosition=h.InverseTransformPoint(palm);
            hold.localRotation=Quaternion.Inverse(h.rotation)*clone.transform.rotation;
            var scale=hand.lossyScale;
            hold.localScale=new Vector3(1/Mathf.Abs(scale.x),1/Mathf.Abs(scale.y),1/Mathf.Abs(scale.z));
            var so=new SerializedObject(carrier);so.FindProperty("wristRotation").quaternionValue=Quaternion.Inverse(clone.transform.rotation)*h.rotation;so.ApplyModifiedPropertiesWithoutUndo();
            BucketArmIK.CurlFingers(a,1,false);
            var gripSO=new SerializedObject(ik);var fingerPose=gripSO.FindProperty("gripFingers");fingerPose.arraySize=BucketArmIK.FingerCount;
            for(int i=0;i<BucketArmIK.FingerCount;i++)
            {
                var bone=a.GetBoneTransform(BucketArmIK.GripBone(i));
                if(bone==null)throw new InvalidOperationException("Missing grip finger mapping: "+BucketArmIK.GripBone(i));
                fingerPose.GetArrayElementAtIndex(i).quaternionValue=bone.localRotation;
            }
            gripSO.ApplyModifiedPropertiesWithoutUndo();
        }
        finally { if(graph.IsValid())graph.Destroy(); UnityEngine.Object.DestroyImmediate(clone); EditorSceneManager.ClosePreviewScene(previewScene); }
        var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(BucketPath);
        if(prefab==null)throw new InvalidOperationException("PF_WaterBucket not found.");
        var temp=UnityEngine.Object.Instantiate(prefab); Vector3 grip,rim;float diameter,height;
        try
        {
            var handle=temp.GetComponentsInChildren<MeshFilter>().Single(m=>m.name.EndsWith("_handle"));
            using var data=Mesh.AcquireReadOnlyMeshData(handle.sharedMesh);
            using var verts=new NativeArray<Vector3>(handle.sharedMesh.vertexCount,Allocator.Temp);data[0].GetVertices(verts);
            var points=new List<Vector3>();foreach(var v in verts)points.Add(temp.transform.InverseTransformPoint(handle.transform.TransformPoint(v)));
            float top=points.Max(v=>v.y);var gripVerts=points.Where(v=>v.y>top-.006f).ToArray();grip=gripVerts.Aggregate(Vector3.zero,(sum,v)=>sum+v)/gripVerts.Length;
            var body=temp.GetComponentsInChildren<MeshFilter>().Single(m=>!m.name.EndsWith("_handle"));
            var bounds=body.sharedMesh.bounds;var transformed=new Bounds();bool first=true;
            using var bodyData=Mesh.AcquireReadOnlyMeshData(body.sharedMesh);using var bodyVerts=new NativeArray<Vector3>(body.sharedMesh.vertexCount,Allocator.Temp);bodyData[0].GetVertices(bodyVerts);
            foreach(var v in bodyVerts){var q=temp.transform.InverseTransformPoint(body.transform.TransformPoint(v));if(first){transformed=new Bounds(q,Vector3.zero);first=false;}else transformed.Encapsulate(q);}
            height=transformed.max.y-.03f;diameter=Mathf.Min(transformed.size.x,transformed.size.z)*.80f;
            rim=new Vector3(transformed.center.x,transformed.max.y-.005f,transformed.center.z+diameter*.48f);
        }
        finally { UnityEngine.Object.DestroyImmediate(temp); }
        var surface=MakeMaterial("M_BucketWater","Universal Render Pipeline/Lit",new Color(.12f,.48f,.6f,.87f),false);
        var splashMat=MakeMaterial("M_BucketSplash","Universal Render Pipeline/Particles/Unlit",Color.white,true);
        var steamMat=MakeMaterial("M_BucketSteam","Universal Render Pipeline/Particles/Unlit",Color.white,true);
        var fx=Component<BucketWaterEffects>(Child(incidentGO.transform,"BucketWaterEffects"));
        Set(fx,"water",Particles(fx.transform,"WaterStream",splashMat,false));Set(fx,"steam",Particles(fx.transform,"WaterSteam",steamMat,true));
        Set(carrier,"incident",incident);Set(carrier,"bucketPrefab",prefab);Set(carrier,"bucketHoldPoint",hold);Set(carrier,"animator",animator);
        Set(carrier,"armIK",ik);Set(carrier,"effects",fx);Set(carrier,"waterMaterial",surface);Set(ik,"owner",carrier);
        Vector(carrier,"gripInBucket",grip);Vector(carrier,"rimInBucket",rim);Float(carrier,"waterDiameter",diameter);Float(carrier,"waterHeight",height);
        Set(Component<WaterWellInteraction>(Find(scene,"WaterWell")),"incident",incident);
        for(int i=1;i<=3;i++)
        {
            var go=Find(scene,"FirePoint_0"+i);Set(Component<FirePointInteraction>(go),"incident",incident);
            foreach(var collider in go.GetComponents<Collider>())collider.isTrigger=true;
        }
        var holdScale=hold.localScale;
        EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
        EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);
        File.WriteAllText(Path.Combine(ReportDir,"setup.txt"),$"Grip={grip:F6}\nRim={rim:F6}\nWater diameter={diameter:F6}, height={height:F6}\nHand scale compensation={holdScale:F6}\n");
        Debug.Log("FIRE BUCKET SETUP COMPLETE");
    }

    [MenuItem("Tools/TetIsHome/Fire Incident/Start Incident (Play Mode Only)")]
    public static void StartForTesting()
    {
        if(!EditorApplication.isPlaying){Debug.LogWarning("Hãy bấm Play trước, rồi chọn lại Start Incident. Sự cố thử vẫn dùng cơ chế lưu tiến độ của lượt chơi hiện tại.");return;}
        var incident=UnityEngine.Object.FindFirstObjectByType<FireIncidentController>();
        if(incident==null){Debug.LogWarning("Không tìm thấy FireIncidentController. Hãy mở Scene 03_ResidentialArea để kiểm thử.");return;}
        incident.StartIncident();
    }

    static void SetPrivate(object obj,string field,object value) => obj.GetType().GetField(field,System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).SetValue(obj,value);
    static void SolveArm(Animator a,PlayerWaterBucket owner)
    {
        var upper=a.GetBoneTransform(HumanBodyBones.RightUpperArm);var lower=a.GetBoneTransform(HumanBodyBones.RightLowerArm);var hand=a.GetBoneTransform(HumanBodyBones.RightHand);
        float l1=Vector3.Distance(upper.position,lower.position),l2=Vector3.Distance(lower.position,hand.position);
        var target=owner.HandTarget(upper,l1+l2);var direction=(target-upper.position).normalized;
        float d=Mathf.Clamp(Vector3.Distance(upper.position,target),Mathf.Abs(l1-l2)+.001f,l1+l2-.001f);
        float along=(l1*l1-l2*l2+d*d)/(2*d),height=Mathf.Sqrt(Mathf.Max(0,l1*l1-along*along));
        var bend=Vector3.ProjectOnPlane(owner.transform.right*.25f-owner.transform.up*.2f,direction).normalized;
        var elbow=upper.position+direction*along+bend*height;
        upper.rotation=Quaternion.FromToRotation(lower.position-upper.position,elbow-upper.position)*upper.rotation;
        lower.rotation=Quaternion.FromToRotation(hand.position-lower.position,target-lower.position)*lower.rotation;
        hand.rotation=owner.WristRotation;
        a.GetComponent<BucketArmIK>().ApplyGripForPreview(a);
    }

    static Mesh BakeSolvedSkin(SkinnedMeshRenderer skin)
    {
        // Read the cloned rig's actual transforms rather than the Animator's cached skin pose.
        // Temporary preview mesh only; never saved as an asset or assigned to the real Player.
        var source=skin.sharedMesh;var verts=source.vertices;var normals=source.normals;var tangents=source.tangents;
        var weights=source.boneWeights;var binds=source.bindposes;var bones=skin.bones;
        if(weights.Length!=verts.Length)throw new InvalidOperationException("Unexpected Player skin weights; cannot verify preview.");
        var matrices=new Matrix4x4[bones.Length];for(int i=0;i<bones.Length;i++)matrices[i]=skin.transform.worldToLocalMatrix*bones[i].localToWorldMatrix*binds[i];
        var output=new Vector3[verts.Length];var outNormals=new Vector3[verts.Length];var outTangents=new Vector4[verts.Length];
        for(int i=0;i<verts.Length;i++)
        {
            var w=weights[i];var ids=new[]{w.boneIndex0,w.boneIndex1,w.boneIndex2,w.boneIndex3};var ws=new[]{w.weight0,w.weight1,w.weight2,w.weight3};
            Vector3 pos=Vector3.zero,normal=Vector3.zero,tangent=Vector3.zero;
            for(int j=0;j<4;j++)if(ws[j]>0)
            {
                var m=matrices[ids[j]];pos+=m.MultiplyPoint3x4(verts[i])*ws[j];normal+=m.MultiplyVector(normals[i])*ws[j];
                if(tangents.Length>i)tangent+=m.MultiplyVector(new Vector3(tangents[i].x,tangents[i].y,tangents[i].z))*ws[j];
            }
            output[i]=pos;outNormals[i]=normal.normalized;tangent.Normalize();outTangents[i]=new Vector4(tangent.x,tangent.y,tangent.z,tangents.Length>i?tangents[i].w:1);
        }
        var result=new Mesh {name="Temporary solved Player snapshot",indexFormat=source.indexFormat};result.vertices=output;result.normals=outNormals;result.tangents=outTangents;result.uv=source.uv;
        result.subMeshCount=source.subMeshCount;for(int s=0;s<source.subMeshCount;s++)result.SetTriangles(source.GetTriangles(s),s);result.RecalculateBounds();return result;
    }

    public static void RenderReview()
    {
        var scene=EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);
        var source=Find(scene,"PlayerRoot");
        var preview=EditorSceneManager.NewPreviewScene();
        var root=UnityEngine.Object.Instantiate(source);SceneManager.MoveGameObjectToScene(root,preview);
        root.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
        var owner=root.GetComponent<PlayerWaterBucket>();
        SetPrivate(owner,"incident",null);SetPrivate(owner,"effects",null);
        foreach(var cam in root.GetComponentsInChildren<Camera>(true))cam.enabled=false;
        foreach(var renderer in root.GetComponentsInChildren<SkinnedMeshRenderer>(true)){renderer.enabled=true;renderer.updateWhenOffscreen=true;}
        var animator=root.GetComponentInChildren<Animator>();var graph=IdlePose(animator);
        var fields=new SerializedObject(owner);
        var hold=(Transform)fields.FindProperty("bucketHoldPoint").objectReferenceValue;
        var bucket=UnityEngine.Object.Instantiate((GameObject)fields.FindProperty("bucketPrefab").objectReferenceValue,hold,false);
        bucket.name="PreviewBucket";bucket.transform.localPosition=-fields.FindProperty("gripInBucket").vector3Value;bucket.transform.localRotation=Quaternion.identity;
        SetPrivate(owner,"bucket",bucket);SetPrivate(owner,"poseWeight",1f);
        var water=GameObject.CreatePrimitive(PrimitiveType.Cylinder);water.transform.SetParent(bucket.transform,false);
        var grip=fields.FindProperty("gripInBucket").vector3Value;float diameter=fields.FindProperty("waterDiameter").floatValue;
        water.transform.localPosition=new Vector3(grip.x,fields.FindProperty("waterHeight").floatValue,grip.z);
        water.transform.localScale=new Vector3(diameter,.0015f,diameter);water.GetComponent<Renderer>().sharedMaterial=(Material)fields.FindProperty("waterMaterial").objectReferenceValue;
        var lightGO=new GameObject("ReviewKey",typeof(Light));SceneManager.MoveGameObjectToScene(lightGO,preview);lightGO.transform.rotation=Quaternion.Euler(40,-35,0);lightGO.GetComponent<Light>().type=LightType.Directional;lightGO.GetComponent<Light>().intensity=2.2f;
        var fillGO=new GameObject("ReviewFill",typeof(Light));SceneManager.MoveGameObjectToScene(fillGO,preview);fillGO.transform.rotation=Quaternion.Euler(30,150,0);fillGO.GetComponent<Light>().type=LightType.Directional;fillGO.GetComponent<Light>().intensity=.8f;
        var cameraGO=new GameObject("ReviewCamera",typeof(Camera));SceneManager.MoveGameObjectToScene(cameraGO,preview);var camera=cameraGO.GetComponent<Camera>();
        camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.12f,.15f,.16f);camera.orthographic=true;camera.orthographicSize=1.0f;camera.nearClipPlane=.01f;camera.farClipPlane=15;
        camera.scene=preview;
        var rt=new RenderTexture(1024,1024,24,RenderTextureFormat.ARGB32);rt.Create();camera.targetTexture=rt;
        var details=new List<string>();
        var bakedObjects=new List<GameObject>();
        var bakedMeshes=new List<Mesh>();
        var skins=root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        try
        {
            foreach(var pose in new[]{"carry","pour"})
            {
                water.SetActive(pose=="carry");
                foreach(var go in bakedObjects)UnityEngine.Object.DestroyImmediate(go);bakedObjects.Clear();
                foreach(var mesh in bakedMeshes)UnityEngine.Object.DestroyImmediate(mesh);bakedMeshes.Clear();
                foreach(var skin in skins)skin.enabled=true;
                animator.enabled=true;
                graph.Evaluate(0);
                animator.enabled=false;
                SetPrivate(owner,"<IsPouring>k__BackingField",pose=="pour");SetPrivate(owner,"elapsed",pose=="pour" ? .55f : 0f);
                SolveArm(animator,owner);
                // Bake this solved snapshot so Edit Mode skinning cannot reuse last frame's pose.
                foreach(var skin in skins)
                {
                    if(!skin.gameObject.activeInHierarchy)continue;
                    var mesh=BakeSolvedSkin(skin);bakedMeshes.Add(mesh);
                    var go=new GameObject("Baked review skin",typeof(MeshFilter),typeof(MeshRenderer));go.transform.SetParent(skin.transform,false);
                    go.GetComponent<MeshFilter>().sharedMesh=mesh;go.GetComponent<MeshRenderer>().sharedMaterials=skin.sharedMaterials;
                    skin.enabled=false;bakedObjects.Add(go);
                }
                var hand=animator.GetBoneTransform(HumanBodyBones.RightHand);
                details.Add($"{pose}: hand={hand.position:F4} grip={hold.position:F4} bucketBounds={LocalBounds(bucket).size:F4}");
                var views=new[]{("front",new Vector3(0,.05f,1)),("side",new Vector3(1,.05f,0)),("threequarter",new Vector3(1,.08f,1).normalized)};
                foreach(var view in views)
                {
                    var look=new Vector3(.12f,.78f,.02f);camera.transform.position=look+view.Item2*3;camera.transform.LookAt(look);
                    camera.Render();var prior=RenderTexture.active;RenderTexture.active=rt;
                    var image=new Texture2D(1024,1024,TextureFormat.RGBA32,false);image.ReadPixels(new Rect(0,0,1024,1024),0,0);image.Apply();
                    File.WriteAllBytes(Path.Combine(ReportDir,pose+"_"+view.Item1+".png"),image.EncodeToPNG());UnityEngine.Object.DestroyImmediate(image);RenderTexture.active=prior;
                }
            }
            File.WriteAllLines(Path.Combine(ReportDir,"rig-review.txt"),details);
        }
        finally
        {
            SetPrivate(owner,"bucket",null);graph.Destroy();camera.targetTexture=null;rt.Release();UnityEngine.Object.DestroyImmediate(rt);
            foreach(var mesh in bakedMeshes)UnityEngine.Object.DestroyImmediate(mesh);
            EditorSceneManager.ClosePreviewScene(preview);
        }
        Debug.Log("FIRE BUCKET REVIEW COMPLETE (Editor pose solving, not Play Mode).");
    }

    public static void ApplyAndReview()
    {
        Apply();Validate(SceneManager.GetActiveScene());RenderReview();
    }

    public static void Validate(Scene scene)
    {
        var player=Find(scene,"PlayerRoot");var carrier=player.GetComponent<PlayerWaterBucket>();
        if(carrier==null||player.GetComponents<PlayerWaterBucket>().Length!=1)throw new InvalidOperationException("Missing/duplicate carrier.");
        var animator=player.GetComponentInChildren<Animator>();
        if(!animator.isHuman||animator.avatar==null||!animator.avatar.isValid||animator.GetComponents<BucketArmIK>().Length!=1||!animator.GetComponent<BucketArmIK>().HasGripPose)throw new InvalidOperationException("Invalid rig/arm IK/grip pose.");
        var hand=animator.GetBoneTransform(HumanBodyBones.RightHand);var hold=hand.Find("BucketHoldPoint");
        if(hold==null||hand.Cast<Transform>().Count(t=>t.name=="BucketHoldPoint")!=1||Vector3.Distance(hold.lossyScale,Vector3.one)>.001f)throw new InvalidOperationException("Invalid grip or scale compensation.");
        var so=new SerializedObject(carrier);
        foreach(var field in new[]{"incident","bucketPrefab","bucketHoldPoint","animator","armIK","effects","waterMaterial"})
            if(so.FindProperty(field).objectReferenceValue==null)throw new InvalidOperationException("Carrier missing "+field);
        var effects=(BucketWaterEffects)so.FindProperty("effects").objectReferenceValue;
        if(!effects.IsConfigured)throw new InvalidOperationException("Water/steam references missing.");
        foreach(var ps in effects.GetComponentsInChildren<ParticleSystem>(true))
        {
            if(ps.main.playOnAwake||ps.main.simulationSpace!=ParticleSystemSimulationSpace.World)throw new InvalidOperationException("Unexpected particle configuration.");
            var mat=ps.GetComponent<ParticleSystemRenderer>().sharedMaterial;
            if(mat==null||ShaderUtil.ShaderHasError(mat.shader)||mat.GetTexture("_BaseMap")==null)throw new InvalidOperationException("Particle shader/texture missing.");
        }
        var incident=Find(scene,"FireIncident").GetComponent<FireIncidentController>();var incidentSO=new SerializedObject(incident);
        var points=incidentSO.FindProperty("firePoints");if(points.arraySize!=3)throw new InvalidOperationException("Expected original three fire points.");
        for(int i=1;i<=3;i++)
        {
            var point=Find(scene,"FirePoint_0"+i);
            if(points.GetArrayElementAtIndex(i-1).objectReferenceValue!=point||point.GetComponents<FirePointInteraction>().Length!=1||!point.GetComponent<Collider>().isTrigger)throw new InvalidOperationException("Invalid fire interaction "+i);
        }
        var well=Find(scene,"WaterWell");
        if(well.GetComponents<WaterWellInteraction>().Length!=1||well.GetComponent<BoxCollider>().isTrigger)throw new InvalidOperationException("Well interaction/collider changed incorrectly.");
        var rescue=(GameObject)incidentSO.FindProperty("rescueNPC").objectReferenceValue;
        var rescueAnimator=(Animator)incidentSO.FindProperty("rescueAnimator").objectReferenceValue;
        var waypoint=(Transform)incidentSO.FindProperty("rescueWaypoint").objectReferenceValue;
        var safe=(GameObject)incidentSO.FindProperty("npcSafe").objectReferenceValue;
        if(rescue==null||rescueAnimator==null||waypoint==null||safe==null||
            !rescueAnimator.transform.IsChildOf(rescue.transform)||rescueAnimator.runtimeAnimatorController==null||
            !rescueAnimator.parameters.Any(p=>p.name=="Speed"&&p.type==AnimatorControllerParameterType.Float))
            throw new InvalidOperationException("Missing NPC rescue references or Speed animation parameter.");
        var rescueInteraction=rescue.GetComponent<FireRescueInteractable>();var rescueCollider=rescue.GetComponent<Collider>();
        if(rescueInteraction==null||rescueCollider==null||rescueCollider.isTrigger||
            new SerializedObject(rescueInteraction).FindProperty("incident").objectReferenceValue!=incident)
            throw new InvalidOperationException("NPC rescue needs its interaction and solid look collider on the same root.");
        Debug.Log("FIRE BUCKET REFERENCES VALID: rig, grip, materials, particles, well and three fire points.");
    }

    public static void Inspect()
    {
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var lines = new List<string>();
        var incident = Find(scene, "FireIncident");
        foreach (var t in incident.GetComponentsInChildren<Transform>(true))
        {
            lines.Add($"{AnimationUtility.CalculateTransformPath(t, incident.transform)} world={t.position:F4} scale={t.lossyScale:F4} active={t.gameObject.activeSelf}");
            foreach (var c in t.GetComponents<Collider>()) lines.Add($" collider={c.GetType().Name} trigger={c.isTrigger} center={c.bounds.center:F4} size={c.bounds.size:F4}");
        }
        var player = Find(scene, "PlayerRoot");
        var animator = player.GetComponentInChildren<Animator>();
        lines.Add($"Player pos={player.transform.position:F4} scale={player.transform.lossyScale:F4} animator={animator.name} humanoid={animator.isHuman} avatar={AssetDatabase.GetAssetPath(animator.avatar)}");
        if (animator.isHuman)
            foreach (var bone in new[] { HumanBodyBones.Hips, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, HumanBodyBones.RightMiddleProximal, HumanBodyBones.RightIndexProximal, HumanBodyBones.RightLittleProximal })
            {
                var t = animator.GetBoneTransform(bone);
                lines.Add($"{bone}: {t?.name} position={t?.position:F4} rotation={t?.rotation.eulerAngles:F3} scale={t?.lossyScale:F3}");
            }
        var bucket = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(BucketPath));
        try
        {
            var bounds = LocalBounds(bucket);
            lines.Add($"BUCKET bounds center={bounds.center:F5} size={bounds.size:F5} min={bounds.min:F5} max={bounds.max:F5}");
            var all = new List<Vector3>();
            foreach (var mesh in bucket.GetComponentsInChildren<MeshFilter>(true))
            {
                lines.Add($"Mesh {mesh.name} vertices={mesh.sharedMesh.vertexCount} localRotation={mesh.transform.localEulerAngles:F3} scale={mesh.transform.lossyScale:F4}");
                using var data = Mesh.AcquireReadOnlyMeshData(mesh.sharedMesh);
                using var verts = new NativeArray<Vector3>(mesh.sharedMesh.vertexCount, Allocator.Temp);
                data[0].GetVertices(verts);
                foreach (var v in verts) all.Add(bucket.transform.InverseTransformPoint(mesh.transform.TransformPoint(v)));
            }
            for (int bin=0;bin<30;bin++)
            {
                float lo=bounds.min.y+bounds.size.y*bin/30, hi=bounds.min.y+bounds.size.y*(bin+1)/30;
                var vs=all.Where(v=>v.y>=lo&&v.y<=hi).ToArray();
                if (vs.Length>0) lines.Add($"Y {lo:F5}..{hi:F5}: count={vs.Length} x={vs.Min(v=>v.x):F5}..{vs.Max(v=>v.x):F5} z={vs.Min(v=>v.z):F5}..{vs.Max(v=>v.z):F5}");
            }
        }
        finally { UnityEngine.Object.DestroyImmediate(bucket); }
        lines.Add("ANIMATIONS:");
        foreach (string path in AssetDatabase.FindAssets("t:AnimationClip",new[]{"Assets/Project/Animations/Player"}).Select(AssetDatabase.GUIDToAssetPath))
            lines.Add(path+" => "+string.Join(", ",AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Select(c=>c.name)));
        Directory.CreateDirectory(ReportDir); File.WriteAllLines(Path.Combine(ReportDir,"inspection.txt"),lines);
        Debug.Log("FIRE BUCKET INSPECTION COMPLETE");
    }
}
