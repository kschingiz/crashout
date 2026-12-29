using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class FreeFallSceneBuilder
{
    [MenuItem("Build/Rebuild Free Fall")]
    public static void BuildMenu() => Build();

    public static string Build()
    {
        if (EditorApplication.isPlaying || UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty)
            throw new InvalidOperationException("Save scene edits and stop Play Mode before rebuilding.");
        var ringPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/FreeFall/Ring.prefab");
        var boardPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/FreeFall/Dartboard.prefab");
        var cratePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/FreeFall/Crate.prefab");
        if (!ringPrefab || !boardPrefab || !cratePrefab) throw new InvalidOperationException("Free Fall obstacle prefabs are missing.");
        var scene = EditorSceneManager.OpenScene("Assets/RingOfFire.unity");
        EditorSceneManager.SaveScene(scene, "Assets/FreeFall.unity");
        var game = UnityEngine.Object.FindAnyObjectByType<StuntManager>();
        var state = new SerializedObject(game);
        ((LineRenderer)state.FindProperty("arc").objectReferenceValue).transform.SetParent(game.transform, true);
        var previous = game.GetComponent<StuntRingOfFire>();
        var old = new SerializedObject(previous);
        var sourceRings = old.FindProperty("ringRims");
        var landing = (Transform)old.FindProperty("landingTarget").objectReferenceValue;
        var deck = (BoxCollider)old.FindProperty("landingDeck").objectReferenceValue;
        var floor = (BoxCollider)state.FindProperty("runwayFloor").objectReferenceValue;
        var fence = (Transform)state.FindProperty("fence").objectReferenceValue;
        var car = (Transform)state.FindProperty("car").objectReferenceValue;
        var back = (Transform)state.FindProperty("backLimit").objectReferenceValue;
        var root = new GameObject("Free Fall course").transform;
        var course = root.gameObject.AddComponent<FreeFallCourse>();
        var platform = new GameObject("Sky launch platform").transform;
        ImpactSurface.Set(platform.gameObject, ImpactMaterial.Concrete);
        floor.transform.SetParent(platform, true);
        floor.transform.SetPositionAndRotation(new Vector3(0f, FreeFallCourse.SpawnHeight - .25f, -77.5f), Quaternion.identity);
        floor.transform.localScale = new Vector3(28f, .5f, 185f);
        fence.SetParent(platform, true);
        fence.position = new Vector3(0f, FreeFallCourse.SpawnHeight + 2.4f, 12f);
        back.SetParent(platform, true);
        back.position = new Vector3(0f, FreeFallCourse.SpawnHeight, -162f);
        car.SetPositionAndRotation(course.SpawnPoint, Quaternion.identity);
        var ramp = GameObject.CreatePrimitive(PrimitiveType.Cube);
        ramp.name = "Steel kicker"; ramp.transform.SetParent(platform, true);
        ramp.transform.SetPositionAndRotation(new Vector3(0f, FreeFallCourse.SpawnHeight + 1f, 2f), Quaternion.Euler(-8f, 0f, 0f));
        ramp.transform.localScale = new Vector3(28f, .5f, 20f);
        ramp.GetComponent<Renderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/BowlingMaterials/Steel.mat");
        ImpactSurface.Set(ramp, ImpactMaterial.Metal);

        var intro = new FreeFallObstacle[7];
        var oldRingRoot = ((LineRenderer)sourceRings.GetArrayElementAtIndex(0).objectReferenceValue).transform.parent;
        for (int i = 0; i < intro.Length; i++)
        {
            var rim = (LineRenderer)sourceRings.GetArrayElementAtIndex(i).objectReferenceValue;
            rim.transform.SetParent(root, true);
            foreach (Transform child in rim.transform.Cast<Transform>().ToArray())
                if (!child.GetComponent<ParticleSystem>() && child.name != "Ring glow") UnityEngine.Object.DestroyImmediate(child.gameObject);
            rim.transform.position += Vector3.up * (FreeFallCourse.SpawnHeight + 2.4f);
            rim.name = "Launch fire ring " + (i + 1);
            var body = rim.gameObject.AddComponent<Rigidbody>();
            body.isKinematic = true; body.useGravity = false;
            intro[i] = rim.gameObject.AddComponent<FreeFallObstacle>();
            var obstacle = new SerializedObject(intro[i]);
            obstacle.FindProperty("kind").enumValueIndex = (int)FreeFallObstacle.Type.Ring;
            obstacle.FindProperty("pieces").arraySize = 0;
            obstacle.ApplyModifiedPropertiesWithoutUndo();
        }
        UnityEngine.Object.DestroyImmediate(oldRingRoot.gameObject);
        foreach (var name in new[] { "Distance origin", "High Jump course", "End wall steel frame", "Downhill approach" })
        {
            var item = GameObject.Find(name);
            if (item && !floor.transform.IsChildOf(item.transform)) UnityEngine.Object.DestroyImmediate(item);
        }
        landing.position = new Vector3(0f, .03f, 203f);
        deck.transform.SetPositionAndRotation(new Vector3(0f, -.5f, 203f), Quaternion.identity);
        deck.transform.localScale = new Vector3(120f, 1f, 160f);
        deck.name = "Free Fall landing deck";
        ImpactSurface.Set(deck.gameObject, ImpactMaterial.Concrete);
        var outer = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        outer.name = "Landing outer band";
        outer.transform.SetParent(landing, false);
        outer.transform.localPosition = new Vector3(0f, -.02f, 0f);
        outer.transform.localScale = new Vector3(30f, .005f, 30f);
        outer.GetComponent<Renderer>().sharedMaterial = ramp.GetComponent<Renderer>().sharedMaterial;
        UnityEngine.Object.DestroyImmediate(outer.GetComponent<Collider>());

        var settings = new SerializedObject(course);
        settings.FindProperty("ringPrefab").objectReferenceValue = ringPrefab;
        settings.FindProperty("dartPrefab").objectReferenceValue = boardPrefab;
        settings.FindProperty("cratePrefab").objectReferenceValue = cratePrefab;
        settings.FindProperty("target").objectReferenceValue = landing;
        settings.FindProperty("landingDeck").objectReferenceValue = deck;
        var hoops = settings.FindProperty("launchRings"); hoops.arraySize = intro.Length;
        for (int i = 0; i < intro.Length; i++) hoops.GetArrayElementAtIndex(i).objectReferenceValue = intro[i];
        settings.ApplyModifiedPropertiesWithoutUndo();
        UnityEngine.Object.DestroyImmediate(previous);
        var eventSettings = new SerializedObject(game.gameObject.AddComponent<StuntFreeFall>());
        eventSettings.FindProperty("freeFall").objectReferenceValue = course;
        eventSettings.ApplyModifiedPropertiesWithoutUndo();
        state.Update();
        foreach (string field in new[] { "breakableCrates", "crateSkins" }) state.FindProperty(field).arraySize = 0;
        state.ApplyModifiedPropertiesWithoutUndo();
        RoadBlockAuthoring.Apply(scene);
        settings.Update();
        var landingPlatform = new GameObject("Free Fall landing platform").transform;
        deck.transform.SetParent(landingPlatform, true);
        landing.SetParent(landingPlatform, true);
        foreach (Transform row in GameObject.Find(RoadBlockAuthoring.RootName).transform.Cast<Transform>().ToArray())
            if (row.name.Contains("landing-deck")) row.SetParent(landingPlatform, true);
        foreach (var item in landingPlatform.GetComponentsInChildren<Transform>(true))
            GameObjectUtility.SetStaticEditorFlags(item.gameObject, 0);
        settings.FindProperty("landingPlatform").objectReferenceValue = landingPlatform;
        settings.ApplyModifiedPropertiesWithoutUndo();
        RenderSettings.fogStartDistance = 600f; RenderSettings.fogEndDistance = 4000f;
        var camera = (Camera)state.FindProperty("cam").objectReferenceValue;
        camera.farClipPlane = 5000f; camera.nearClipPlane = .12f;
        ImpactSurfaceAuthoring.LabelScene(scene);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        var scenes = EditorBuildSettings.scenes.ToList();
        if (!scenes.Any(s => s.path == "Assets/FreeFall.unity")) scenes.Add(new EditorBuildSettingsScene("Assets/FreeFall.unity", true));
        else scenes = scenes.Select(s => s.path == "Assets/FreeFall.unity" ? new EditorBuildSettingsScene(s.path, true) : s).ToList();
        EditorBuildSettings.scenes = scenes.ToArray();
        AssetDatabase.SaveAssets();
        return "Free Fall rebuilt: 2280m sky ramp, seven launch rings, 18 randomized descent targets and landing bullseye";
    }
}
