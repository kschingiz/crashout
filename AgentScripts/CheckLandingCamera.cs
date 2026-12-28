using System;
using System.Reflection;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class CheckLandingCamera
{
    const BindingFlags F = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    static void Check(bool value, string message) { if (!value) throw new Exception(message); }
    static void Safe(Camera camera, Vector3 focus, float ground, string label)
    {
        Check(camera.transform.position.y > ground + .35f, label + ": camera went below the deck at " + camera.transform.position);
        Check(Vector3.Distance(camera.transform.position, focus) > 2.5f, label + ": camera entered the ragdoll at " + camera.transform.position);
        var corners = new Vector3[4];
        camera.CalculateFrustumCorners(new Rect(0, 0, 1, 1), camera.nearClipPlane, Camera.MonoOrStereoscopicEye.Mono, corners);
        foreach (var corner in corners)
            Check(camera.transform.TransformPoint(corner).y > ground + .01f, label + ": near plane cuts through the deck");
    }
    public static string Geometry()
    {
        var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        floor.name = "Camera regression floor";
        floor.transform.position = new Vector3(1000f, -.5f, 1000f);
        floor.transform.localScale = new Vector3(80f, 1f, 100f);
        var cameraObject = new GameObject("Camera regression probe");
        var rig = new GameObject("Camera regression rig");
        var camera = cameraObject.AddComponent<Camera>();
        camera.nearClipPlane = .3f;
        camera.aspect = 1280f / 576f;
        var type = typeof(StuntManager).Assembly.GetType("GameplayCamera");
        var frameType = type.GetNestedType("Frame");
        var follow = type.GetMethod("Follow");
        void Pose(object controller, Vector3 focus, Vector3 heading, bool snap)
        {
            var frame = Activator.CreateInstance(frameType);
            void Set(string name, object value) => frameType.GetField(name).SetValue(frame, value);
            Set("Flying", true); Set("FlightPath", true); Set("DistanceCourse", true); Set("JumpEvent", true);
            Set("Focus", focus); Set("Heading", heading); Set("RigRoot", rig.transform);
            follow.Invoke(controller, new object[] { frame, snap });
        }
        try
        {
            Physics.SyncTransforms();
            foreach (float height in new[] { .35f, -.05f })
            foreach (var heading in new[] { new Vector3(0, 46, 32).normalized, new Vector3(0, 1, .1f).normalized, new Vector3(0, -.9f, .5f).normalized })
            {
                object controller = Activator.CreateInstance(type, new object[] { camera });
                Vector3 focus = new Vector3(1000f, height, 1000f);
                Pose(controller, focus, heading, true);
                Safe(camera, focus, 0f, "Launch/bounce/descent " + heading);
                camera.transform.position = focus + Vector3.down * 2f;
                Pose(controller, focus, heading, false);
                Safe(camera, focus, 0f, "Smoothed recovery " + heading);
            }
            return "PASS: launch/bounce/descent and below-ground smoothing recovery keep the camera and wide-screen near plane above the deck and outside the body";
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(floor);
            UnityEngine.Object.DestroyImmediate(cameraObject);
            UnityEngine.Object.DestroyImmediate(rig);
        }
    }
    public static async Task<string> Main()
    {
        Geometry();
        var load = SceneManager.LoadSceneAsync("RingOfFire");
        while (!load.isDone) await Task.Delay(20);
        await Task.Delay(80);
        var game = UnityEngine.Object.FindAnyObjectByType<StuntManager>();
        game.enabled = false;
        TestAccess.Run(game, "Launch", 1f);
        var rig = TestAccess.Get(game, "driver");
        var chest = (Rigidbody)rig.GetType().GetProperty("ChestBody").GetValue(rig);
        var deck = (BoxCollider)TestAccess.Get(game, "landingDeck");
        var target = (Transform)TestAccess.Get(game, "landingTarget");
        var camera = (Camera)TestAccess.Get(game, "cam");
        camera.aspect = 1280f / 576f;
        Vector3 focus = target.position + Vector3.up * .35f;
        Vector3 shift = focus - chest.position;
        foreach (Rigidbody body in (System.Collections.IEnumerable)rig.GetType().GetProperty("Bodies").GetValue(rig)) body.position += shift;
        rig.GetType().GetMethod("ApplyPhysicsPose").Invoke(rig, null);
        chest.linearVelocity = Vector3.up * 30f;
        var detector = TestAccess.Get(game, "landingDetector");
        detector.GetType().GetField("<LandedAt>k__BackingField", F).SetValue(detector, Time.fixedTime);
        var records = typeof(Records).GetField("shared", BindingFlags.Static | BindingFlags.NonPublic);
        object previousRecords = records.GetValue(null);
        string folder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "crashout-camera-" + Guid.NewGuid().ToString("N"));
        records.SetValue(null, new Records(System.IO.Path.Combine(folder, "records.json")));
        try
        {
            Physics.SyncTransforms();
            TestAccess.Run(game, "Follow", true);
            Safe(camera, chest.position, deck.bounds.max.y, "Actual landing");
            TestAccess.Run(game, "FinishShot");
            TestAccess.Run(game, "Follow", true);
            Safe(camera, chest.position, deck.bounds.max.y, "Results screen");
            return "PASS: collision geometry and smoothed recovery; real Ring of Fire landing and results stay above the deck, outside the ragdoll, with a clear wide-screen near plane";
        }
        finally
        {
            records.SetValue(null, previousRecords);
            SceneManager.LoadScene("MainMenu");
            if (System.IO.Directory.Exists(folder)) System.IO.Directory.Delete(folder, true);
        }
    }
}
