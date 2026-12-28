using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class CheckStuntScenes
{
    public static string Main()
    {
        if (EditorApplication.isPlaying) throw new Exception("Scene validation requires stopped Play Mode.");
        var setup = EditorSceneManager.GetSceneManagerSetup();
        int checkedScenes = 0;
        try
        {
            foreach (StuntKind kind in Enum.GetValues(typeof(StuntKind)))
            {
                var scene = EditorSceneManager.OpenScene(StuntCatalog.Get(kind).ScenePath);
                var managers = UnityEngine.Object.FindObjectsByType<StuntManager>(FindObjectsSortMode.None);
                if (managers.Length != 1) throw new Exception(kind + ": expected one manager");
                var manager = managers.Single();
                var events = manager.GetComponents<StuntEvent>();
                if (events.Length != 1 || events[0].Kind != kind || events[0].GetType().Name != "Stunt" + kind)
                    throw new Exception(kind + ": wrong event component");
                var shared = new SerializedObject(manager);
                foreach (string field in new[] { "pins", "ringRims", "jumpCourse", "football", "freeFall", "dartboard", "eventKind" })
                    if (shared.FindProperty(field) != null) throw new Exception("Event state still on manager: " + field);
                var state = new SerializedObject(events[0]);
                var property = state.GetIterator();
                while (property.NextVisible(true))
                {
                    if (property.propertyType == SerializedPropertyType.ObjectReference && property.objectReferenceValue == null)
                        throw new Exception(kind + ": missing event reference " + property.propertyPath);
                }
                foreach (var root in scene.GetRootGameObjects())
                    foreach (var transform in root.GetComponentsInChildren<Transform>(true))
                        if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(transform.gameObject) > 0)
                            throw new Exception(kind + ": missing script on " + transform.name);
                foreach (var root in scene.GetRootGameObjects())
                    foreach (var collider in root.GetComponentsInChildren<Collider>(true))
                        if (!collider.GetComponentInParent<ImpactSurface>(true))
                            throw new Exception(kind + ": unlabeled impact surface " + collider.name);
                checkedScenes++;
            }
        }
        finally { EditorSceneManager.RestoreSceneManagerSetup(setup); }
        return "PASS: " + checkedScenes + " scenes have one manager, the correct event, all course references and impact surfaces, and no missing scripts or event state on manager";
    }
}
