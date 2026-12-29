using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class FootballNetVisuals
{
    [MenuItem("Tools/Visuals/Refresh Football Net")]
    public static void RefreshScene()
    {
        if (EditorApplication.isPlaying || UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty)
            throw new InvalidOperationException("Save scene edits and stop Play Mode before refreshing the net.");
        var setup = EditorSceneManager.GetSceneManagerSetup();
        try
        {
            var scene = EditorSceneManager.OpenScene("Assets/Football.unity");
            Apply(GameObject.Find("Football goal installation").transform);
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
        }
        finally { EditorSceneManager.RestoreSceneManagerSetup(setup); }
    }

    public static void Apply(Transform root)
    {
        var vertices = new List<Vector3>(); var uv = new List<Vector2>(); var triangles = new List<int>();
        void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float width, float height)
        {
            int start = vertices.Count; vertices.AddRange(new[] { a,b,c,d });
            uv.AddRange(new[] { Vector2.zero, new Vector2(width,0), new Vector2(width,height), new Vector2(0,height) });
            triangles.AddRange(new[] { start,start+1,start+2,start,start+2,start+3 });
        }
        Face(new(-15,0,6),new(15,0,6),new(15,16,6),new(-15,16,6),30,16);
        Face(new(-15,16,0),new(15,16,0),new(15,16,6),new(-15,16,6),30,6);
        foreach (int side in new[] { -1,1 }) Face(new(side*15,0,0),new(side*15,0,6),new(side*15,16,6),new(side*15,16,0),6,16);
        const string meshPath = "Assets/FootballMaterials/Goal net.asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
        if (!mesh) { mesh = new Mesh { name = "Football net weave" }; AssetDatabase.CreateAsset(mesh, meshPath); }
        mesh.Clear(); mesh.SetVertices(vertices); mesh.SetUVs(0,uv); mesh.SetTriangles(triangles,0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
        EditorUtility.SetDirty(mesh);
        const string materialPath = "Assets/FootballMaterials/Goal net.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        if (!material) { material = new Material(Shader.Find("Crashout/Goal net")); AssetDatabase.CreateAsset(material, materialPath); }
        var item = root.Find("Goal net weave");
        if (!item) { item = new GameObject("Goal net weave", typeof(MeshFilter), typeof(MeshRenderer)).transform; item.SetParent(root,false); }
        item.GetComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = item.GetComponent<MeshRenderer>(); renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false;
        EditorUtility.SetDirty(renderer);
    }
}
