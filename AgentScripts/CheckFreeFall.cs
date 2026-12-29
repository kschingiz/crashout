using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class CheckFreeFall
{
    static bool driveFromStart, knockbackRun;
    static float launchCharge = 1f;
    const BindingFlags F = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    static void Check(bool value, string message) { if (!value) throw new Exception(message); }
    static object Call(object owner, string name, params object[] args) => owner.GetType().GetMethod(name, F).Invoke(owner, args);
    static Rigidbody[] Bodies(StuntManager game) => ((IEnumerable)TestAccess.Get(game, "driver").GetType().GetProperty("Bodies").GetValue(TestAccess.Get(game, "driver"))).Cast<Rigidbody>().ToArray();
    static Rigidbody Chest(StuntManager game) => (Rigidbody)TestAccess.Get(game, "driver").GetType().GetProperty("ChestBody").GetValue(TestAccess.Get(game, "driver"));
    static async Task<StuntManager> Load()
    {
        var load = SceneManager.LoadSceneAsync("FreeFall");
        while (!load.isDone) await Task.Delay(20);
        await Task.Delay(100);
        var game = UnityEngine.Object.FindAnyObjectByType<StuntManager>();
        game.enabled = false;
        return game;
    }
    static void EdgeLaunch(StuntManager game)
    {
        var car = (Rigidbody)TestAccess.Get(game, "carBody");
        if (driveFromStart)
        {
            car.constraints = (RigidbodyConstraints)TestAccess.Get(game, "drivingConstraints");
            car.interpolation = RigidbodyInterpolation.None;
            var phase = game.GetType().GetField("phase", F);
            phase.SetValue(game, Enum.Parse(phase.FieldType, "Aiming"));
            TestAccess.Set(game, "aimStartedAt", Time.unscaledTime - 2f);
            TestAccess.Set(game, "throttle", 1f);
            for (int step = 0; step < 1200 && TestAccess.Get(game, "phase").ToString() != "Flying"; step++)
            {
                TestAccess.Run(game, "FixedUpdate");
                Physics.Simulate(Time.fixedDeltaTime);
            }
            Check(TestAccess.Get(game, "phase").ToString() == "Flying", "Car did not reach the ramp/ejection fence");
            car.constraints = RigidbodyConstraints.FreezeAll;
            return;
        }
        car.constraints = RigidbodyConstraints.None;
        car.interpolation = RigidbodyInterpolation.None;
        car.position = new Vector3(0f, FreeFallCourse.SpawnHeight + 3.2f, 9f);
        ((Transform)TestAccess.Get(game, "car")).position = car.position;
        Physics.SyncTransforms();
        TestAccess.Run(game, "Launch", launchCharge);
        car.constraints = RigidbodyConstraints.FreezeAll;
    }
    public static async Task<string> Main()
    {
        var game = await Load();
        try
        {
            var course = UnityEngine.Object.FindAnyObjectByType<FreeFallCourse>();
            Check(((Transform)TestAccess.Get(game, "car")).gameObject.activeSelf && TestAccess.Get(game, "phase").ToString() == "Countdown", "Demo did not start with the car countdown");
            Check(((BoxCollider)TestAccess.Get(game, "runwayFloor")).bounds.max.y >= 2280f, "Launch platform is too low for a minute of falling");
            Check(course.LaunchRings.Count == 7 && course.LandingDeck.bounds.max.y < 1f, "Intro rings/ground landing deck are missing");
            var countdownHud = Call(game, "CaptureHud", true);
            Check((float)countdownHud.GetType().GetField("Altitude").GetValue(countdownHud) > 2200f, "Pre-ejection altitude is missing or measured from the runway");
            EdgeLaunch(game);
            Check(course.Obstacles.Count == 27 && course.Obstacles.Count(o => o.Kind == FreeFallObstacle.Type.Crate) == 9 && course.Obstacles.Count(o => o.Kind == FreeFallObstacle.Type.Ring) == 9 && course.Obstacles.Count(o => o.Kind == FreeFallObstacle.Type.Dartboard) == 9, "Descent does not have nine rings, nine dartboards and nine bonus crates");
            Check(course.Obstacles.All(o => Mathf.Abs(o.transform.position.x - course.TargetPoint.x) <= 20.01f && Mathf.Abs(o.transform.position.z - course.TargetPoint.z) <= 20.01f), "Targets are outside steerable offsets");
            Check(course.Obstacles.Min(o => o.transform.position.y) >= 239f && course.Obstacles.Max(o => o.transform.position.y) < FreeFallCourse.SpawnHeight - 100f, "No clear final approach or transition space");
            var first = course.Obstacles[0];
            typeof(FreeFallCourse).GetProperty("Descending", F).SetValue(course, true);
            Vector3 approach = first.transform.position + new Vector3(40f, 210f, 0f);
            Call(course, "Step", game, approach, approach, Bodies(game), true);
            Check(!course.LandingRecovered && first.gameObject.activeSelf &&
                Mathf.Abs(first.transform.position.x - course.TargetPoint.x) <= 12.01f &&
                Mathf.Abs(first.transform.position.z - course.TargetPoint.z) <= 12.01f, "Upcoming encounter was revealed outside the shared course");
            Vector3 committed = first.transform.position;
            Call(course, "Step", game, approach + Vector3.right * 8f, approach + Vector3.right * 8f, Bodies(game), true);
            Check(first.transform.position == committed, "Visible target chased the player");
            var missed = course.Obstacles.First(o => o.Kind == FreeFallObstacle.Type.Ring);
            float rim = missed.GetComponent<LineRenderer>().GetPosition(0).magnitude + 1f;
            int beforeMiss = course.BonusScore;
            Call(missed, "CheckPassage", missed.transform.TransformPoint(new Vector3(rim, 0f, -1f)),
                missed.transform.TransformPoint(new Vector3(rim, 0f, 1f)));
            Check(!missed.Scored && course.BonusScore == beforeMiss, "Crossing outside the opening counted as a ring pass");
            foreach (var obstacle in course.LaunchRings.Concat(course.Obstacles.Where(o => o.Kind == FreeFallObstacle.Type.Ring)))
            {
                var normal = obstacle.transform.forward;
                int before = course.BonusScore;
                Call(obstacle, "CheckPassage", obstacle.transform.position - normal, obstacle.transform.position + normal);
                Call(obstacle, "CheckPassage", obstacle.transform.position - normal, obstacle.transform.position + normal);
                Check(course.BonusScore == before + 250, "Ring pass failed or scored twice");
            }
            var board = course.Obstacles.First(o => o.Kind == FreeFallObstacle.Type.Dartboard);
            board.gameObject.SetActive(true);
            var tile = board.GetComponentInChildren<DartTile>(true);
            int score = course.BonusScore;
            bool hit = (bool)Call(game, "ScoreDartTile", tile, Chest(game), 500, 38f);
            Check(hit && board.Scored && course.BonusScore == score + 500, "Dartboard hit failed");
            Check(!(bool)Call(game, "ScoreDartTile", tile, Chest(game), 500, 38f), "Dartboard scored twice");
            Check(!(bool)Call(game.Event, "ReadyToFinish", 10f, 200f), "A timer can end the demo before reaching ground");
            Check(!course.Landed, "An intro hoop or dartboard incorrectly counted as landing");
            return "PASS: sky ramp/car countdown, seven intro hoops, 18 bounded random descent targets plus nine bonus crates, clear final approach, physical scoring/idempotence, and no early timeout/false landing";
        }
        finally { SceneManager.LoadScene("MainMenu"); }
    }

    public static async Task<string> NaturalDrop()
    {
        var mode = Physics.simulationMode;
        var records = typeof(Records).GetField("shared", BindingFlags.Static | BindingFlags.NonPublic);
        var previous = records.GetValue(null);
        string folder = Path.Combine(Path.GetTempPath(), "crashout-freefall-demo-" + Guid.NewGuid().ToString("N"));
        try
        {
            records.SetValue(null, new Records(Path.Combine(folder, "records.json")));
            var game = await Load();
            Physics.simulationMode = SimulationMode.Script;
            EdgeLaunch(game);
            var course = UnityEngine.Object.FindAnyObjectByType<FreeFallCourse>();
            var bodies = Bodies(game);
            var chest = Chest(game);
            var damage = TestAccess.Get(game, "boneDamage");
            var initialHud = Call(game, "CaptureHud", true);
            Check((float)initialHud.GetType().GetField("Altitude").GetValue(initialHud) > 2200f, "Altitude starts relative to the sky runway instead of the landing deck");
            int landedSteps = 0;
            float elapsed = 0f, peak = 0f, fastest = 0f;
            bool seenDescent = false, knocked = false;

            Vector3 initialTarget = course.TargetPoint;
            var deckOffset = course.LandingDeck.transform.position - initialTarget;
            var landing = course.LandingDeck.transform.parent;
            var boundary = landing.Find("Left landing-deck boundary");
            var boundaryOffset = boundary.position - course.LandingDeck.transform.position;
            for (int step = 0; step < 7500 && TestAccess.Get(game, "phase").ToString() == "Flying"; step++)
            {
                if (knockbackRun && !knocked && course.DescentTime > 8f)
                {
                    knocked = true;
                    foreach (var body in bodies)
                    {
                        body.position += new Vector3(150f, 0f, 100f);
                        body.linearVelocity = new Vector3(60f, 50f, 40f);
                    }
                    Physics.SyncTransforms();
                    Call(course, "StabilizeImpact");
                    Call(course, "ObstacleImpact");
                    var mean = bodies.Aggregate(Vector3.zero, (sum, b) => sum + b.linearVelocity * (b.mass / bodies.Sum(p => p.mass)));
                    Check(mean.y <= 6.01f, "Ring impact relaunched the descending player upward");
                    Check(Vector3.ProjectOnPlane(mean, Vector3.up).magnitude <= 18.01f, "Ring impact still launches the player sideways");
                }
                Vector2 input = Vector2.zero;
                if (course.Descending && !course.Landed)
                {
                    var next = course.Obstacles.FirstOrDefault(o => !o.Scored && o.transform.position.y > course.TargetPoint.y + 60f && o.transform.position.y < chest.position.y - 1f);
                    var target = next ? next.transform.position : course.TargetPoint;
                    var delta = target - chest.position;
                    input = Vector2.ClampMagnitude(new Vector2(delta.x / 9f, delta.z / 8f) * 1.2f, 1f);
                }
                var camera = (Camera)TestAccess.Get(game, "cam");
                Vector3 previousEye = camera.transform.position;
                bool wasDescending = course.Descending;
                TestAccess.Set(game, "stick", input);
                TestAccess.Run(game, "FixedUpdate");
                Physics.Simulate(Time.fixedDeltaTime);
                Call(damage, "Tick", Time.fixedDeltaTime);
                Call(TestAccess.Get(game, "driver"), "ApplyPhysicsPose");
                TestAccess.Run(game, "Follow", false);
                if (!wasDescending && course.Descending) Check(Vector3.Distance(previousEye, camera.transform.position) < 4f, "Apex camera transition snapped");
                Check(Mathf.Abs(course.LandingDeck.bounds.max.y - course.GroundLevel) < .01f, "Landing deck rose above ground during flight");
                var hud = Call(game, "CaptureHud", true);
                float altitude = (float)hud.GetType().GetField("Altitude").GetValue(hud);
                float expectedAltitude = course.Landed ? 0f : Mathf.Max(0f, chest.position.y - course.GroundLevel);
                Check(Mathf.Abs(altitude - expectedAltitude) < .01f, "Altitude does not track ground-relative height: " + altitude);
                elapsed += Time.fixedDeltaTime;
                peak = Mathf.Max(peak, chest.position.y);
                float vertical = bodies.Sum(b => b.linearVelocity.y * b.mass) / bodies.Sum(b => b.mass);
                fastest = Mathf.Max(fastest, -vertical);
                if (course.Descending && !seenDescent)
                {
                    seenDescent = true;
                    Capture((Camera)TestAccess.Get(game, "cam"), "/tmp/crashout-freefall-apex.png");
                }
                if (step == 1200) Capture((Camera)TestAccess.Get(game, "cam"), "/tmp/crashout-freefall-descent.png");
                if (course.Landed && ++landedSteps > 100)
                    typeof(FreeFallCourse).GetProperty("LandedAt", F).SetValue(course, Time.fixedTime - 2f);
                if (step % 15 == 0) await Task.Delay(1);
            }
            Check(seenDescent && course.Landed, "Full descent never reached the landing deck");
            if (knockbackRun)
            {
                Check(knocked && course.LandingRecovered, "Off-course fall did not recenter the route");
                Check(course.DescentTime >= 60f, "Collision shortened the descent");
                Check(Vector3.Distance(course.LandingDeck.transform.position - course.TargetPoint, deckOffset) < .01f &&
                    Vector3.Distance(boundary.position - course.LandingDeck.transform.position, boundaryOffset) < .01f, "Bullseye/deck/barriers separated during recovery");
            }
            else Check(!course.LandingRecovered && course.DescentTime >= 60f, "Normal route was shortened: " + course.DescentTime);
            Check(TestAccess.Get(game, "phase").ToString() == "Result", "Landing did not reach results");
            Check(fastest < FreeFallCourse.FallSpeed + 3f, "Fall speed cap failed: " + fastest);
            Check(course.BonusScore > 0 && course.LandingScore > 0, "Full run did not score obstacles and landing");
            return $"PASS: {elapsed:F1}s flight, {course.DescentTime:F1}s descending, peak {peak:F0}m, max mean fall {fastest:F1}m/s, obstacle points {course.BonusScore}, landing {course.LandingScore}, results reached";
        }
        finally
        {
            Physics.simulationMode = mode; Time.timeScale = 1f;
            records.SetValue(null, previous);
            SceneManager.LoadScene("MainMenu");
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }
    }
    public static async Task<string> HudPreview()
    {
        float scale = Time.timeScale;
        try
        {
            var game = await Load();
            Time.timeScale = 0f;
            EdgeLaunch(game);
            var course = UnityEngine.Object.FindAnyObjectByType<FreeFallCourse>();
            foreach (var body in Bodies(game)) body.position += Vector3.down * 1200f;
            Physics.SyncTransforms();
            Call(TestAccess.Get(game, "driver"), "ApplyPhysicsPose");
            typeof(FreeFallCourse).GetProperty("Descending", F).SetValue(course, true);
            typeof(FreeFallCourse).GetField("landingRecovered", F).SetValue(course, true);
            typeof(FreeFallCourse).GetProperty("Notice", F).SetValue(course, "LINE UP WITH THE BULLSEYE");
            typeof(FreeFallCourse).GetProperty("NoticeUntil", F).SetValue(course, Time.time + 30f);
            game.enabled = true;
            TestAccess.Run(game, "Follow", true);
            await Task.Delay(150);
            ScreenCapture.CaptureScreenshot("/tmp/crashout-freefall-hud.png");
            await Task.Delay(150);
            return "Captured objective frame and true altitude during descent";
        }
        finally { Time.timeScale = scale; SceneManager.LoadScene("MainMenu"); }
    }
    public static async Task<string> Recovery()
    {
        knockbackRun = true;
        try { return await NaturalDrop(); }
        finally { knockbackRun = false; }
    }
    public static async Task<string> Driving()
    {
        driveFromStart = true;
        try { return await NaturalDrop(); }
        finally { driveFromStart = false; }
    }
    public static async Task<string> Menu()
    {
        int driver = PlayerPrefs.GetInt(VehicleLoadout.DriverKey, -1), car = PlayerPrefs.GetInt(VehicleLoadout.CarKey, -1);
        try
        {
            PlayerPrefs.SetInt(VehicleLoadout.DriverKey, 0); PlayerPrefs.SetInt(VehicleLoadout.CarKey, 0);
            var load = SceneManager.LoadSceneAsync("MainMenu");
            while (!load.isDone) await Task.Delay(20);
            await Task.Delay(120);
            Check(!GameObject.Find("FREE FALL DEMO"), "Legacy demo shortcut is still visible");
            var card = GameObject.Find("Stunt cards").transform.Cast<Transform>().Single(t => t.name == "FREE FALL");
            Check(card.GetComponentsInChildren<UnityEngine.UI.Image>().Any(i => i.sprite && i.sprite.texture.name == "Event6"), "Free Fall card has no preview");
            card.GetComponentInChildren<UnityEngine.UI.Button>().onClick.Invoke();
            Check(MainMenu.SelectedStunt == StuntKind.FreeFall, "Free Fall card did not select the stunt");
            var scroller = GameObject.Find("Stunt scroller").GetComponent<UnityEngine.UI.ScrollRect>();
            scroller.horizontalNormalizedPosition = 1f;
            Canvas.ForceUpdateCanvases();
            await Task.Delay(100);
            ScreenCapture.CaptureScreenshot("/tmp/crashout-stunt-menu-freefall.png");
            await Task.Delay(100);
            UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Button>(FindObjectsSortMode.None).Single(b => ((RectTransform)b.transform).sizeDelta == new Vector2(560f, 110f)).onClick.Invoke();
            await Task.Delay(120);
            Check(UnityEngine.Object.FindAnyObjectByType<StuntFreeFall>() && SceneManager.GetActiveScene().name == "FreeFall", "Start did not open Free Fall");
            return "PASS: normal Free Fall card/preview and Start open the rebuilt map with the saved loadout";
        }
        finally
        {
            if (driver < 0) PlayerPrefs.DeleteKey(VehicleLoadout.DriverKey); else PlayerPrefs.SetInt(VehicleLoadout.DriverKey, driver);
            if (car < 0) PlayerPrefs.DeleteKey(VehicleLoadout.CarKey); else PlayerPrefs.SetInt(VehicleLoadout.CarKey, car);
            SceneManager.LoadScene("MainMenu");
        }
    }

    public static async Task<string> Charges()
    {
        int previous = PlayerPrefs.GetInt(VehicleLoadout.DriverKey, -1);
        var random = UnityEngine.Random.state;
        try
        {
            string result = "";
            for (int driver = 0; driver < 2; driver++)
            foreach (float charge in new[] { 0f, .5f, 1f })
            {
                launchCharge = charge;
                PlayerPrefs.SetInt(VehicleLoadout.DriverKey, driver);
                UnityEngine.Random.InitState(71 + driver * 10 + Mathf.RoundToInt(charge * 2f));
                result += $"Driver {driver}, charge {charge}: " + await NaturalDrop() + "\n";
            }
            return result;
        }
        finally
        {
            launchCharge = 1f;
            if (previous < 0) PlayerPrefs.DeleteKey(VehicleLoadout.DriverKey); else PlayerPrefs.SetInt(VehicleLoadout.DriverKey, previous);
            UnityEngine.Random.state = random;
        }
    }
    public static async Task<string> BothDrivers()
    {
        int previous = PlayerPrefs.GetInt(VehicleLoadout.DriverKey, -1);
        var random = UnityEngine.Random.state;
        try
        {
            string result = "";
            for (int i = 0; i < 2; i++)
            {
                PlayerPrefs.SetInt(VehicleLoadout.DriverKey, i);
                UnityEngine.Random.InitState(91 + i);
                result += $"Driver {i}: " + await NaturalDrop() + "\n";
            }
            return result;
        }
        finally
        {
            if (previous < 0) PlayerPrefs.DeleteKey(VehicleLoadout.DriverKey); else PlayerPrefs.SetInt(VehicleLoadout.DriverKey, previous);
            UnityEngine.Random.state = random;
        }
    }
    static void Capture(Camera camera, string path)
    {
        var rt = RenderTexture.GetTemporary(1280, 720, 24);
        var active = RenderTexture.active; var target = camera.targetTexture;
        var image = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        try
        {
            camera.targetTexture = rt; camera.Render(); RenderTexture.active = rt;
            image.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); image.Apply();
            File.WriteAllBytes(path, image.EncodeToPNG());
        }
        finally
        {
            camera.targetTexture = target; RenderTexture.active = active;
            RenderTexture.ReleaseTemporary(rt); UnityEngine.Object.Destroy(image);
        }
    }
}
