using System;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class CheckRingRevamp
{
    static bool driveFromStart, unchargedDrive;
    const BindingFlags F = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    static T Read<T>(object owner, string name) => (T)(owner.GetType().GetProperty(name, F)?.GetValue(owner) ?? owner.GetType().GetField(name, F).GetValue(owner));
    static object Call(object owner, string name, params object[] args) => owner.GetType().GetMethod(name, F).Invoke(owner, args);
    static IReadOnlyList<Rigidbody> Bodies(StuntManager game) => Read<IReadOnlyList<Rigidbody>>(TestAccess.Get(game, "driver"), "Bodies");
    static float Mass(StuntManager game) => Read<float>(TestAccess.Get(game, "driver"), "TotalMass");
    static Rigidbody Chest(StuntManager game) => Read<Rigidbody>(TestAccess.Get(game, "driver"), "ChestBody");
    static void Check(bool value, string message) { if (!value) throw new Exception(message); }
    static async Task<StuntManager> Load()
    {
        var load = SceneManager.LoadSceneAsync("RingOfFire");
        while (!load.isDone) await Task.Delay(20);
        await Task.Delay(100);
        var game = UnityEngine.Object.FindAnyObjectByType<StuntManager>();
        game.enabled = false;
        return game;
    }
    public static async Task<string> Main()
    {
        var mode = Physics.simulationMode;
        var random = UnityEngine.Random.state;
        try
        {
            var game = await Load();
            Physics.simulationMode = SimulationMode.Script;
            var rings = (LineRenderer[])TestAccess.Get(game, "ringRims");
            var deck = (BoxCollider)TestAccess.Get(game, "landingDeck");
            Check((Transform)TestAccess.Get(game, "CameraIgnoredObstacles") == rings[0].transform.parent, "Camera does not exclude ring structures");
            Check(rings.Length == 14 && rings.Max(r => r.transform.position.y) > 100f, "Course does not have a high, 14-ring arc");
            Check(rings.Take(7).All(r => r.transform.forward.y > 0f) && rings.Skip(7).All(r => r.transform.forward.y < 0f), "Ring planes do not follow ascent/descent");
            Check(rings.Max(r => r.transform.position.x) - rings.Min(r => r.transform.position.x) > 7f, "Course does not need lateral steering");
            Check(deck && (Collider)TestAccess.Get(game, "LandingSurface") == deck, "Separate landing deck is not tracked");
            Check(!Physics.Raycast(new Vector3(0f, 10f, 150f), Vector3.down, 9f), "The old solid runway still fills the flight gap");
            var passages = new FireRingCourse(rings);
            foreach (var ring in rings)
            {
                int before = passages.Hits;
                Vector3 normal = ring.transform.forward, center = ring.transform.position;
                passages.CheckPassage(center - normal * 2f, center + normal * 2f);
                Check(passages.Hits == before + 1, "Rotated hoop did not score");
                passages.CheckPassage(center - normal * 2f, center + normal * 2f);
                Check(passages.Hits == before + 1, "Hoop scored twice");
            }
            var misses = new FireRingCourse(rings);
            foreach (var ring in rings)
            {
                var center = ring.transform.TransformPoint(new Vector3(9f, 0f, 0f));
                misses.CheckPassage(center - ring.transform.forward * 2f, center + ring.transform.forward * 2f);
            }
            Check(misses.Hits == 0, "Passing outside a hoop scored");
            var car = ((Rigidbody)TestAccess.Get(game, "carBody"));
            car.constraints = RigidbodyConstraints.None;
            car.interpolation = RigidbodyInterpolation.None;
            car.position = new Vector3(0f, .8f, 9f);
            car.transform.position = car.position;
            car.linearVelocity = Vector3.forward * 40f;
            Physics.SyncTransforms();
            TestAccess.Run(game, "Launch", 1f);
            car.constraints = RigidbodyConstraints.FreezeAll;
            var bodies = Bodies(game);
            foreach (float vertical in new[] { 8f, -8f })
                foreach (var input in new[] { Vector2.right, Vector2.left, Vector2.up, Vector2.down })
                {
                    foreach (var body in bodies)
                    {
                        body.position += Vector3.up * 150f;
                        body.linearVelocity = Vector3.forward * 32f + Vector3.up * vertical;
                        body.angularVelocity = Vector3.zero;
                    }
                    TestAccess.Set(game, "stick", input);
                    Vector3 before = bodies.Aggregate(Vector3.zero, (v, b) => v + b.linearVelocity * b.mass) / Mass(game);
                    Check((bool)TestAccess.Get(game, "CanAirSteer") && Read<bool>(Call(game, "CaptureHud", true), "CanAirSteer"), "Joystick unavailable during ascent/descent");
                    for (int step = 0; step < 15; step++)
                    {
                        TestAccess.Run(game, "FixedUpdate");
                        Physics.Simulate(Time.fixedDeltaTime);
                    }
                    Vector3 after = bodies.Aggregate(Vector3.zero, (v, b) => v + b.linearVelocity * b.mass) / Mass(game);
                    Vector3 change = Vector3.ProjectOnPlane(after - before, Vector3.up);
                    Check(Vector3.Dot(change, new Vector3(input.x, 0f, input.y)) > .2f, "Physical air steering failed: " + vertical + " / " + input);
                }
            TestAccess.Run(game, "ToggleMenu");
            Check(GameplayTimePaused(), "Pause did not stop the air course");
            TestAccess.Run(game, "ToggleMenu");
            TestAccess.Get(game, "landingDetector").GetType().GetField("<LandedAt>k__BackingField", F).SetValue(TestAccess.Get(game, "landingDetector"), Time.fixedTime);
            Check(!(bool)TestAccess.Get(game, "CanAirSteer") && !Read<bool>(Call(game, "CaptureHud", true), "CanAirSteer"), "Joystick remains active after landing");
            return "PASS: high arc, two packs, tilted ring passage and no duplicates/misses, separate deck and open-water gap, eight physical steering directions across ascent/descent, pause and landing guards";
        }
        finally
        {
            Physics.simulationMode = mode;
            Time.timeScale = 1f;
            UnityEngine.Random.state = random;
            SceneManager.LoadScene("MainMenu");
        }
    }
    static bool GameplayTimePaused() => Time.timeScale == 0f;

    public static async Task<string> Flight()
    {
        var mode = Physics.simulationMode;
        var records = typeof(Records).GetField("shared", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
        var previous = records.GetValue(null);
        string folder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "crashout-rings-" + Guid.NewGuid().ToString("N"));
        try
        {
            records.SetValue(null, new Records(System.IO.Path.Combine(folder, "records.json")));
            var game = await Load();
            Physics.simulationMode = SimulationMode.Script;
            var car = (Rigidbody)TestAccess.Get(game, "carBody");
            if (driveFromStart)
            {
                car.constraints = (RigidbodyConstraints)TestAccess.Get(game, "drivingConstraints");
                var phase = game.GetType().GetField("phase", F);
                phase.SetValue(game, Enum.Parse(phase.FieldType, unchargedDrive ? "Driving" : "Aiming"));
                TestAccess.Set(game, "aimStartedAt", Time.unscaledTime - 2f);
                TestAccess.Set(game, "throttle", 1f);
                for (int step = 0; step < 1200 && !(bool)TestAccess.Get(game, "IsFlying"); step++)
                {
                    TestAccess.Run(game, "FixedUpdate");
                    Physics.Simulate(Time.fixedDeltaTime);
                }
                Check((bool)TestAccess.Get(game, "IsFlying"), "Driving into the launch fence did not eject the player");
            }
            else
            {
                car.constraints = RigidbodyConstraints.None;
                car.interpolation = RigidbodyInterpolation.None;
                car.position = new Vector3(0f, .8f, 9f);
                ((Transform)TestAccess.Get(game, "car")).position = car.position;
                car.linearVelocity = Vector3.forward * 40f;
                Physics.SyncTransforms();
                TestAccess.Run(game, "Launch", 1f);
            }
            car.constraints = RigidbodyConstraints.FreezeAll;
            Vector3 launchPosition = Chest(game).position;
            var target = (Transform)TestAccess.Get(game, "landingTarget");
            var route = (LineRenderer[])TestAccess.Get(game, "ringRims");
            var damage = TestAccess.Get(game, "boneDamage");
            Call(TestAccess.Get(game, "driver"), "ApplyPhysicsPose");
            TestAccess.Run(game, "Follow", true);
            float maxHeight = 0f;
            int ticks = 0;
            bool capturedLanding = false;
            Vector3 previousCameraOffset = Vector3.zero;
            float largestCameraShift = 0f;
            for (; ticks < 1100 && (bool)TestAccess.Get(game, "IsFlying"); ticks++)
            {
                float t = ticks * Time.fixedDeltaTime;
                Vector3 chest = Chest(game).position;
                float lookAheadZ = chest.z + 32f * .45f;
                int next = Array.FindIndex(route, ring => ring.transform.position.z > lookAheadZ);
                Vector3 a = next == 0 ? launchPosition : next < 0 ? route[route.Length - 1].transform.position : route[next - 1].transform.position;
                Vector3 b = next < 0 ? target.position : route[next].transform.position;
                float x = Mathf.Lerp(a.x, b.x, Mathf.InverseLerp(a.z, b.z, lookAheadZ));
                float adjustX = Mathf.Clamp((x - chest.x) * 2f / 9f, -1f, 1f);
                TestAccess.Set(game, "stick", new Vector2(adjustX, 0f));
                TestAccess.Run(game, "FixedUpdate");
                Physics.Simulate(Time.fixedDeltaTime);
                Call(damage, "Tick", Time.fixedDeltaTime);
                Call(TestAccess.Get(game, "driver"), "ApplyPhysicsPose");
                TestAccess.Run(game, "Follow", false);
                Vector3 cameraOffset = ((Camera)TestAccess.Get(game, "cam")).transform.position - Chest(game).position;
                if (ticks > 50 && !(bool)TestAccess.Get(game, "HasLanded") && !(bool)TestAccess.Get(game, "HasSplash"))
                {
                    float shift = Vector3.Distance(previousCameraOffset, cameraOffset);
                    largestCameraShift = Mathf.Max(largestCameraShift, shift);
                    Check(shift < 2f, $"Camera jumped {shift:F2}m while passing rings at t={t:F2}, chest {Chest(game).position}, camera {((Camera)TestAccess.Get(game, "cam")).transform.position}");
                }
                previousCameraOffset = cameraOffset;
                if ((bool)TestAccess.Get(game, "HasLanded"))
                {
                    var camera = (Camera)TestAccess.Get(game, "cam");
                    var deck = (BoxCollider)TestAccess.Get(game, "landingDeck");
                    Check(camera.transform.position.y > deck.bounds.max.y + .35f, "Landing camera went under the deck");
                    Check(Vector3.Distance(camera.transform.position, Chest(game).position) > 2.5f, $"Landing camera entered the ragdoll: camera {camera.transform.position}, chest {Chest(game).position}, first landing {TestAccess.Get(game, "LandingPoint")}, hits {Read<int>(Call(game, "CaptureHud", true), "RingHits")}");
                    if (!capturedLanding) { Capture(camera, "/tmp/crashout-ring-landing.png"); capturedLanding = true; }
                }
                maxHeight = Mathf.Max(maxHeight, chest.y);
                if (unchargedDrive && (bool)TestAccess.Get(game, "HasSplash")) break;
                if (ticks == 150 || ticks == 340)
                {
                    Call(TestAccess.Get(game, "driver"), "ApplyPhysicsPose");
                    TestAccess.Run(game, "Follow", false);
                    Capture(((Camera)TestAccess.Get(game, "cam")), "/tmp/crashout-rings-" + ticks + ".png");
                }
            }
            Call(TestAccess.Get(game, "driver"), "ApplyPhysicsPose");
            TestAccess.Run(game, "Follow", false);
            Capture((Camera)TestAccess.Get(game, "cam"), "/tmp/crashout-ring-result-camera.png");
            var hud = Call(game, "CaptureHud", true);
            float distance = Vector2.Distance(new Vector2(((Vector3)TestAccess.Get(game, "LandingPoint")).x, ((Vector3)TestAccess.Get(game, "LandingPoint")).z), new Vector2(target.position.x, target.position.z));
            if (unchargedDrive)
            {
                Check((float)TestAccess.Get(game, "launchForce") == 0f, "Uncharged auto eject supplied free charge");
                Check(maxHeight < 80f && Read<int>(hud, "RingHits") < 14, "Uncharged auto eject can still clear the full course");
                return $"PASS: automatic ejection uses 0% charge; peak {maxHeight:F1}m, rings {Read<int>(hud, "RingHits")}/14; charging is required for the high course";
            }
            Check(Read<int>(hud, "RingHits") == 14, $"Reference flight missed rings: {Read<int>(hud, "RingHits")}/14; launch {launchPosition}; landed {(bool)TestAccess.Get(game, "HasLanded")}, bonus {Read<int>(hud, "TargetBonus")}");
            Check(Read<int>(hud, "TargetBonus") > 0 && (bool)TestAccess.Get(game, "HasLanded"), $"Reference flight missed the landing target: first landing {TestAccess.Get(game, "LandingPoint")}, distance {distance:F1}m");
            Check(!(bool)TestAccess.Get(game, "IsFlying"), "Reference flight did not settle into results");
            return $"PASS: Flight: {ticks * Time.fixedDeltaTime:F2}s, peak {maxHeight:F1}m, rings {Read<int>(hud, "RingHits")}/14, target bonus {Read<int>(hud, "TargetBonus")}, landed {(bool)TestAccess.Get(game, "HasLanded")}, distance {distance:F1}m, flying {(bool)TestAccess.Get(game, "IsFlying")}, max camera offset change {largestCameraShift:F2}m/step";
        }
        finally
        {
            Physics.simulationMode = mode;
            records.SetValue(null, previous);
            Time.timeScale = 1f;
            SceneManager.LoadScene("MainMenu");
        }
    }
    public static async Task<string> AutoEject()
    {
        driveFromStart = unchargedDrive = true;
        try { return await Flight(); }
        finally { driveFromStart = unchargedDrive = false; }
    }

    public static async Task<string> Driving()
    {
        driveFromStart = true;
        try { return await Flight(); }
        finally { driveFromStart = false; }
    }

    public static async Task<string> Variants()
    {
        int previous = PlayerPrefs.GetInt(VehicleLoadout.DriverKey, -1);
        var random = UnityEngine.Random.state;
        var results = new System.Collections.Generic.List<string>();
        try
        {
            for (int driver = 0; driver < 2; driver++)
                for (int seed = 0; seed < 3; seed++)
                {
                    PlayerPrefs.SetInt(VehicleLoadout.DriverKey, driver);
                    UnityEngine.Random.InitState(seed + 43);
                    results.Add($"driver {driver}, variation {seed}: " + await Flight());
                }
            return string.Join("\n", results);
        }
        finally
        {
            if (previous < 0) PlayerPrefs.DeleteKey(VehicleLoadout.DriverKey); else PlayerPrefs.SetInt(VehicleLoadout.DriverKey, previous);
            UnityEngine.Random.state = random;
        }
    }

    public static async Task<string> Overview()
    {
        var game = await Load();
        var camera = (Camera)TestAccess.Get(game, "cam");
        camera.farClipPlane = 1500f;
        camera.transform.position = new Vector3(-300f, 200f, 100f);
        camera.transform.LookAt(new Vector3(0f, 35f, 150f));
        camera.fieldOfView = 58f;
        Capture(camera, "/tmp/crashout-ring-overview.png");
        return "/tmp/crashout-ring-overview.png";
    }

    static void Capture(Camera camera, string path)
    {
        var rt = RenderTexture.GetTemporary(1280, 720, 24);
        var previous = RenderTexture.active;
        var target = camera.targetTexture;
        var texture = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        try
        {
            camera.targetTexture = rt; camera.Render(); RenderTexture.active = rt;
            texture.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); texture.Apply();
            System.IO.File.WriteAllBytes(path, texture.EncodeToPNG());
        }
        finally
        {
            camera.targetTexture = target; RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(rt); UnityEngine.Object.Destroy(texture);
        }
    }
}
