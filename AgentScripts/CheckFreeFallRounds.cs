using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class CheckFreeFallRounds
{
    const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    static void Check(bool ok, string message) { if (!ok) throw new Exception(message); }
    static object Call(object owner, string name, params object[] args) => owner.GetType().GetMethod(name, F).Invoke(owner, args);
    static Rigidbody[] Bodies(StuntManager game) => ((IEnumerable)TestAccess.Get(game, "driver").GetType().GetProperty("Bodies").GetValue(TestAccess.Get(game, "driver"))).Cast<Rigidbody>().ToArray();
    static Rigidbody Chest(StuntManager game) => (Rigidbody)TestAccess.Get(game, "driver").GetType().GetProperty("ChestBody").GetValue(TestAccess.Get(game, "driver"));
    static float Altitude(StuntManager game)
    {
        var hud = Call(game, "CaptureHud", true);
        return (float)hud.GetType().GetField("Altitude").GetValue(hud);
    }
    static void Fresh(StuntManager game, int round)
    {
        game.enabled = false;
        var course = UnityEngine.Object.FindAnyObjectByType<FreeFallCourse>();
        Check((int)TestAccess.Get(game, "round") == round, "Next round was not carried correctly");
        Check(course.LandingDeck.bounds.max.y < 1f && Mathf.Abs(course.TargetPoint.z - 203f) < .01f, "Raised/moved landing platform carried into round " + round);
        Check(!course.Descending && !course.Landed && !course.LandingRecovered && course.Score == 0 && course.DescentTime == 0f && course.Obstacles.Count == 0,
            "Flight/score/obstacle state carried into round " + round);
        Check(course.LaunchRings.All(r => !r.Scored), "Launch-ring score carried into next round");
        Check(Altitude(game) > 2200f, "Countdown altitude did not return to the sky runway");
    }
    static void Launch(StuntManager game)
    {
        var car = (Rigidbody)TestAccess.Get(game, "carBody");
        car.interpolation = RigidbodyInterpolation.None;
        car.position = new Vector3(0f, FreeFallCourse.SpawnHeight + 3.2f, 9f);
        car.transform.position = car.position;
        Physics.SyncTransforms();
        TestAccess.Run(game, "Launch", 1f);
        car.constraints = RigidbodyConstraints.FreezeAll;
        var course = UnityEngine.Object.FindAnyObjectByType<FreeFallCourse>();
        Check(course.Obstacles.Count == 27 && Enum.GetValues(typeof(FreeFallObstacle.Type)).Cast<FreeFallObstacle.Type>().All(k => course.Obstacles.Count(o => o.Kind == k) == 9), "Fresh course is missing rings, dartboards or crates");
    }
    static void Aligned(FreeFallCourse course, float playerHeight)
    {
        Check(Mathf.Abs(course.LandingDeck.bounds.max.y) < .01f, "Alignment moved the ground upward");
        foreach (var obstacle in course.Obstacles.Where(o => !o.Scored && o.transform.position.y < playerHeight - 70f))
            Check(Mathf.Abs(obstacle.transform.position.x - course.TargetPoint.x) <= 12.01f &&
                Mathf.Abs(obstacle.transform.position.z - course.TargetPoint.z) <= 12.01f,
                "Future encounter drifted away from the landing bullseye");
        var last = course.Obstacles.OrderBy(o => o.transform.position.y).First();
        Check(Vector3.ProjectOnPlane(last.transform.position - course.TargetPoint, Vector3.up).magnitude < .01f,
            "Last encounter is not centered above the landing bullseye");
        Check(Vector3.ProjectOnPlane(course.LandingDeck.bounds.center - course.TargetPoint, Vector3.up).magnitude < .01f,
            "Bullseye is no longer centered on its landing deck");
    }
    static async Task<StuntManager> Next(StuntManager game)
    {
        int id = game.GetInstanceID();
        TestAccess.Run(game, "AdvanceRound");
        for (int i = 0; i < 100; i++)
        {
            await Task.Delay(20);
            var next = UnityEngine.Object.FindAnyObjectByType<StuntManager>();
            if (next && next.GetInstanceID() != id) { await Task.Delay(100); return next; }
        }
        throw new Exception("Next round did not reload the scene");
    }
    public static async Task<string> Main()
    {
        var mode = Physics.simulationMode;
        var random = UnityEngine.Random.state;
        var carry = typeof(StuntManager).GetField("nextRound", BindingFlags.Static | BindingFlags.NonPublic);
        var savedCarry = carry.GetValue(null);
        try
        {
            carry.SetValue(null, null);
            var load = SceneManager.LoadSceneAsync("FreeFall");
            while (!load.isDone) await Task.Delay(20);
            await Task.Delay(100);
            Physics.simulationMode = SimulationMode.Script;
            var game = UnityEngine.Object.FindAnyObjectByType<StuntManager>();
            Fresh(game, 1); Launch(game);
            var course = UnityEngine.Object.FindAnyObjectByType<FreeFallCourse>();
            Vector3 column = Vector3.ProjectOnPlane(course.TargetPoint - Chest(game).position, Vector3.up);
            foreach (var body in Bodies(game)) { body.position += column; body.linearVelocity = Vector3.down * 38f; }
            Physics.SyncTransforms();
            Call(course, "ObstacleImpact");
            foreach (var ring in course.LaunchRings)
                Call(ring, "CheckPassage", ring.transform.position - ring.transform.forward, ring.transform.position + ring.transform.forward);
            Vector3 onRoute = Chest(game).position;
            Call(course, "Step", game, onRoute, onRoute, Bodies(game), true);
            Aligned(course, onRoute.y);
            Check(course.LaunchRings.All(r => r.Scored) && !course.LandingRecovered && Mathf.Abs(course.LandingDeck.bounds.max.y) < .01f,
                "Touching a ring and then clearing the launch rings shortened the fall");
            typeof(FreeFallCourse).GetProperty("DescentTime", F).SetValue(course, 4f);
            foreach (var body in Bodies(game)) { body.position += Vector3.right * 180f; body.linearVelocity = Vector3.down * 38f; }
            Physics.SyncTransforms();
            Vector3 point = Chest(game).position;
            Call(course, "Step", game, point, point, Bodies(game), true);
            Check(!course.LandingRecovered && course.LandingDeck.bounds.max.y < 1f, "A clean off-center ejection triggered recovery without an obstacle impact");
            Call(course, "ObstacleImpact");
            typeof(FreeFallCourse).GetProperty("DescentTime", F).SetValue(course, 8f);
            foreach (var body in Bodies(game)) body.position += Vector3.right * 180f;
            Physics.SyncTransforms();
            point = Chest(game).position;
            Call(course, "Step", game, point, point, Bodies(game), true);
            Check(!course.LandingRecovered, "An expired impact triggered recovery later in the flight");
            float altitude = Altitude(game);
            var heights = course.Obstacles.Select(o => o.transform.position.y).ToArray();
            int bonusBefore = course.BonusScore;
            Call(course, "ObstacleImpact");
            Call(course, "Step", game, point, point, Bodies(game), true);
            Check(course.LandingRecovered && Mathf.Abs(course.LandingDeck.bounds.max.y) < .01f && Mathf.Abs(course.TargetPoint.y - .03f) < .01f,
                "Impact lifted the landing above altitude zero");
            Check(Mathf.Abs(course.TargetPoint.x - point.x) < .01f && Mathf.Abs(course.TargetPoint.z - point.z) < .01f, "Route did not recenter horizontally");
            Check(course.Obstacles.Min(o => o.transform.position.y) < 241f && course.Obstacles.Max(o => o.transform.position.y) > 2129f, "Impact shortened the encounter column");
            Aligned(course, point.y);
            Check(heights.SequenceEqual(course.Obstacles.Select(o => o.transform.position.y)) && course.BonusScore == bonusBefore,
                "Realignment moved encounter heights or awarded a phantom ring pass");
            Check(Altitude(game) > 2200f && Mathf.Abs(Altitude(game) - altitude) < .01f && Chest(game).position == point, "Moving the platform changed altitude or teleported the character");
            Call(course, "Award", course.Obstacles[0], "RING PASS", 250);
            Call(course, "Land", course.TargetPoint);
            Check(Altitude(game) == 0f, "Landing at ground level did not show zero altitude");
            game = await Next(game); Fresh(game, 2); Launch(game);
            course = UnityEngine.Object.FindAnyObjectByType<FreeFallCourse>();
            var rig = TestAccess.Get(game, "driver");
            foreach (var obstacle in course.LaunchRings.Concat(course.Obstacles))
                foreach (var shape in obstacle.GetComponentsInChildren<Collider>(true)) Call(rig, "IgnoreCollisionWith", shape);
            var seen = new HashSet<FreeFallObstacle.Type>();
            for (int i = 0; i < 700; i++)
            {
                TestAccess.Set(game, "stick", new Vector2(Mathf.Sin(i * .01f), 0f));
                TestAccess.Run(game, "FixedUpdate"); Physics.Simulate(Time.fixedDeltaTime);
                if (course.Descending) Aligned(course, Chest(game).position.y);
                foreach (var obstacle in course.Obstacles.Where(o => o.gameObject.activeSelf)) seen.Add(obstacle.Kind);
                Check(!course.LandingRecovered && course.LandingDeck.bounds.max.y < 1f, "Perfect second-round flight shortened the course");
                if (i % 50 == 0) await Task.Delay(1);
            }
            Check(seen.Count == 3, "Clean second round did not reveal rings, dartboards and crates");
            game = await Next(game); Fresh(game, 3); Launch(game);
            return "PASS: all upcoming encounters stay within the shared 12m corridor and the last target is directly over the landing bullseye, including while steering/recovering; ground stays at altitude zero; recovered round 1 resets into a clean full round 2 with all three encounter types; round 3 is fresh too";
        }
        finally { Physics.simulationMode = mode; UnityEngine.Random.state = random; carry.SetValue(null, savedCarry); SceneManager.LoadScene("MainMenu"); }
    }
}
