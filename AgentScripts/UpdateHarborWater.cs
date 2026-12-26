using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

// Apply the shared wave mesh and remove the decorative, non-solid loading aprons.
public static class UpdateHarborWater
{
    public static string Main()
    {
        if (EditorApplication.isPlaying || EditorSceneManager.GetActiveScene().isDirty)
            throw new InvalidOperationException("Save scene edits and exit Play mode before applying harbor changes.");
        const int segments = 192, stride = segments + 1;
        float Axis(int index)
        {
            float t = index / (float)segments * 2f - 1f;
            float a = Mathf.Abs(t);
            float metres = a <= .8f ? a / .8f * 600f : 600f + (a - .8f) / .2f * 1400f;
            return Mathf.Sign(t) * metres / 4000f;
        }
        var vertices = new Vector3[stride * stride];
        var triangles = new int[segments * segments * 6];
        for (int z = 0; z <= segments; z++)
        for (int x = 0; x <= segments; x++)
        {
            int i = z * stride + x;
            vertices[i] = new Vector3(Axis(x), .5f, Axis(z));
            if (x == segments || z == segments) continue;
            int at = (z * segments + x) * 6;
            triangles[at] = i; triangles[at + 1] = i + stride; triangles[at + 2] = i + 1;
            triangles[at + 3] = i + 1; triangles[at + 4] = i + stride; triangles[at + 5] = i + stride + 1;
        }
        const string meshPath = "Assets/BowlingMaterials/HarborWaveSurface.asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
        if (!mesh) { mesh = new Mesh { name = "Harbor wave surface" }; AssetDatabase.CreateAsset(mesh, meshPath); }
        mesh.Clear();
        mesh.vertices = vertices;
        mesh.triangles = triangles;
        // The GPU moves the surface up to 0.34 m; keep its displaced silhouette inside the culling bounds.
        mesh.bounds = new Bounds(new Vector3(0, .5f, 0), new Vector3(1, 5, 1));
        EditorUtility.SetDirty(mesh);
        string[] names = { "Bowling", "HighJump", "LongJump", "RingOfFire", "Darts", "Football" };
        Directory.CreateDirectory("/tmp/crashout-water-before");
        foreach (string name in names)
        {
            string path = "Assets/" + name + ".unity";
            string backup = "/tmp/crashout-water-before/" + name + ".unity";
            if (!File.Exists(backup)) File.Copy(path, backup);
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                var all = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).ToArray();
                var water = all.Single(t => t.name == "Harbor basin");
                water.GetComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = water.GetComponent<MeshRenderer>();
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.sharedMaterial.renderQueue = -1;
                EditorUtility.SetDirty(renderer.sharedMaterial);
                foreach (var dock in all.Where(t => t.name.EndsWith("working docks", StringComparison.OrdinalIgnoreCase)).ToArray())
                    UnityEngine.Object.DestroyImmediate(dock.gameObject);
                var industrial = all.Single(t => t && t.name == "Industrial Dockyard");
                foreach (var child in industrial.Cast<Transform>().ToArray())
                    if (child.name != "Harbor basin" && child.name != "Moored cargo freighter")
                        UnityEngine.Object.DestroyImmediate(child.gameObject);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }
        AssetDatabase.SaveAssets();
        return "Updated wave surface and removed false loading-apron areas, disabled side-road tiles and their unsupported scenery in all six event scenes.";
    }
}
