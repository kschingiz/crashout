using System;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class CheckHarborWater
{
    public static string Scenes()
    {
        foreach (string name in new[]{"Bowling","HighJump","LongJump","RingOfFire","Darts","Football"})
        {
            var scene = EditorSceneManager.OpenScene("Assets/" + name + ".unity", OpenSceneMode.Additive);
            try
            {
                var all = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).ToArray();
                if (all.Any(t => t.name.EndsWith("working docks", StringComparison.OrdinalIgnoreCase) || t.name == "Road_set_v1_b_floor"))
                    throw new Exception("False ground remains in " + name);
                var water = all.Single(t => t.name == "Harbor basin");
                var mesh = water.GetComponent<MeshFilter>().sharedMesh;
                if (mesh.vertexCount != 193 * 193 || mesh.triangles.Length != 192 * 192 * 6) throw new Exception("Wave grid missing in " + name);
                var game = all.Select(t => t.GetComponent<StuntBowling>()).First(g => g);
                var floor = (BoxCollider)typeof(StuntBowling).GetField("runwayFloor", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(game);
                if (!floor || !floor.enabled) throw new Exception("Playable floor missing in " + name);
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }
        return "PASS: wave mesh, removed false aprons/roads, retained playable floor across six scenes";
    }

    public static async Task<string> Runtime()
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var game = UnityEngine.Object.FindAnyObjectByType<StuntBowling>();
        var type = typeof(StuntBowling);
        void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
        object Field(string name) => type.GetField(name, flags).GetValue(game);
        void Run(string name, params object[] args) => type.GetMethod(name, flags).Invoke(game, args);
        var water = GameObject.Find("Harbor basin").GetComponent<Renderer>();
        float level = (float)type.GetProperty("WaterLevel", flags).GetValue(game);
        Check(water.sharedMaterial.shader.name == "Crashout/Harbor Ripples" && water.sharedMaterial.renderQueue < 2500, "Water still transparent");
        Check(water.bounds.max.y > level + .3f, "Expected wave culling bounds above mean surface");
        Check(Physics.Raycast(new Vector3(0, 3, 50), Vector3.down, out var floorHit, 5f) && floorHit.collider.name == "Concrete Runway", "Real runway no longer solid");
        Check(!Physics.Raycast(new Vector3(30, 3, 50), Vector3.down, 5f), "Removed false ground unexpectedly blocks open water");

        var cameraObject = new GameObject("Temporary water animation check");
        var camera = cameraObject.AddComponent<Camera>();
        camera.enabled = false;
        camera.transform.SetPositionAndRotation(new Vector3(100, 12, 80), Quaternion.Euler(90, 0, 0));
        camera.orthographic = true; camera.orthographicSize = 12; camera.farClipPlane = 30;
        var target = new RenderTexture(128, 128, 24);
        var pixels = new Texture2D(128, 128, TextureFormat.RGB24, false);
        camera.targetTexture = target;
        Color[] Sample()
        {
            camera.Render();
            var previous = RenderTexture.active;
            RenderTexture.active = target;
            pixels.ReadPixels(new Rect(0,0,128,128),0,0); pixels.Apply();
            RenderTexture.active = previous;
            return pixels.GetPixels();
        }
        float change;
        try
        {
            var a = Sample();
            await Task.Delay(700);
            var b = Sample();
            change = a.Zip(b, (x,y) => Mathf.Abs(x.r-y.r)+Mathf.Abs(x.g-y.g)+Mathf.Abs(x.b-y.b)).Average();
            Check(change > .002f, "Water rendered without visible animation");
            Check(!ShaderUtil.GetShaderMessages(water.sharedMaterial.shader).Any(m => m.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error), "Water shader error");
        }
        finally
        {
            camera.targetTexture = null; target.Release();
            UnityEngine.Object.Destroy(target); UnityEngine.Object.Destroy(pixels); UnityEngine.Object.Destroy(cameraObject);
        }

        Run("Launch", 1f);
        var bodies = UnityEngine.Object.FindObjectsByType<StuntBoneContact>(FindObjectsSortMode.None).Select(c => c.GetComponent<Rigidbody>()).ToArray();
        Vector3 center = bodies.Select(b => b.position).Aggregate(Vector3.zero, (a,b) => a+b) / bodies.Length;
        Vector3 shift = new(30f - center.x, level + .3f - bodies.Min(b => b.position.y), 50f - center.z);
        foreach (var body in bodies) { body.position += shift; body.linearVelocity = Vector3.zero; body.angularVelocity = Vector3.zero; }
        Physics.SyncTransforms();
        Run("UpdateShot");
        Check(Field("waterSplash") == null, "Wave mesh bounds triggered a splash while all body parts were above the surface");
        foreach (var body in bodies) body.linearVelocity = Vector3.down * 6f;
        for (int i = 0; i < 30 && Field("waterSplash") == null; i++) await Task.Delay(50);
        var splash = Field("waterSplash");
        Check(splash != null, "Entering visible water did not trigger a splash");
        float splashLevel = (float)typeof(StuntWaterSplash).GetField("surface", flags).GetValue(splash);
        Check(Mathf.Abs(splashLevel-level) < .001f, "Splash is detached from the mean water surface");
        return $"PASS: solid runway, open-water edges, animated pixels ({change:0.000}), shader compilation, no premature splash and correct water entry";
    }
}
