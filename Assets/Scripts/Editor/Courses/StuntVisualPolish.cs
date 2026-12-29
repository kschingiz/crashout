using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class StuntVisualPolish
{
    [MenuItem("Tools/Visuals/Refresh Stunt Visuals")]
    public static void RefreshMenu() => Apply();

    public static string Apply()
    {
        if (EditorApplication.isPlaying || UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty)
            throw new InvalidOperationException("Save scene edits and stop Play Mode before refreshing visuals.");
        var setup = EditorSceneManager.GetSceneManagerSetup();
        var fire = FireRingVisuals.Material();
        int emitters = 0;
        try
        {
            foreach (var path in StuntCatalog.ReleaseScenes.Where(p => p != "Assets/MainMenu.unity"))
            {
                var scene = EditorSceneManager.OpenScene(path);
                var sun = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None).FirstOrDefault(l => l.type == LightType.Directional);
                if (sun)
                {
                    sun.color = new Color(1f, .949f, .863f);
                    sun.intensity = 1.15f;
                    sun.shadows = LightShadows.Soft;
                    sun.shadowStrength = .8f;
                }
                RenderSettings.ambientMode = AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = new Color(.45f, .58f, .70f);
                RenderSettings.ambientEquatorColor = new Color(.34f, .37f, .39f);
                RenderSettings.ambientGroundColor = new Color(.19f, .17f, .15f);
                foreach (var particles in UnityEngine.Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None).Where(p => p.name == "Flames"))
                { FireRingVisuals.Apply(particles, fire); emitters++; }
                if (scene.name == "Football") FootballNetVisuals.Apply(GameObject.Find("Football goal installation").transform);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            const string prefabPath = "Assets/FreeFall/Ring.prefab";
            var prefab = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                foreach (var particles in prefab.GetComponentsInChildren<ParticleSystem>()) FireRingVisuals.Apply(particles, fire);
                PrefabUtility.SaveAsPrefabAsset(prefab, prefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(prefab); }
            AssetDatabase.SaveAssets();
            return $"Refreshed seven stunt lighting setups, {emitters} scene ring effects and the Free Fall ring prefab; course geometry unchanged";
        }
        finally { EditorSceneManager.RestoreSceneManagerSetup(setup); }
    }
}
