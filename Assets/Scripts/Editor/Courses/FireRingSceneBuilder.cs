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
        RenderSettings.fogStartDistance = 180f;
        RenderSettings.fogEndDistance = 1400f;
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
        var car = (Transform)settings.FindProperty("car").objectReferenceValue;
        var fence = (Transform)settings.FindProperty("fence").objectReferenceValue;
        fence.position = new Vector3(0f, 0f, 12f);
        fence.gameObject.SetActive(true);
        foreach (var collider in fence.GetComponentsInChildren<Collider>(true)) collider.enabled = true;
        car.SetPositionAndRotation(new Vector3(0f, .8f, -132f), Quaternion.identity);
        // Only the approach is solid: the airborne course crosses open water.
        const float rear = -170f;
        float front = fence.position.z + 3f;
        floor.transform.position = new Vector3(0f, -.25f, (rear + front) * .5f);
        floor.transform.localScale = new Vector3(28f, .5f, front - rear);
        foreach (var name in new[] { "Backstop Arena Barrier", "End wall steel frame", "Ring landing deck" })
        {
            var old = GameObject.Find(name);
            if (old) UnityEngine.Object.DestroyImmediate(old);
        }
        foreach (var t in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToArray())
        {
            if (t.name.StartsWith("Center Stripe", StringComparison.Ordinal))
                t.gameObject.SetActive(t.position.z < front);
            if (t.name.EndsWith(" m", StringComparison.Ordinal) || t.name.EndsWith(" m line", StringComparison.Ordinal))
                t.gameObject.SetActive(false);
        }
        var origin = (Transform)eventSettings.FindProperty("distanceOrigin").objectReferenceValue;
        origin.position = fence.position;
        foreach (Transform child in origin) child.gameObject.SetActive(false);

        const float gravity = 9.81f, launchHeight = 2.2f, up = 46f, forward = 32f, radius = 7.2f;
        float duration = (up + Mathf.Sqrt(up * up + 2f * gravity * launchHeight)) / gravity;
        float apex = up / gravity;
        Vector3 Point(float t)
        {
            float descent = Mathf.Clamp01((t - apex) / (duration - apex));
            float x = 10f * Mathf.Sin(descent * Mathf.PI);
            return new Vector3(x, launchHeight + up * t - .5f * gravity * t * t, fence.position.z - 2f + forward * t);
        }
        var root = new GameObject("Fire rings").transform;
        float[] times = { .05f, .115f, .18f, .245f, .31f, .375f, .44f, .56f, .63f, .70f, .77f, .835f, .90f, .95f };
        rims.arraySize = times.Length;
        for (int i = 0; i < times.Length; i++)
        {
            float time = duration * times[i];
            var ring = UnityEngine.Object.Instantiate(template, root).GetComponent<LineRenderer>();
            ring.name = $"{(i < 7 ? "Ascent" : "Descent")} fire ring {i + 1}";
            ring.transform.SetPositionAndRotation(Point(time), Quaternion.LookRotation(Point(time + .01f) - Point(time - .01f)));
            float scale = radius / ring.GetPosition(0).magnitude;
            for (int j = 0; j < ring.positionCount; j++) ring.SetPosition(j, ring.GetPosition(j) * scale);
            foreach (var flames in ring.GetComponentsInChildren<ParticleSystem>())
            {
                var shape = flames.shape; shape.radius = radius;
                FireRingVisuals.Apply(flames, FireRingVisuals.Material());
            }
            rims.GetArrayElementAtIndex(i).objectReferenceValue = ring;
            foreach (int side in new[] { -1, 1 })
            {
                Vector3 arm = ring.transform.position + ring.transform.right * (side * (radius + 1f));
                Vector3 foot = new Vector3(arm.x, -3f, arm.z);
                Beam(ring.transform, "Upright", foot, arm, .4f, steel);
                Beam(ring.transform, "Ring arm", arm, ring.transform.position + ring.transform.right * (side * radius), .3f, steel);
                Beam(ring.transform, "Base foot", foot + Vector3.back * 1.5f, foot + Vector3.forward * 1.5f, .5f, steel);
            }
        }
        UnityEngine.Object.DestroyImmediate(template);
        var landing = (Transform)eventSettings.FindProperty("landingTarget").objectReferenceValue;
        landing.position = Point(duration) + Vector3.up * .03f;
        var deck = GameObject.CreatePrimitive(PrimitiveType.Cube);
        deck.name = "Ring landing deck";
        deck.transform.position = new Vector3(0f, -.5f, landing.position.z + 35f);
        deck.transform.localScale = new Vector3(64f, 1f, 140f);
        deck.GetComponent<Renderer>().sharedMaterial = floor.GetComponent<Renderer>().sharedMaterial;
        eventSettings.FindProperty("landingDeck").objectReferenceValue = deck.GetComponent<BoxCollider>();
        eventSettings.ApplyModifiedPropertiesWithoutUndo();
        settings.ApplyModifiedPropertiesWithoutUndo();
        RoadBlockAuthoring.Apply(scene);
        ImpactSurfaceAuthoring.LabelScene(scene);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("FIRE RING COURSE REBUILT: high arc, seven ascent and seven offset descent rings, separate bullseye deck.");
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
