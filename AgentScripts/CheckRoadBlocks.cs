using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class CheckRoadBlocks
{
    const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    static void Check(bool value, string message) { if (!value) throw new Exception(message); }
    public static string Scenes()
    {
        Check(!EditorApplication.isPlaying, "Scene checks require stopped Play Mode");
        var setup = EditorSceneManager.GetSceneManagerSetup();
        int blocks = 0;
        try
        {
            foreach (StuntKind kind in Enum.GetValues(typeof(StuntKind)))
            {
                var scene = EditorSceneManager.OpenScene(StuntCatalog.Get(kind).ScenePath);
                var roots = scene.GetRootGameObjects();
                var root = roots.Single(g => g.name == RoadBlockAuthoring.RootName);
                var shapes = root.GetComponentsInChildren<Collider>();
                var landingPlatform = GameObject.Find("Free Fall landing platform");
                if (landingPlatform) shapes = shapes.Concat(landingPlatform.GetComponentsInChildren<Collider>().Where(c => c.name.StartsWith("Concrete road block"))).ToArray();
                Check(shapes.Length > 30, kind + ": missing road-block rows");
                foreach (var shape in shapes)
                {
                    Check(shape.enabled && !shape.isTrigger && shape.gameObject.activeInHierarchy, kind + ": barrier is not solid");
                    Check(shape.GetComponent<Renderer>() is Renderer renderer && renderer.enabled, kind + ": collider has no visible block");
                    Check(ImpactSurface.Resolve(shape) == ImpactMaterial.Concrete, kind + ": wrong impact material");
                    Check(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(shape.gameObject) == RoadBlockAuthoring.PrefabPath, kind + ": block no longer uses the shared asset");
                    Check(GameObjectUtility.GetStaticEditorFlags(shape.gameObject).HasFlag(StaticEditorFlags.BatchingStatic) == !(landingPlatform && shape.transform.IsChildOf(landingPlatform.transform)), "Moving/fixed road block batching flags are incorrect");
                }
                Check(!roots.SelectMany(g => g.GetComponentsInChildren<Transform>(true)).Any(t => t.name is "Left Arena Barrier" or "Right Arena Barrier" or "Start Arena Barrier"), kind + ": old boundary remained");
                if (kind != StuntKind.FreeFall)
                {
                    var left = root.transform.Find("Left approach boundary").GetComponentsInChildren<Renderer>();
                    var right = root.transform.Find("Right approach boundary").GetComponentsInChildren<Renderer>();
                    Check(left.All(r => Mathf.Abs(r.bounds.max.x + 12f) < .06f) && right.All(r => Mathf.Abs(r.bounds.min.x - 12f) < .06f), kind + ": visible approach edges are not 24 m apart");
                }
                else Check(root.transform.childCount == 4 && GameObject.Find("Free Fall landing platform").transform.Cast<Transform>().Count(t => t.name.EndsWith("landing-deck boundary")) == 4, "Free Fall launch and landing boundaries are incomplete");
                blocks += shapes.Length;
            }
            return "PASS: seven scenes, " + blocks + " visible solid prefab blocks, 24 m approaches, concrete impact labels, static batching, no obsolete side walls, enclosed Free Fall deck";
        }
        finally { EditorSceneManager.RestoreSceneManagerSetup(setup); }
    }

    public static async Task<string> Driving()
    {
        int hits = 0;
        try
        {
            foreach (string scene in new[] { "Bowling", "HighJump", "LongJump", "RingOfFire", "Darts", "Football" })
                foreach (int side in new[] { -1, 1 })
                {
                    var load = SceneManager.LoadSceneAsync(scene);
                    while (!load.isDone) await Task.Delay(20);
                    await Task.Delay(100);
                    var game = UnityEngine.Object.FindAnyObjectByType<StuntManager>();
                    game.enabled = false;
                    var body = (Rigidbody)TestAccess.Get(game, "carBody");
                    Vector3 start = body.position;
                    body.rotation = Quaternion.identity;
                    body.position = new Vector3(side * 9f, start.y, start.z);
                    body.constraints = RigidbodyConstraints.FreezeRotation | RigidbodyConstraints.FreezePositionY | RigidbodyConstraints.FreezePositionZ;
                    body.linearVelocity = Vector3.right * (side * 14f);
                    Physics.SyncTransforms();
                    TestAccess.Run(game, "KeepCarOnRunway");
                    Check(Mathf.Abs(body.position.x - side * 9f) < .01f && Mathf.Abs(body.linearVelocity.x) > 13f, scene + ": invisible 8 m clamp remains");
                    bool hit = false;
                    var listener = body.gameObject.AddComponent<CollisionRelay>();
                    typeof(CollisionRelay).GetProperty("Contact", F).SetValue(listener, (Action<Collision>)(collision =>
                    {
                        if (collision.collider.GetComponentInParent<ImpactSurface>()?.transform.name == RoadBlockAuthoring.RootName) hit = true;
                    }));
                    var timer = System.Diagnostics.Stopwatch.StartNew();
                    while (!hit && timer.ElapsedMilliseconds < 2000) await Task.Delay(20);
                    Check(hit, scene + ": car passed through the visible " + side + " boundary at " + body.position);
                    Check(Mathf.Abs(body.position.x) < 12.5f, scene + ": car escaped its physical blocks");
                    hits++;
                }
            Debug.Log("[Road block driving] PASS: cars steer beyond the old limit and collide with both visible sides in all six release stunts.");
            return "PASS: " + hits + " actual car/road-block impacts across six stunts; wider steering works without an invisible clamp";
        }
        finally { SceneManager.LoadScene("MainMenu"); }
    }
    public static async Task<string> Reversing()
    {
        int hits = 0;
        try
        {
            foreach (string scene in new[] { "Bowling", "HighJump", "LongJump", "RingOfFire", "Darts", "Football" })
            {
                var load = SceneManager.LoadSceneAsync(scene);
                while (!load.isDone) await Task.Delay(20);
                await Task.Delay(100);
                var game = UnityEngine.Object.FindAnyObjectByType<StuntManager>(); game.enabled = false;
                var body = (Rigidbody)TestAccess.Get(game, "carBody");
                var limit = (Transform)TestAccess.Get(game, "backLimit");
                body.constraints = RigidbodyConstraints.FreezeRotation | RigidbodyConstraints.FreezePositionX | RigidbodyConstraints.FreezePositionY;
                var position = body.position; position.z = limit.position.z - .2f; body.position = position;
                body.linearVelocity = Vector3.back * 10f;
                TestAccess.Run(game, "KeepCarOnRunway");
                Check(Mathf.Abs(body.position.z - position.z) < .01f, scene + ": hidden reverse clamp remains");
                position.z = limit.position.z + 4f;
                Physics.SyncTransforms();
                var ground = Physics.RaycastAll(new Vector3(0, 200, position.z), Vector3.down, 250f)
                    .Where(h => !h.collider.attachedRigidbody && h.normal.y > .5f).OrderBy(h => h.distance).First();
                position.y = ground.point.y + .8f; body.position = position;
                bool hit = false;
                var listener = body.gameObject.AddComponent<CollisionRelay>();
                typeof(CollisionRelay).GetProperty("Contact", F).SetValue(listener, (Action<Collision>)(collision =>
                { if (collision.collider.GetComponentInParent<ImpactSurface>()?.transform.name == RoadBlockAuthoring.RootName) hit = true; }));
                body.linearVelocity = Vector3.back * 12f; Physics.SyncTransforms();
                var timer = System.Diagnostics.Stopwatch.StartNew();
                while (!hit && timer.ElapsedMilliseconds < 2000) await Task.Delay(20);
                Check(hit && body.position.z > limit.position.z - 2.5f, scene + ": reverse car missed its visible rear barrier");
                hits++;
            }
            return "PASS: " + hits + " actual reverse car/road-block impacts; no hidden reverse clamp";
        }
        finally { SceneManager.LoadScene("MainMenu"); }
    }
}
