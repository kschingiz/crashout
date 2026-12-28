using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class FireRingSceneBuilder
{
    [MenuItem("Build/Rebuild Fire Ring Course")]
    public static void Build()
    {
        if (EditorApplication.isPlaying || UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty)
            throw new InvalidOperationException("Save the scene and exit Play mode before rebuilding.");
        var scene = EditorSceneManager.OpenScene("Assets/RingOfFire.unity");
        var settings = new SerializedObject(UnityEngine.Object.FindFirstObjectByType<StuntManager>());
        var eventSettings = new SerializedObject(UnityEngine.Object.FindFirstObjectByType<StuntRingOfFire>());
        var rims = eventSettings.FindProperty("ringRims");
        var first = (LineRenderer)rims.GetArrayElementAtIndex(0).objectReferenceValue;
        var steel = first.transform.Find("Ring arm").GetComponent<Renderer>().sharedMaterial;
        var template = UnityEngine.Object.Instantiate(first.gameObject);
        template.name = "Ring template";
        foreach (Transform child in template.transform.Cast<Transform>().ToArray())
            if (!child.GetComponent<ParticleSystem>()) UnityEngine.Object.DestroyImmediate(child.gameObject);
        UnityEngine.Object.DestroyImmediate(first.transform.parent.gameObject);
        foreach (var name in new[] { "Elevated launch platform", "Downhill approach", "Steel kicker" })
        {
            var old = GameObject.Find(name);
            if (old) UnityEngine.Object.DestroyImmediate(old);
        }

        var floor = (BoxCollider)settings.FindProperty("runwayFloor").objectReferenceValue;
        floor.transform.position = new Vector3(0, -.25f, 20);
        floor.transform.localScale = new Vector3(28, .5f, 380);
        var crates = settings.FindProperty("breakableCrates");
        for (int i = 0; i < crates.arraySize; i++)
        {
            var crate = (BoxCollider)crates.GetArrayElementAtIndex(i).objectReferenceValue;
            crate.transform.rotation = Quaternion.identity;
            Physics.SyncTransforms();
            crate.transform.position += Vector3.up * (floor.bounds.max.y - crate.bounds.min.y);
        }
        foreach (var t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (t.name.StartsWith("Center Stripe", StringComparison.Ordinal))
            {
                t.position = new Vector3(t.position.x, .025f, t.position.z);
                t.rotation = Quaternion.identity;
            }
            if (t.name.EndsWith(" m", StringComparison.Ordinal) || t.name.EndsWith(" m line", StringComparison.Ordinal))
                t.gameObject.SetActive(false);
            if (t.name is "Left Arena Barrier" or "Right Arena Barrier")
            {
                t.position = new Vector3(t.position.x, t.position.y, 20);
                t.localScale = new Vector3(1.1f, 2.2f, 380);
            }
            if (t.name == "Backstop Arena Barrier")
            {
                t.gameObject.SetActive(true);
                t.position = new Vector3(0, 8, 209.45f);
                t.localScale = new Vector3(28, 16, 1.1f);
                const string path = "Assets/BowlingMaterials/Fire Ring backstop.mat";
                var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (!material)
                {
                    material = new Material(AssetDatabase.LoadAssetAtPath<Material>("Assets/BowlingMaterials/Dock retaining wall.mat"));
                    material.mainTextureScale = new Vector2(6, 3);
                    material.SetTextureScale("_BumpMap", new Vector2(6, 3));
                    AssetDatabase.CreateAsset(material, path);
                }
                t.GetComponent<Renderer>().sharedMaterial = material;
            }
            if (t.name == "Start Arena Barrier") t.position = new Vector3(0, 1.1f, -169.45f);
        }
        var car = (Transform)settings.FindProperty("car").objectReferenceValue;
        car.SetPositionAndRotation(new Vector3(0, .8f, -132), Quaternion.identity);
        var fence = (Transform)settings.FindProperty("fence").objectReferenceValue;
        fence.position = new Vector3(0, 0, 12);
        fence.gameObject.SetActive(true);
        foreach (var collider in fence.GetComponentsInChildren<Collider>(true)) collider.enabled = true;
        var origin = (Transform)eventSettings.FindProperty("distanceOrigin").objectReferenceValue;
        origin.position = fence.position;
        foreach (Transform child in origin) child.gameObject.SetActive(false);

        var root = new GameObject("Fire rings").transform;
        const float gravity = 9.81f, launchHeight = 1.65f, peak = 12f, forward = 48f;
        float up = Mathf.Sqrt(2 * gravity * (peak - launchHeight));
        rims.arraySize = 11;
        for (int i = 0; i < 11; i++)
        {
            float height = 6f * (1f + .2f * (i <= 5 ? i : 10 - i));
            // Equal height steps need uneven spacing to follow a ballistic arc.
            float offset = Mathf.Sqrt(Mathf.Max(0, up * up - 2 * gravity * (height - launchHeight)));
            float time = (up + (i <= 5 ? -offset : offset)) / gravity;
            var ring = UnityEngine.Object.Instantiate(template, root).GetComponent<LineRenderer>();
            ring.name = $"Fire ring {i + 1}";
            ring.transform.position = new Vector3(0, height, fence.position.z + forward * time);
            ring.transform.rotation = Quaternion.identity;
            rims.GetArrayElementAtIndex(i).objectReferenceValue = ring;
            float radius = ring.GetPosition(0).magnitude;
            foreach (int side in new[] { -1, 1 })
            {
                float x = side * (radius + .9f), z = ring.transform.position.z;
                Beam(ring.transform, "Upright", new Vector3(x, .15f, z), new Vector3(x, height, z), .32f, steel);
                Beam(ring.transform, "Ring arm", new Vector3(x, height, z), new Vector3(side * radius, height, z), .28f, steel);
                Beam(ring.transform, "Base foot", new Vector3(x, .16f, z - 1.1f), new Vector3(x, .16f, z + 1.1f), .4f, steel);
                Beam(ring.transform, "Support brace", new Vector3(x, .3f, z - 1.1f), new Vector3(x, height * .6f, z), .2f, steel);
            }
        }
        UnityEngine.Object.DestroyImmediate(template);
        var landing = (Transform)eventSettings.FindProperty("landingTarget").objectReferenceValue;
        float landingTime = (up + Mathf.Sqrt(up * up + 2 * gravity * launchHeight)) / gravity;
        landing.position = new Vector3(0, .03f, fence.position.z + forward * landingTime);
        var oldFrame = GameObject.Find("End wall steel frame");
        if (oldFrame) UnityEngine.Object.DestroyImmediate(oldFrame);
        var frame = new GameObject("End wall steel frame").transform;
        for (int x = -14; x <= 14; x += 7)
            Beam(frame, "Wall upright", new Vector3(x, 0, 208.8f), new Vector3(x, 16.3f, 208.8f), .35f, steel);
        foreach (float y in new[] { .3f, 8f, 16.2f })
            Beam(frame, "Wall crossbeam", new Vector3(-14.2f, y, 208.8f), new Vector3(14.2f, y, 208.8f), .35f, steel);
        eventSettings.ApplyModifiedPropertiesWithoutUndo();
        settings.ApplyModifiedPropertiesWithoutUndo();
        ImpactSurfaceAuthoring.LabelScene(scene);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("FIRE RING COURSE REBUILT: flat dock, bowling fence, 11 rising/falling rings.");
    }

    static void Beam(Transform parent, string name, Vector3 from, Vector3 to, float width, Material material)
    {
        var beam = GameObject.CreatePrimitive(PrimitiveType.Cube);
        beam.name = name;
        beam.transform.SetParent(parent, true);
        beam.transform.position = (from + to) * .5f;
        beam.transform.rotation = Quaternion.FromToRotation(Vector3.up, to - from);
        beam.transform.localScale = new Vector3(width, (to - from).magnitude, width);
        beam.GetComponent<Renderer>().sharedMaterial = material;
    }
}
