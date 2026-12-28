using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class ImpactSurfaceAuthoring
{
    [MenuItem("Tools/Audio/Label Missing Impact Surfaces")]
    static void LabelActiveScene()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play Mode before labeling surfaces.");
        var scene = SceneManager.GetActiveScene();
        LabelScene(scene);
        EditorSceneManager.MarkSceneDirty(scene);
    }

    public static void LabelScene(Scene scene)
    {
        foreach (var root in scene.GetRootGameObjects()) LabelHierarchy(root);
    }

    public static void LabelHierarchy(GameObject root)
    {
        foreach (var collider in root.GetComponentsInChildren<Collider>(true))
        {
            if (collider.GetComponentInParent<ImpactSurface>(true)) continue;
            ImpactSurface.Set(collider.gameObject, InferMaterial(collider));
        }
    }

    // Only an authoring default. Runtime audio reads the editable component, never object names.
    static ImpactMaterial InferMaterial(Collider collider)
    {
        var renderer = collider.GetComponent<Renderer>() ?? collider.GetComponentInChildren<Renderer>(true);
        string materials = renderer ? string.Join(" ", renderer.sharedMaterials.Where(m => m).Select(m => m.name)).ToLowerInvariant() : "";
        if (materials.Contains("pin white") || materials.Contains("pin stripe")) return ImpactMaterial.Pins;
        if (materials.Contains("wood")) return ImpactMaterial.Wood;
        if (materials.Contains("glass")) return ImpactMaterial.Glass;
        string[] metals = { "steel", "metal", "cargo_container", "dockyardcar", "afrc", "goal enamel", "launch deck", "launch paint", "quay safety barrier", "fence warning" };
        return metals.Any(materials.Contains) ? ImpactMaterial.Metal : ImpactMaterial.Concrete;
    }
}
