using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class CheckSharedAirSteering
{
    const BindingFlags F = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    static void Check(bool value, string message) { if (!value) throw new Exception(message); }
    public static async Task<string> Main()
    {
        var mode = Physics.simulationMode;
        int driver = PlayerPrefs.GetInt(VehicleLoadout.DriverKey, -1);
        var random = UnityEngine.Random.state;
        int cases = 0;
        try
        {
            Physics.simulationMode = SimulationMode.Script;
            foreach (int character in new[] { 0, 1 })
                foreach (string scene in new[] { "Bowling", "HighJump", "LongJump", "RingOfFire", "Darts", "Football", "FreeFall" })
                {
                    PlayerPrefs.SetInt(VehicleLoadout.DriverKey, character);
                    if (scene == "FreeFall") EditorSceneManager.LoadSceneInPlayMode("Assets/FreeFall.unity", new LoadSceneParameters(LoadSceneMode.Single));
                    else
                    {
                        var load = SceneManager.LoadSceneAsync(scene);
                        while (!load.isDone) await Task.Delay(20);
                    }
                    await Task.Delay(100);
                    var game = UnityEngine.Object.FindAnyObjectByType<StuntManager>();
                    game.enabled = false;
                    if (scene == "FreeFall")
                    {
                        var phase = game.GetType().GetField("phase", F);
                        phase.SetValue(game, Enum.Parse(phase.FieldType, "Flying"));
                        TestAccess.Run(game, "CountdownCompleted");
                    }
                    else TestAccess.Run(game, "Launch", 1f);
                    var rig = TestAccess.Get(game, "driver");
                    var bodies = ((IEnumerable)rig.GetType().GetProperty("Bodies").GetValue(rig)).Cast<Rigidbody>().ToArray();
                    var chest = (Rigidbody)rig.GetType().GetProperty("ChestBody").GetValue(rig);
                    var controller = TestAccess.Get(game, "airSteering");
                    var apply = controller.GetType().GetMethod("Apply", F);
                    Check(controller.GetType().Name == "AirSteering", scene + ": course bypasses shared steering");
                    var positions = bodies.Select(b => b.position + Vector3.up * 100f).ToArray();
                    var baseline = bodies.Aggregate(Vector3.zero, (v, b) => v + b.linearVelocity * b.mass) / bodies.Sum(b => b.mass);
                    var forward = Vector3.ProjectOnPlane(baseline, Vector3.up).normalized;
                    if (forward.sqrMagnitude < .01f) forward = Vector3.forward;
                    var side = Vector3.Cross(Vector3.up, forward);
                    foreach (var input in new[] { Vector2.right, Vector2.left, Vector2.up, Vector2.down, Vector2.right * .2f })
                    {
                        for (int i = 0; i < bodies.Length; i++)
                        {
                            bodies[i].position = positions[i];
                            bodies[i].linearVelocity = baseline;
                            bodies[i].angularVelocity = Vector3.zero;
                        }
                        Physics.SyncTransforms();
                        Vector3 before = chest.GetAccumulatedForce();
                        var otherForces = bodies.Select(b => b.GetAccumulatedForce()).ToArray();
                        apply.Invoke(controller, new object[] { input });
                        Vector3 force = chest.GetAccumulatedForce() - before;
                        Vector3 direction = side * input.x + forward * input.y;
                        Check(Vector3.Dot(force, direction) > 1f, scene + ": joystick did not pull the chest " + input);
                        for (int i = 0; i < bodies.Length; i++)
                        {
                            Check((bodies[i].position - positions[i]).sqrMagnitude < .00001f, scene + ": steering teleported a body");
                            if (bodies[i] != chest) Check((bodies[i].GetAccumulatedForce() - otherForces[i]).sqrMagnitude < .00001f, scene + ": steering still pushes every body uniformly");
                        }
                        Physics.Simulate(Time.fixedDeltaTime);
                        TestAccess.Set(game, "stick", input);
                        for (int step = 0; step < 15; step++)
                        {
                            TestAccess.Run(game, "FixedUpdate");
                            Physics.Simulate(Time.fixedDeltaTime);
                        }
                        var after = bodies.Aggregate(Vector3.zero, (v, b) => v + b.linearVelocity * b.mass) / bodies.Sum(b => b.mass);
                        Check(Vector3.Dot(after - baseline, direction) > .2f, scene + ": chest force did not carry the ragdoll " + input);
                        cases++;
                    }
                    TestAccess.Run(game, "ToggleMenu");
                    Check(!(bool)TestAccess.Get(game, "CanAirSteer"), scene + ": pause allows steering");
                    TestAccess.Run(game, "ToggleMenu");
                    var splashObject = new GameObject("Splash guard fixture");
                    splashObject.SetActive(false);
                    var splash = splashObject.AddComponent<WaterSplash>();
                    TestAccess.Set(game, "waterSplash", splash);
                    Check(!(bool)TestAccess.Get(game, "CanAirSteer"), scene + ": splash allows steering");
                    TestAccess.Set(game, "waterSplash", null);
                    UnityEngine.Object.DestroyImmediate(splashObject);
                    if (scene == "Football")
                    {
                        var course = (FootballCourse)TestAccess.Get(game, "football");
                        typeof(FootballCourse).GetProperty("Judged", F).SetValue(course, true);
                        Check(!(bool)TestAccess.Get(game, "CanAirSteer"), "Judged football result allows steering");
                        typeof(FootballCourse).GetProperty("Judged", F).SetValue(course, false);
                    }
                    var detector = TestAccess.Get(game, "landingDetector");
                    detector.GetType().GetField("<LandedAt>k__BackingField", F).SetValue(detector, Time.fixedTime);
                    Check(!(bool)TestAccess.Get(game, "CanAirSteer"), scene + ": landing allows steering");
                    var phaseField = game.GetType().GetField("phase", F);
                    phaseField.SetValue(game, Enum.Parse(phaseField.FieldType, "Result"));
                    Check(!(bool)TestAccess.Get(game, "CanAirSteer"), scene + ": results allow steering");
                }
            return $"PASS: {cases} physical joystick checks (including partial input) across all seven stunts and both characters; forces target chest only, joints carry limbs, no teleports, shared controller and pause/splash/landing/results and Football-judgment guards";
        }
        finally
        {
            Physics.simulationMode = mode;
            Time.timeScale = 1f;
            if (driver < 0) PlayerPrefs.DeleteKey(VehicleLoadout.DriverKey); else PlayerPrefs.SetInt(VehicleLoadout.DriverKey, driver);
            UnityEngine.Random.state = random;
            SceneManager.LoadScene("MainMenu");
        }
    }
}
