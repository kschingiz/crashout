using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class UpdateBowlingBackstop
{
    public static string Main()
    {
        if (EditorApplication.isPlaying || EditorSceneManager.GetActiveScene().isDirty)
            throw new InvalidOperationException("Save scene edits and exit Play mode before updating the backstop.");
        if (!File.Exists("/tmp/crashout-bowling-before-backstop.unity")) File.Copy("Assets/Bowling.unity","/tmp/crashout-bowling-before-backstop.unity");
        var scene = EditorSceneManager.OpenScene("Assets/Bowling.unity",OpenSceneMode.Additive);
        try
        {
            var all = scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Transform>(true)).ToArray();
            var wall = all.Single(t=>t.name=="Backstop Arena Barrier");
            var game = all.Select(t=>t.GetComponent<StuntBowling>()).First(g=>g);
            var floor = (BoxCollider)new SerializedObject(game).FindProperty("runwayFloor").objectReferenceValue;
            Bounds bounds = floor.bounds;
            wall.gameObject.SetActive(true);
            wall.SetPositionAndRotation(new Vector3(bounds.center.x,bounds.max.y+12f,bounds.max.z-1.5f),Quaternion.identity);
            wall.localScale = new Vector3(bounds.size.x,24f,3f);
            var collider = wall.GetComponent<BoxCollider>();
            collider.enabled = true; collider.isTrigger = false;
            collider.center = Vector3.zero; collider.size = Vector3.one;
            const string path = "Assets/BowlingMaterials/Bowling backstop.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(AssetDatabase.LoadAssetAtPath<Material>("Assets/BowlingMaterials/Dock retaining wall.mat"));
                material.name = "Bowling backstop";
                material.SetTextureScale("_MainTex",new Vector2(6,4));
                if (material.HasProperty("_BumpMap")) material.SetTextureScale("_BumpMap",new Vector2(6,4));
                AssetDatabase.CreateAsset(material,path);
            }
            wall.GetComponent<Renderer>().sharedMaterial = material;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            return "Solid 28m-wide, 24m-high, 3m-thick concrete backstop installed behind the pins.";
        }
        finally { EditorSceneManager.CloseScene(scene,true); }
    }
}
