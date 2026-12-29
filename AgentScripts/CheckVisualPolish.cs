using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class CheckVisualPolish
{
    const BindingFlags F = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    static object Call(object owner, string name, params object[] args) => owner.GetType().GetMethod(name, F).Invoke(owner, args);
    public static Task<string> Before() => Capture("before");
    public static Task<string> After() => Capture("after");
    static async Task<string> Capture(string prefix)
    {
        var mode = Physics.simulationMode; float scale = Time.timeScale;
        int previousDriver = PlayerPrefs.GetInt(VehicleLoadout.DriverKey, -1), previousCar = PlayerPrefs.GetInt(VehicleLoadout.CarKey, -1);
        var random = UnityEngine.Random.state;
        var poseField = typeof(StuntManager).Assembly.GetType("DriverRig").GetField("previousPose", BindingFlags.NonPublic | BindingFlags.Static);
        var previousPose = poseField.GetValue(null);
        try
        {
            PlayerPrefs.SetInt(VehicleLoadout.DriverKey, 0); PlayerPrefs.SetInt(VehicleLoadout.CarKey, 0);
            poseField.SetValue(null, -1); UnityEngine.Random.InitState(42);
            var load = SceneManager.LoadSceneAsync("FreeFall"); while (!load.isDone) await Task.Delay(20);
            await Task.Delay(100);
            var game = UnityEngine.Object.FindAnyObjectByType<StuntManager>(); game.enabled = false;
            Physics.simulationMode = SimulationMode.Script;
            var car = (Rigidbody)TestAccess.Get(game, "carBody"); car.interpolation = RigidbodyInterpolation.None;
            car.position = new Vector3(0, FreeFallCourse.SpawnHeight + 3.2f, 9); car.transform.position = car.position;
            Physics.SyncTransforms(); TestAccess.Run(game, "Launch", 1f); car.constraints = RigidbodyConstraints.FreezeAll;
            Time.timeScale = 0f;
            var course = UnityEngine.Object.FindAnyObjectByType<FreeFallCourse>();
            var rig = TestAccess.Get(game, "driver");
            var bodies = ((IEnumerable)rig.GetType().GetProperty("Bodies").GetValue(rig)).Cast<Rigidbody>().ToArray();
            var chest = (Rigidbody)rig.GetType().GetProperty("ChestBody").GetValue(rig);
            foreach (var ring in course.LaunchRings) Call(ring, "CheckPassage", ring.transform.position - ring.transform.forward, ring.transform.position + ring.transform.forward);
            var camera = (Camera)TestAccess.Get(game, "cam");
            string folder = Path.GetFullPath("output/visual-polish"); Directory.CreateDirectory(folder);
            foreach (float height in new[] { 2300f, 2170f })
            {
                Vector3 offset = new Vector3(0, height, 203) - chest.position;
                foreach (var body in bodies) { body.interpolation = RigidbodyInterpolation.None; Vector3 position = body.position + offset; body.transform.position = position; body.position = position; body.linearVelocity = Vector3.down * 38f; }
                Physics.SyncTransforms();
                Call(course, "Step", game, chest.position, chest.position, bodies, true);
                foreach (var effect in course.Obstacles.Where(o => o.gameObject.activeSelf).SelectMany(o => o.GetComponentsInChildren<ParticleSystem>()))
                { effect.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); effect.useAutoRandomSeed = false; effect.randomSeed = 42; effect.Simulate(.8f, true, true); }
                Call(rig, "ApplyPhysicsPose"); TestAccess.Run(game, "Follow", true);
                game.enabled = true;
                int frame = Time.frameCount; await Task.Delay(150);
                if (Time.frameCount <= frame) throw new Exception("Game view did not advance");
                if (prefix == "after")
                {
                    var nextRing = course.Obstacles.First(o => o.Kind == FreeFallObstacle.Type.Ring && o.gameObject.activeSelf && !o.Scored);
                    var rim = nextRing.GetComponent<LineRenderer>();
                    for (int vertex = 0; vertex < rim.positionCount; vertex++)
                    {
                        var viewport = camera.WorldToViewportPoint(rim.transform.TransformPoint(rim.GetPosition(vertex)));
                        if (viewport.z <= 0 || viewport.x < .03f || viewport.x > .97f || viewport.y < .04f || viewport.y > .95f)
                            throw new Exception("Upcoming ring opening is clipped by the gameplay camera");
                    }
                }
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, prefix + (height > 2200 ? "-wide.png" : "-near.png")));
                await Task.Delay(150); game.enabled = false;
            }
            var bonus = course.Obstacles.First(o => o.Kind == FreeFallObstacle.Type.Ring && o.gameObject.activeSelf && !o.Scored);
            Call(course, "Award", bonus, "RING PASS", 250);
            game.enabled = true; await Task.Delay(100);
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, prefix + "-feedback.png")); await Task.Delay(100); game.enabled = false;
            camera.transform.position = chest.position + new Vector3(-2f, 1f, -3f); camera.transform.LookAt(chest.position);
            Render(camera, Path.Combine(folder, prefix + "-character.png"));
            return $"Captured {prefix} gameplay/near-target/character frames. HDR={camera.allowHDR}, cameraMSAA={camera.allowMSAA}, pipeline={(UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline ? "SRP" : "Built-in")}";
        }
        finally
        {
            Time.timeScale = scale; Physics.simulationMode = mode; UnityEngine.Random.state = random; poseField.SetValue(null, previousPose);
            if (previousDriver < 0) PlayerPrefs.DeleteKey(VehicleLoadout.DriverKey); else PlayerPrefs.SetInt(VehicleLoadout.DriverKey, previousDriver);
            if (previousCar < 0) PlayerPrefs.DeleteKey(VehicleLoadout.CarKey); else PlayerPrefs.SetInt(VehicleLoadout.CarKey, previousCar);
            SceneManager.LoadScene("MainMenu");
        }
    }
    public static async Task<string> SkyFire()
    {
        var load = SceneManager.LoadSceneAsync("FreeFall"); while (!load.isDone) await Task.Delay(20); await Task.Delay(100);
        var game = UnityEngine.Object.FindAnyObjectByType<StuntManager>(); game.enabled = false;
        try
        {
            var course = UnityEngine.Object.FindAnyObjectByType<FreeFallCourse>();
            var ring = course.LaunchRings[3].transform;
            foreach (var particles in course.LaunchRings.SelectMany(r => r.GetComponentsInChildren<ParticleSystem>()))
            { particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); particles.useAutoRandomSeed = false; particles.randomSeed = 42; particles.Simulate(.8f, true, true); }
            var camera = (Camera)TestAccess.Get(game, "cam");
            camera.transform.position = ring.position - ring.forward * 22f; camera.transform.LookAt(ring.position); camera.fieldOfView = 60f;
            Render(camera, Path.GetFullPath("output/visual-polish/fire-sky.png"));
            Render(camera, Path.GetFullPath("output/visual-polish/fire-sky-sdr.png"), false);
            return "Captured orange fire against a bright sky with the finishing pass enabled";
        }
        finally { SceneManager.LoadScene("MainMenu"); }
    }

    public static async Task<string> Verify()
    {
        var errors = new System.Collections.Generic.List<string>();
        Application.LogCallback listener = (message, trace, type) => { if (type is LogType.Error or LogType.Exception or LogType.Assert) errors.Add(message); };
        Application.logMessageReceived += listener;
        int scenes = 0;
        try
        {
            foreach (StuntKind kind in Enum.GetValues(typeof(StuntKind)))
            {
                var load = SceneManager.LoadSceneAsync(kind.ToString()); while (!load.isDone) await Task.Delay(20);
                await Task.Delay(100);
                var game = UnityEngine.Object.FindAnyObjectByType<StuntManager>(); game.enabled = false;
                var camera = (Camera)TestAccess.Get(game, "cam");
                var finish = camera.GetComponent<CameraFinish>();
                if (!finish || camera.GetComponents<CameraFinish>().Length != 1 || !camera.allowMSAA || !camera.allowHDR)
                    throw new Exception(kind + ": finishing pass/HDR/AA setup is invalid");
                var material = (Material)typeof(CameraFinish).GetField("material", F).GetValue(finish);
                if (!material || material.passCount != 3 || !material.shader.isSupported) throw new Exception("Camera effect shader is missing or unsupported");
                bool hdr = (bool)typeof(CameraFinish).GetField("previousHdr", F).GetValue(finish);
                bool msaa = (bool)typeof(CameraFinish).GetField("previousMsaa", F).GetValue(finish);
                finish.enabled = false;
                if (camera.allowHDR != hdr || camera.allowMSAA != msaa) throw new Exception("Disabling effects did not restore camera settings");
                finish.enabled = true;
                foreach (var particles in UnityEngine.Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None).Where(p => p.name == "Flames"))
                {
                    var rim = particles.GetComponentInParent<LineRenderer>();
                    var glow = rim.transform.Find("Ring glow");
                    if (!glow || glow.GetComponentsInChildren<Collider>().Length != 0 || !glow.GetComponent<LineRenderer>().loop ||
                        particles.GetComponent<ParticleSystemRenderer>().renderMode != ParticleSystemRenderMode.Billboard || particles.main.maxParticles != 180)
                        throw new Exception("Ring visibility effect is incomplete or changed physical/budget constraints");
                }
                Render(camera, Path.GetFullPath("output/visual-polish/verify-" + kind + ".png"));
                scenes++;
            }
            foreach (string name in new[] { "Hidden/Crashout/Camera finish", "Crashout/Ring glow", "Crashout/Stunt flame", "Crashout/Harbor Ripples", "Crashout/Goal net" })
                foreach (var error in UnityEditor.ShaderUtil.GetShaderMessages(Shader.Find(name)))
                    if (error.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error) throw new Exception(name + ": " + error.message);
            if (errors.Count != 0) throw new Exception(string.Join("; ", errors));
            return $"PASS: {scenes} scenes render through supported three-pass effects, camera settings restore correctly, rings use camera-facing flames and non-colliding emissive cores, particle budget unchanged, zero console/shader errors";
        }
        finally { Application.logMessageReceived -= listener; SceneManager.LoadScene("MainMenu"); }
    }

    static void Render(Camera camera, string path, bool hdr = true)
    {
        var rt = RenderTexture.GetTemporary(1280, 720, 24, hdr ? RenderTextureFormat.DefaultHDR : RenderTextureFormat.ARGB32);
        var view = RenderTexture.GetTemporary(1280, 720, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var previous = camera.targetTexture; var active = RenderTexture.active;
        var image = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        try
        {
            camera.targetTexture = rt; camera.Render(); camera.Render();
            bool write = GL.sRGBWrite;
            try { GL.sRGBWrite = true; Graphics.Blit(rt, view); }
            finally { GL.sRGBWrite = write; }
            RenderTexture.active = view;
            image.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); image.Apply(); File.WriteAllBytes(path, image.EncodeToPNG());
        }
        finally { camera.targetTexture = previous; RenderTexture.active = active; RenderTexture.ReleaseTemporary(rt); RenderTexture.ReleaseTemporary(view); UnityEngine.Object.Destroy(image); }
    }
}
