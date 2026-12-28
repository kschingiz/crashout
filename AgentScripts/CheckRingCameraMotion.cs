using System;
using System.Reflection;
using UnityEngine;

public static class CheckRingCameraMotion
{
    public static string Main()
    {
        var type = typeof(StuntManager).Assembly.GetType("GameplayCamera");
        var frameType = type.GetNestedType("Frame");
        var cameraObject = new GameObject("Ring camera probe");
        var root = new GameObject("Ring camera structures");
        var rig = new GameObject("Ring camera rig");
        var camera = cameraObject.AddComponent<Camera>();
        camera.aspect = 1280f / 576f;
        camera.nearClipPlane = .3f;
        var shape = GameObject.CreatePrimitive(PrimitiveType.Cube);
        shape.transform.SetParent(root.transform);
        shape.transform.position = new Vector3(1000f, 30f, 990f);
        shape.transform.localScale = new Vector3(2f, .3f, 2f);
        var frame = Activator.CreateInstance(frameType);
        void Set(string name, object value) => frameType.GetField(name).SetValue(frame, value);
        Set("Flying", true); Set("FlightPath", true); Set("DistanceCourse", true); Set("JumpEvent", true);
        Set("Focus", new Vector3(1000f, 20f, 1000f)); Set("Heading", Vector3.forward); Set("RigRoot", rig.transform);
        frameType.GetField("IgnoredObstacles")?.SetValue(frame, root.transform);
        object controller = Activator.CreateInstance(type, new object[] { camera });
        void Follow() => type.GetMethod("Follow").Invoke(controller, new object[] { frame, true });
        try
        {
            root.SetActive(false); Physics.SyncTransforms(); Follow();
            Vector3 clear = camera.transform.position;
            root.SetActive(true); Physics.SyncTransforms(); Follow();
            float lift = Vector3.Distance(clear, camera.transform.position);
            if (lift > .01f) throw new Exception("Ring top caused a camera jump of " + lift.ToString("F2") + "m");
            shape.transform.position = new Vector3(1000f, 21.7f, 995f);
            Physics.SyncTransforms(); Follow();
            if (Vector3.Distance(clear, camera.transform.position) > .01f) throw new Exception("Ring frame pulled the camera into the ragdoll");
            if (!shape.GetComponent<Collider>().enabled || shape.GetComponent<Collider>().isTrigger)
                throw new Exception("Camera exclusion removed physical ring collisions");
            return "PASS: ring tops and frames do not change camera framing; physical ring colliders remain solid";
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(cameraObject);
            UnityEngine.Object.DestroyImmediate(root);
            UnityEngine.Object.DestroyImmediate(rig);
        }
    }
}
