using System;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class FootballSceneBuilder
{
    static Transform root;
    static Material white, gold, cyan, navy, red, grass;

    [MenuItem("Build/Create Football Scene")]
    public static void Build()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Exit Play mode before building the scene.");
        if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty)
            throw new InvalidOperationException("Save the current scene before building Football.");
        var scene = EditorSceneManager.OpenScene("Assets/LongJump.unity");
        EditorSceneManager.SaveScene(scene, "Assets/Football.unity");
        var game = UnityEngine.Object.FindFirstObjectByType<StuntBowling>();
        var settings = new SerializedObject(game);
        Transform lip = (Transform)settings.FindProperty("distanceOrigin").objectReferenceValue;
        var floor = (BoxCollider)settings.FindProperty("runwayFloor").objectReferenceValue;
        float ground = floor.bounds.max.y;
        var roadScale = floor.transform.localScale;
        roadScale.x *= 60f / Mathf.Abs(floor.transform.lossyScale.x);
        floor.transform.localScale = roadScale;
        var floorSize=floor.size;
        floorSize.x=1f;
        floor.size=floorSize;
        root = new GameObject("Football goal installation").transform;
        root.position = new Vector3(0, ground, lip.position.z + 240f);
        root.localScale = Vector3.one * 1.5f;
        var course = root.gameObject.AddComponent<FootballCourse>();
        settings.FindProperty("football").objectReferenceValue = course;
        var fence = (Transform)settings.FindProperty("fence").objectReferenceValue;
        fence.position = root.position - Vector3.forward * 150f;
        fence.gameObject.SetActive(true);
        foreach (var collider in fence.GetComponentsInChildren<Collider>()) collider.enabled = true;
        var ramp = GameObject.Find("Steel kicker");
        if (ramp) UnityEngine.Object.DestroyImmediate(ramp);
        foreach (var barrier in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
            if (barrier.name is "Left Arena Barrier" or "Right Arena Barrier")
                barrier.position = new Vector3(Mathf.Sign(barrier.position.x) * 30f, barrier.position.y, barrier.position.z);
        settings.ApplyModifiedPropertiesWithoutUndo();
        var pins=settings.FindProperty("pins");
        for(int i=0;i<pins.arraySize;i++)
        {
            var pin=(Rigidbody)pins.GetArrayElementAtIndex(i).objectReferenceValue;
            if(pin) pin.gameObject.SetActive(false);
        }
        settings.Update();
        settings.FindProperty("pins").arraySize = 0;
        settings.ApplyModifiedPropertiesWithoutUndo();
        // Retain the dockyard environment without the long-jump markings.
        foreach (var text in UnityEngine.Object.FindObjectsByType<TextMeshPro>(FindObjectsSortMode.None))
            if (text.text.Trim().EndsWith(" m")) text.gameObject.SetActive(false);
        foreach (var t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
            if (t.name.EndsWith(" m line")) t.gameObject.SetActive(false);
        if (!AssetDatabase.IsValidFolder("Assets/FootballMaterials")) AssetDatabase.CreateFolder("Assets", "FootballMaterials");
        white = Mat("Goal enamel", new Color(.9f,.91f,.82f));
        gold = Mat("Top corner gold", new Color(1f,.64f,.08f));
        cyan = Mat("Bottom corner blue", new Color(.15f,.7f,.9f));
        navy = Mat("Sign navy", new Color(.045f,.085f,.12f));
        red = Mat("Defender jersey", new Color(.76f,.12f,.075f));
        grass = Mat("Pitch green", new Color(.11f,.25f,.16f));
        const string wallPath = "Assets/FootballMaterials/Backstop concrete.mat";
        var wallMaterial = AssetDatabase.LoadAssetAtPath<Material>(wallPath);
        if (!wallMaterial)
        {
            wallMaterial = new Material(AssetDatabase.LoadAssetAtPath<Material>("Assets/BowlingMaterials/Dock retaining wall.mat"));
            AssetDatabase.CreateAsset(wallMaterial, wallPath);
        }
        wallMaterial.color = new Color(.58f, .64f, .67f);
        wallMaterial.mainTextureScale = new Vector2(10f, 7f);
        wallMaterial.SetTextureScale("_BumpMap", new Vector2(10f, 7f));
        EditorUtility.SetDirty(wallMaterial);
        Box("Miss backstop", new Vector3(0,15,14), new Vector3(40,30,1), wallMaterial);
        Box("Backstop top cap", new Vector3(0,30,14), new Vector3(40,.3f,1.3f), navy);
        for (int i=-2; i<=2; i++)
            Box("Backstop support", new Vector3(i*9.5f,15,13.4f), new Vector3(.3f,30,.4f), navy);
        Box("Pitch", new Vector3(0,.025f,-25), new Vector3(38,.05f,66), grass, false);
        Box("Goal line", new Vector3(0,.07f,0), new Vector3(31,.06f,.16f), white, false);
        foreach (int side in new[]{-1,1})
        {
            Box("Touchline", new Vector3(side*18,.07f,-25), new Vector3(.12f,.06f,66), white, false);
            Box("Penalty area", new Vector3(side*14,.075f,-9), new Vector3(.12f,.06f,18), white, false);
            Box("Upright", new Vector3(side*15.3f,8,0), new Vector3(.6f,16.6f,.6f), white);
            Box("Rear upright", new Vector3(side*15.3f,8,6), new Vector3(.3f,16.3f,.3f), white);
            Box("Side net catch", new Vector3(side*15.5f,8,3), new Vector3(.1f,16,6), navy).GetComponent<Renderer>().enabled = false;
        }
        Box("Penalty box line", new Vector3(0,.075f,-18), new Vector3(28,.06f,.12f), white, false);
        Box("Crossbar", new Vector3(0,16.3f,0), new Vector3(31.2f,.6f,.6f), white);
        Box("Rear crossbar", new Vector3(0,16.2f,6), new Vector3(31,.25f,.25f), white);
        Box("Net catch", new Vector3(0,8,6.1f), new Vector3(31,16,.16f), navy).GetComponent<Renderer>().enabled = false;
        Box("Net roof catch", new Vector3(0,16.5f,3), new Vector3(31,.12f,6), navy).GetComponent<Renderer>().enabled = false;
        // Visible mesh grid and separate collision planes keep the net cheap on mobile.
        for (float x=-15; x<=15; x+=.75f)
        {
            Box("Back net vertical", new Vector3(x,8,6), new Vector3(.045f,16,.045f), white, false);
            Box("Roof net", new Vector3(x,16,3), new Vector3(.045f,.045f,6), white, false);
        }
        for (float y=.75f; y<=16; y+=.75f)
        {
            Box("Back net horizontal", new Vector3(0,y,6), new Vector3(30,.045f,.045f), white, false);
            foreach(int side in new[]{-1,1}) Box("Side net horizontal", new Vector3(side*15,y,3), new Vector3(.045f,.045f,6), white, false);
        }
        for(float z=0;z<=6;z+=.75f)
            foreach(int side in new[]{-1,1}) Box("Side net vertical", new Vector3(side*15,8,z), new Vector3(.045f,16,.045f), white, false);
        CombineNet();
        var targets = new Renderer[4];
        for(int i=0;i<4;i++)
        {
            bool top=i>=2; float x=i%2==0 ? -12 : 12, y=top?13.5f:2.5f;
            Material color=top?gold:cyan;
            var target = new GameObject("Corner target").AddComponent<LineRenderer>();
            target.transform.SetParent(root,false);
            target.useWorldSpace=false; target.loop=true; target.positionCount=4; target.widthMultiplier=.2f;
            target.sharedMaterial=color;
            target.SetPositions(new[]{new Vector3(x-3,y-2.5f,-.1f),new Vector3(x+3,y-2.5f,-.1f),
                new Vector3(x+3,y+2.5f,-.1f),new Vector3(x-3,y+2.5f,-.1f)});
            targets[i]=target;
            Text(top?"300":"200",new Vector3(x,y,-.22f),2.4f,color.color);
        }
        var courseSettings=new SerializedObject(course);
        var array=courseSettings.FindProperty("targets"); array.arraySize=4;
        for(int i=0;i<4;i++) array.GetArrayElementAtIndex(i).objectReferenceValue=targets[i];
        courseSettings.ApplyModifiedPropertiesWithoutUndo();
        for(int i=0;i<3;i++) Defender(new Vector3((i-1)*8,0,-4-i*2),i+2);
        EditorSceneManager.SaveScene(scene);
        var scenes=EditorBuildSettings.scenes.ToList();
        if(!scenes.Any(s=>s.path=="Assets/Football.unity")) scenes.Add(new EditorBuildSettingsScene("Assets/Football.unity",true));
        EditorBuildSettings.scenes=scenes.ToArray();
        AssetDatabase.SaveAssets();
        CreatePreview();
        EditorSceneManager.SaveScene(scene);
        Verify();
        Debug.Log("Football scene created and scoring checks passed.");
    }

    static void CombineNet()
    {
        var parts=root.GetComponentsInChildren<MeshFilter>().Where(part=>part.name.Contains(" net") && part.GetComponent<Renderer>().enabled).ToArray();
        var mesh=AssetDatabase.LoadAssetAtPath<Mesh>("Assets/FootballMaterials/Goal net.asset");
        if(!mesh) { mesh=new Mesh {name="Football net weave"}; AssetDatabase.CreateAsset(mesh,"Assets/FootballMaterials/Goal net.asset"); }
        mesh.Clear();
        mesh.CombineMeshes(parts.Select(part=>new CombineInstance {mesh=part.sharedMesh,transform=root.worldToLocalMatrix*part.transform.localToWorldMatrix}).ToArray());
        EditorUtility.SetDirty(mesh);
        var net=new GameObject("Goal net weave",typeof(MeshFilter),typeof(MeshRenderer));
        net.transform.SetParent(root,false);net.GetComponent<MeshFilter>().sharedMesh=mesh;
        net.GetComponent<Renderer>().sharedMaterial=white;
        foreach(var part in parts) UnityEngine.Object.DestroyImmediate(part.gameObject);
    }

    static void CreatePreview()
    {
        var camera = new GameObject("Football preview camera").AddComponent<Camera>();
        camera.transform.position = root.TransformPoint(new Vector3(-3,13,-57));
        camera.transform.LookAt(root.TransformPoint(new Vector3(0,8,0)));
        camera.fieldOfView=60f;
        var target=new RenderTexture(420,800,24);
        var previous=RenderTexture.active;
        var image=new Texture2D(420,800,TextureFormat.RGB24,false);
        try
        {
            camera.targetTexture=target;
            camera.Render(); camera.Render();
            RenderTexture.active=target;
            image.ReadPixels(new Rect(0,0,420,800),0,0); image.Apply();
            const string path="Assets/Resources/StuntMenu/Event5.png";
            System.IO.File.WriteAllBytes(path,image.EncodeToPNG());
            AssetDatabase.ImportAsset(path);
            var importer=(TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType=TextureImporterType.Sprite;
            importer.spriteImportMode=SpriteImportMode.Single;
            importer.SaveAndReimport();
        }
        finally
        {
            RenderTexture.active=previous;
            camera.targetTexture=null;
            UnityEngine.Object.DestroyImmediate(camera.gameObject);
            UnityEngine.Object.DestroyImmediate(image);
            target.Release(); UnityEngine.Object.DestroyImmediate(target);
        }
    }

    static Material Mat(string name, Color color)
    {
        string path="Assets/FootballMaterials/"+name+".mat";
        var material=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(!material) { material=new Material(Shader.Find("Standard")); AssetDatabase.CreateAsset(material,path); }
        material.shader=Shader.Find(name.Contains("corner") ? "Unlit/Color" : "Standard");
        material.color=color;
        if(material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness",.25f);
        EditorUtility.SetDirty(material);
        return material;
    }
    static GameObject Box(string name,Vector3 position,Vector3 size,Material material,bool solid=true)
    {
        var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=name;
        go.transform.SetParent(root,false);go.transform.localPosition=position;go.transform.localScale=size;
        go.GetComponent<Renderer>().sharedMaterial=material;
        if(!solid) UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
        return go;
    }
    static void Text(string value,Vector3 position,float size,Color color)
    {
        var text=new GameObject(value,typeof(TextMeshPro)).GetComponent<TextMeshPro>();
        text.transform.SetParent(root,false);text.transform.localPosition=position;
        text.text=value;text.fontSize=size*10f;text.fontStyle=FontStyles.Bold|FontStyles.Italic;
        text.color=color;text.alignment=TextAlignmentOptions.Center;text.rectTransform.sizeDelta=new Vector2(32,3);
    }
    static void Defender(Vector3 position,int number)
    {
        Transform courseRoot = root;
        root = new GameObject("Defender " + number).transform;
        root.SetParent(courseRoot, false);
        root.localPosition = position;
        root.localScale = new Vector3(1f, 2.5f, 1f);
        position = Vector3.zero;
        Box("Defender base",position+new Vector3(0,.2f,0),new Vector3(4,.4f,2),navy);
        Box("Defender jersey",position+new Vector3(0,3.7f,0),new Vector3(2.6f,3.3f,1.1f),red);
        Box("Defender shorts",position+new Vector3(0,2.1f,0),new Vector3(2.6f,.8f,1.1f),navy);
        foreach(int side in new[]{-1,1})
        {
            Box("Defender leg",position+new Vector3(side*.75f,1.1f,0),new Vector3(.65f,1.8f,.8f),white);
            Box("Defender arm",position+new Vector3(side*2,4.3f,0),new Vector3(1.6f,.8f,.8f),red);
        }
        var head=GameObject.CreatePrimitive(PrimitiveType.Sphere);head.name="Defender head";
        head.transform.SetParent(root,false);head.transform.localPosition=position+new Vector3(0,6,0);head.transform.localScale=Vector3.one*1.6f;
        head.GetComponent<Renderer>().sharedMaterial=white;
        UnityEngine.Object.DestroyImmediate(head.GetComponent<SphereCollider>());
        var headCollider = head.AddComponent<CapsuleCollider>();
        headCollider.height = 1f;
        headCollider.radius = .5f;
        Text(number.ToString(),position+new Vector3(0,3.8f,-.58f),1.7f,white.color);
        var body = root.gameObject.AddComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        root.gameObject.AddComponent<FootballDefender>();
        root = courseRoot;
    }
    [MenuItem("Build/Verify Football Scoring")]
    public static void Verify()
    {
        void Check(bool value,string label) { if(!value) throw new Exception("Football check failed: "+label); }
        Check(FootballCourse.PointsAt(new Vector3(0,8,0))==100,"centre");
        foreach(int side in new[]{-1,1})
        {
            Check(FootballCourse.PointsAt(new Vector3(side*12,2,0))==200,"bottom corner");
            Check(FootballCourse.PointsAt(new Vector3(side*12,13,0))==300,"top corner");
        }
        Check(FootballCourse.PointsAt(new Vector3(16,8,0))==0,"wide");
        Check(FootballCourse.PointsAt(new Vector3(0,17,0))==0,"over");
        Check(FootballCourse.PointsAt(new Vector3(0,0,0))==0,"ground boundary");
        var go=new GameObject("Scoring check");var course=go.AddComponent<FootballCourse>();
        try
        {
            Check(!course.CheckPassage(new Vector3(0,8,2),new Vector3(0,8,-2)),"reverse entry");
            Check(course.CheckPassage(new Vector3(-12,13,-10),new Vector3(-12,13,10)),"fast crossing");
            Check(course.Points==300,"crossing points");
            Check(!course.CheckPassage(new Vector3(0,8,-2),new Vector3(0,8,2)),"single award");
        }
        finally { UnityEngine.Object.DestroyImmediate(go); }
    }
}
