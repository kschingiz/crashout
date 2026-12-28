using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class FreeFallSceneBuilder
{
    [MenuItem("Build/Create Free Fall Prototype")]
    public static void BuildMenu() => Build();

    public static string Build()
    {
        if(EditorApplication.isPlaying)throw new System.InvalidOperationException("Stop Play mode first");
        const string folder="Assets/FreeFall";
        if(!AssetDatabase.IsValidFolder(folder))AssetDatabase.CreateFolder("Assets","FreeFall");
        var darts=EditorSceneManager.OpenScene("Assets/Darts.unity",OpenSceneMode.Additive);
        var source=darts.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<StuntManager>()).Single();
        var sourceSettings=new SerializedObject(source.GetComponent<StuntDarts>());
        var board=Object.Instantiate(((Transform)sourceSettings.FindProperty("dartboard").objectReferenceValue).gameObject);
        SceneManager.MoveGameObjectToScene(board,darts);
        board.name="Free Fall dartboard";
        var bounds=board.GetComponentsInChildren<Renderer>().Where(r=>r is MeshRenderer).Select(r=>r.bounds).ToArray();
        float radius=bounds.Max(b=>Mathf.Max(Mathf.Abs(b.max.x-board.transform.position.x),Mathf.Abs(b.min.x-board.transform.position.x)));
        foreach(var tile in board.GetComponentsInChildren<DartTile>())
        {
            float distance=Vector2.Distance(new Vector2(tile.GetComponent<Renderer>().bounds.center.x,tile.GetComponent<Renderer>().bounds.center.y),new Vector2(board.transform.position.x,board.transform.position.y));
            var settings=new SerializedObject(tile);settings.FindProperty("points").intValue=distance<radius*.12f?500:distance<radius*.45f?200:100;settings.ApplyModifiedPropertiesWithoutUndo();
        }
        foreach(var shape in board.GetComponentsInChildren<Collider>())if(!shape.GetComponentInParent<DartTile>())shape.enabled=false;
        foreach(var filter in board.GetComponentsInChildren<MeshFilter>().ToArray())if(filter.sharedMesh&&filter.sharedMesh.name=="Cube"&&!filter.GetComponent<DartTile>())Object.DestroyImmediate(filter.gameObject);
        board.transform.position=Vector3.zero;board.transform.rotation=Quaternion.Euler(90,0,0);board.transform.localScale*=5.5f/radius;
        var boardObstacle=board.AddComponent<FreeFallObstacle>();
        SetObstacle(boardObstacle,FreeFallObstacle.Type.Dartboard,board.GetComponentsInChildren<DartTile>().Select(t=>t.GetComponent<Rigidbody>()).ToArray());
        ImpactSurface.Set(board,ImpactMaterial.Wood);ImpactSurfaceAuthoring.LabelHierarchy(board);
        var boardPrefab=PrefabUtility.SaveAsPrefabAsset(board,folder+"/Dartboard.prefab");
        Object.DestroyImmediate(board);EditorSceneManager.CloseScene(darts,true);

        var scene=EditorSceneManager.OpenScene("Assets/RingOfFire.unity");
        EditorSceneManager.SaveScene(scene,"Assets/FreeFall.unity");
        var game=Object.FindAnyObjectByType<StuntManager>();var state=new SerializedObject(game);var inherited=game.GetComponent<StuntRingOfFire>();var eventState=new SerializedObject(inherited);
        ((LineRenderer)state.FindProperty("arc").objectReferenceValue).transform.SetParent(game.transform,true);
        var first=(LineRenderer)eventState.FindProperty("ringRims").GetArrayElementAtIndex(0).objectReferenceValue;
        var ring=Object.Instantiate(first.gameObject);ring.name="Free Fall ring";
        foreach(Transform child in ring.transform.Cast<Transform>().ToArray())if(!child.GetComponent<ParticleSystem>())Object.DestroyImmediate(child.gameObject);
        ring.transform.SetPositionAndRotation(Vector3.zero,Quaternion.Euler(90,0,0));
        var ringBody=ring.AddComponent<Rigidbody>();ringBody.isKinematic=true;ringBody.useGravity=false;
        SetObstacle(ring.AddComponent<FreeFallObstacle>(),FreeFallObstacle.Type.Ring,System.Array.Empty<Rigidbody>());
        ImpactSurface.Set(ring,ImpactMaterial.Metal);
        var ringPrefab=PrefabUtility.SaveAsPrefabAsset(ring,folder+"/Ring.prefab");Object.DestroyImmediate(ring);
        var wood=AssetDatabase.LoadAssetAtPath<Material>("Assets/RPG_FPS_game_assets_industrial/Boxes/Wooden_box_v1/Source/Wooden_box_v1.mat");
        var crate=GameObject.CreatePrimitive(PrimitiveType.Cube);crate.name="Free Fall crate";crate.GetComponent<Renderer>().sharedMaterial=wood;
        const string meshPath=folder+"/Crate mesh.asset";
        var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
        if(!mesh)
        {
            var model=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/RPG_FPS_game_assets_industrial/Boxes/Wooden_box_v1/Wooden_box_v1_LD1square.prefab");
            mesh=Object.Instantiate(model.GetComponentInChildren<MeshFilter>().sharedMesh);mesh.name="Free Fall wood crate";
            var vertices=mesh.vertices;var crateBounds=mesh.bounds;
            for(int i=0;i<vertices.Length;i++)vertices[i]=new Vector3((vertices[i].x-crateBounds.center.x)/crateBounds.size.x,(vertices[i].y-crateBounds.center.y)/crateBounds.size.y,(vertices[i].z-crateBounds.center.z)/crateBounds.size.z);
            mesh.vertices=vertices;mesh.RecalculateBounds();mesh.RecalculateNormals();AssetDatabase.CreateAsset(mesh,meshPath);
        }
        crate.GetComponent<MeshFilter>().sharedMesh=mesh;
        crate.transform.localScale=Vector3.one*2.4f;
        var pieces=new Rigidbody[8];int index=0;
        for(int x=-1;x<=1;x+=2)for(int y=-1;y<=1;y+=2)for(int z=-1;z<=1;z+=2)
        {
            var piece=GameObject.CreatePrimitive(PrimitiveType.Cube);piece.name="Broken wood";piece.transform.SetParent(crate.transform,false);
            piece.transform.localPosition=new Vector3(x,y,z)*.25f;piece.transform.localScale=Vector3.one*.46f;
            piece.GetComponent<Renderer>().sharedMaterial=wood;piece.GetComponent<Collider>().enabled=false;
            var body=piece.AddComponent<Rigidbody>();body.isKinematic=true;body.mass=.5f;pieces[index++]=body;piece.SetActive(false);
        }
        SetObstacle(crate.AddComponent<FreeFallObstacle>(),FreeFallObstacle.Type.Crate,pieces);
        ImpactSurface.Set(crate,ImpactMaterial.Wood);
        var cratePrefab=PrefabUtility.SaveAsPrefabAsset(crate,folder+"/Crate.prefab");Object.DestroyImmediate(crate);
        var floor=(BoxCollider)state.FindProperty("runwayFloor").objectReferenceValue;
        var landing=(Transform)eventState.FindProperty("landingTarget").objectReferenceValue;
        var car=(Transform)state.FindProperty("car").objectReferenceValue;
        foreach(var root in scene.GetRootGameObjects())
        {
            if(root.name=="Industrial Dockyard"||root.name=="Sun"||root.name=="Chase Camera"||game.transform.IsChildOf(root.transform)||car.IsChildOf(root.transform)||landing.IsChildOf(root.transform))continue;
            if(floor.transform.IsChildOf(root.transform))
            {
                foreach(Transform child in root.transform.Cast<Transform>().ToArray())if(child!=floor.transform&&!floor.transform.IsChildOf(child))Object.DestroyImmediate(child.gameObject);
            }
            else Object.DestroyImmediate(root);
        }
        var props=new GameObject("Free Fall dock props").transform;
        var container=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<MeshRenderer>(true)).FirstOrDefault(r=>r.name.Contains("Cargo_container")&&r.GetComponent<MeshFilter>());
        if(container)
        {
            foreach(int side in new[]{-1,1})for(int i=0;i<3;i++)
            {
                var copy=Object.Instantiate(container.gameObject,props);copy.name="Dock cargo";copy.SetActive(true);
                copy.transform.localScale=container.transform.lossyScale;copy.transform.SetPositionAndRotation(new Vector3(side*48f,0,-35f+i*30f),Quaternion.Euler(0,side<0?90:0,0));
                var renderer=copy.GetComponent<Renderer>();copy.transform.position+=Vector3.up*(-renderer.bounds.min.y);
                foreach(var shape in copy.GetComponents<Collider>())shape.enabled=true;
            }
        }
        floor.transform.SetPositionAndRotation(new Vector3(0,-.5f,0),Quaternion.identity);floor.transform.localScale=new Vector3(160,1,160);
        landing.position=new Vector3(0,.03f,0);landing.localScale=Vector3.one;
        var outer=GameObject.CreatePrimitive(PrimitiveType.Cylinder);outer.name="Landing outer band";
        outer.transform.SetParent(landing,false);outer.transform.localPosition=new Vector3(0,-.02f,0);outer.transform.localScale=new Vector3(30,.005f,30);
        outer.GetComponent<Renderer>().sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/BowlingMaterials/Steel.mat");Object.DestroyImmediate(outer.GetComponent<Collider>());
        var course=new GameObject("Free Fall course").AddComponent<FreeFallCourse>();var courseSettings=new SerializedObject(course);
        courseSettings.FindProperty("ringPrefab").objectReferenceValue=ringPrefab;courseSettings.FindProperty("dartPrefab").objectReferenceValue=boardPrefab;
        courseSettings.FindProperty("cratePrefab").objectReferenceValue=cratePrefab;courseSettings.FindProperty("target").objectReferenceValue=landing;courseSettings.ApplyModifiedPropertiesWithoutUndo();
        Object.DestroyImmediate(inherited);
        var stuntState=new SerializedObject(game.gameObject.AddComponent<StuntFreeFall>());
        stuntState.FindProperty("freeFall").objectReferenceValue=course;stuntState.ApplyModifiedPropertiesWithoutUndo();
        state.Update();
        foreach(string field in new[]{"breakableCrates","crateSkins","glassChips"})state.FindProperty(field).arraySize=0;
        state.ApplyModifiedPropertiesWithoutUndo();
        RenderSettings.fogStartDistance=600f;RenderSettings.fogEndDistance=4000f;
        var camera=(Camera)state.FindProperty("cam").objectReferenceValue;camera.farClipPlane=5000f;
        RoadBlockAuthoring.Apply(scene);
        ImpactSurfaceAuthoring.LabelScene(scene);
        EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
        var scenes=EditorBuildSettings.scenes.ToList();if(!scenes.Any(s=>s.path=="Assets/FreeFall.unity"))scenes.Add(new EditorBuildSettingsScene("Assets/FreeFall.unity",true));EditorBuildSettings.scenes=scenes.ToArray();
        AssetDatabase.SaveAssets();return "Created Free Fall scene, three obstacle prefabs, landing pad and build entry";
    }
    static void SetObstacle(FreeFallObstacle obstacle,FreeFallObstacle.Type kind,Rigidbody[] pieces)
    {
        var state=new SerializedObject(obstacle);state.FindProperty("kind").enumValueIndex=(int)kind;var array=state.FindProperty("pieces");array.arraySize=pieces.Length;
        for(int i=0;i<pieces.Length;i++)array.GetArrayElementAtIndex(i).objectReferenceValue=pieces[i];state.ApplyModifiedPropertiesWithoutUndo();
    }
}
