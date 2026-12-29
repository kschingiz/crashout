using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class RoadBlockAuthoring
{
    public const float ApproachHalfWidth = 12f;
    public const string RootName = "Road blocks";
    public const string PrefabPath = "Assets/RPG_FPS_game_assets_industrial/Fences/Road_blocks/Road_block_v1/Road_block_v1.prefab";
    const float BlockHeight = 1.2f, BlockThickness = .9f, BlockLength = 3f;

    [MenuItem("Tools/Courses/Apply Road Blocks To All Stunts")]
    public static void ApplyAll()
    {
        if (EditorApplication.isPlaying || SceneManager.GetActiveScene().isDirty)
            throw new InvalidOperationException("Save scene edits and stop Play Mode before rebuilding road boundaries.");
        var setup = EditorSceneManager.GetSceneManagerSetup();
        try
        {
            foreach (StuntKind kind in Enum.GetValues(typeof(StuntKind)))
            {
                var scene = EditorSceneManager.OpenScene(StuntCatalog.Get(kind).ScenePath);
                Apply(scene);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
        }
        finally { EditorSceneManager.RestoreSceneManagerSetup(setup); }
        Debug.Log("[Road blocks] Updated all seven scenes: 24 m approaches, visible physical boundaries, widened ramps and launch fences.");
    }

    public static void Apply(Scene scene)
    {
        var game = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<StuntManager>()).Single();
        var state = new SerializedObject(game);
        var floor = (BoxCollider)state.FindProperty("runwayFloor").objectReferenceValue;
        var transforms = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToArray();
        var previous = scene.GetRootGameObjects().FirstOrDefault(g => g.name == RootName);
        if (previous) UnityEngine.Object.DestroyImmediate(previous);
        foreach (var row in transforms.Where(t => t && t.name.EndsWith("landing-deck boundary")))
            UnityEngine.Object.DestroyImmediate(row.gameObject);
        foreach (var t in transforms.Where(t => t && (t.name is "Left Arena Barrier" or "Right Arena Barrier" or "Start Arena Barrier")))
            UnityEngine.Object.DestroyImmediate(t.gameObject);
        var backstop = transforms.FirstOrDefault(t => t && t.name == "Backstop Arena Barrier");
        Physics.SyncTransforms();
        bool retainBackstop = backstop && backstop.GetComponent<Collider>().bounds.size.y > 3f;
        if (backstop && !retainBackstop) UnityEngine.Object.DestroyImmediate(backstop.gameObject);

        var surfaces = new List<Collider> { floor };
        BoxCollider landingDeck = null;
        if (game.Event is StuntRingOfFire)
        {
            landingDeck = (BoxCollider)new SerializedObject(game.Event).FindProperty("landingDeck").objectReferenceValue;
            if (landingDeck) surfaces.Add(landingDeck);
        }
        else if (game.Event is StuntFreeFall)
        {
            landingDeck = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<FreeFallCourse>()).Single().LandingDeck;
            if (landingDeck) surfaces.Add(landingDeck);
        }
        var approach = transforms.FirstOrDefault(t => t && t.name == "Downhill approach");
        if (approach)
        {
            ResizeWidth(approach, 28f);
            surfaces.AddRange(approach.GetComponentsInChildren<Collider>());
        }
        var kicker = transforms.FirstOrDefault(t => t && t.name == "Steel kicker");
        if (kicker)
        {
            ResizeWidth(kicker, 28f);
            surfaces.AddRange(kicker.GetComponentsInChildren<Collider>());
        }
        var fence = (Transform)state.FindProperty("fence").objectReferenceValue;
        ResizeWidth(fence, ApproachHalfWidth * 2f);
        Physics.SyncTransforms();
        Bounds floorBounds = floor.bounds;
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (!prefab) throw new InvalidOperationException("Missing concrete road block prefab.");
        var model = UnityEngine.Object.Instantiate(prefab);
        Bounds native = BoundsOf(model.GetComponentsInChildren<Renderer>());
        native.center -= model.transform.position;
        UnityEngine.Object.DestroyImmediate(model);
        var root = new GameObject(RootName);
        SceneManager.MoveGameObjectToScene(root, scene);
        ImpactSurface.Set(root, ImpactMaterial.Concrete);

        (Vector3 point, Vector3 normal) Surface(float x, float z)
        {
            var ray = new Ray(new Vector3(x, floorBounds.max.y + 200f, z), Vector3.down);
            Vector3 point = new(x, floorBounds.max.y, z), normal = Vector3.up;
            foreach (var surface in surfaces)
                if (surface.enabled && surface.gameObject.activeInHierarchy && surface.Raycast(ray, out RaycastHit hit, 400f) && hit.point.y >= point.y)
                { point = hit.point; normal = hit.normal; }
            return (point, normal);
        }
        void Row(string name, Vector2 from, Vector2 to, Collider deckSurface = null)
        {
            var row = new GameObject(name).transform;
            var landingPlatform = transforms.FirstOrDefault(t => t && t.name == "Free Fall landing platform");
            row.SetParent(deckSurface && landingPlatform ? landingPlatform : root.transform, false);
            float distance = Vector2.Distance(from, to);
            int count = Mathf.CeilToInt(distance / BlockLength);
            float length = distance / count;
            float yaw = Mathf.Atan2(to.y - from.y, to.x - from.x) * -Mathf.Rad2Deg;
            for (int i = 0; i < count; i++)
            {
                Vector2 position = Vector2.Lerp(from, to, (i + .5f) / count);
                var (point, normal) = Surface(position.x, position.y);
                if (deckSurface)
                {
                    var ray = new Ray(new Vector3(position.x, deckSurface.bounds.max.y + 20f, position.y), Vector3.down);
                    if (!deckSurface.Raycast(ray, out RaycastHit deckHit, 40f)) throw new InvalidOperationException("Landing barrier is outside its deck.");
                    point = deckHit.point; normal = deckHit.normal;
                }
                var block = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                block.name = "Concrete road block " + (i + 1);
                block.transform.SetParent(row, false);
                block.transform.localScale = new Vector3((length + .015f) / native.size.x, BlockHeight / native.size.y, BlockThickness / native.size.z);
                block.transform.rotation = Quaternion.FromToRotation(Vector3.up, normal) * Quaternion.Euler(0f, yaw, 0f);
                block.transform.position = point + normal * (BlockHeight * .5f) - block.transform.rotation * Vector3.Scale(native.center, block.transform.localScale);
                foreach (var part in block.GetComponentsInChildren<Transform>(true))
                    GameObjectUtility.SetStaticEditorFlags(part.gameObject, deckSurface && landingPlatform ? 0 : StaticEditorFlags.BatchingStatic);
            }
        }
        float edge = ApproachHalfWidth + BlockThickness * .5f;
        var limit = (Transform)state.FindProperty("backLimit").objectReferenceValue;
        float rear = limit.position.z - 2.5f;
        float end = retainBackstop ? backstop.GetComponent<Collider>().bounds.min.z : floorBounds.max.z - BlockThickness * .5f;
        float gate = game.Event.Kind == StuntKind.Football ? ((Transform)state.FindProperty("fence").objectReferenceValue).position.z : end;
        Row("Left approach boundary", new(-edge, rear), new(-edge, gate));
        Row("Right approach boundary", new(edge, rear), new(edge, gate));
        Row("Reverse limit boundary", new(-edge, rear), new(edge, rear));
        if (game.Event.Kind == StuntKind.Football)
        {
            edge = floorBounds.extents.x - BlockThickness * .5f;
            Row("Left goal-area boundary", new(-edge, gate), new(-edge, end));
            Row("Right goal-area boundary", new(edge, gate), new(edge, end));
        }
        if (!retainBackstop) Row("Course end boundary", new(-edge, end), new(edge, end));
        if (landingDeck)
        {
            Bounds deck = landingDeck.bounds;
            float left = deck.min.x + BlockThickness * .5f, right = deck.max.x - BlockThickness * .5f;
            float back = deck.min.z + BlockThickness * .5f, front = deck.max.z - BlockThickness * .5f;
            Row("Left landing-deck boundary", new(left, back), new(left, front), landingDeck);
            Row("Right landing-deck boundary", new(right, back), new(right, front), landingDeck);
            Row("Rear landing-deck boundary", new(left, back), new(right, back), landingDeck);
            Row("Front landing-deck boundary", new(left, front), new(right, front), landingDeck);
        }
        if (game.Event.Kind == StuntKind.FreeFall)
        {
            var course = game.GetComponent<StuntFreeFall>();
            var eventState = new SerializedObject(course);
            var settings = new SerializedObject(eventState.FindProperty("freeFall").objectReferenceValue);
            var launch = transforms.First(t => t && t.name == "Sky launch platform");
            var surfacesToIgnore = launch.GetComponentsInChildren<Collider>().Concat(root.GetComponentsInChildren<Collider>()
                .Where(shape => shape.bounds.center.y > FreeFallCourse.SpawnHeight - 10f)).ToArray();
            var ignored = settings.FindProperty("launchSurfaces"); ignored.arraySize = surfacesToIgnore.Length;
            for (int i = 0; i < surfacesToIgnore.Length; i++) ignored.GetArrayElementAtIndex(i).objectReferenceValue = surfacesToIgnore[i];
            settings.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    static Bounds BoundsOf(IEnumerable<Renderer> renderers)
    {
        var items = renderers.ToArray();
        var bounds = items[0].bounds;
        foreach (var renderer in items.Skip(1)) bounds.Encapsulate(renderer.bounds);
        return bounds;
    }
    static void ResizeWidth(Transform root, float width)
    {
        var renderers = root.GetComponentsInChildren<Renderer>(true).Where(r => r is MeshRenderer).ToArray();
        if (renderers.Length == 0) return;
        float current = BoundsOf(renderers).size.x;
        var scale = root.localScale;
        scale.x *= width / current;
        root.localScale = scale;
    }
}
