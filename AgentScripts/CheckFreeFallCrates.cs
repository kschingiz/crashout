using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class CheckFreeFallCrates
{
    const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    static void Check(bool ok, string message) { if (!ok) throw new Exception(message); }
    public static async Task<string> Main()
    {
        var mode = Physics.simulationMode;
        var random = UnityEngine.Random.state;
        try
        {
            var load = SceneManager.LoadSceneAsync("FreeFall");
            while (!load.isDone) await Task.Delay(20);
            await Task.Delay(100);
            var game = UnityEngine.Object.FindAnyObjectByType<StuntManager>();
            game.enabled = false;
            Physics.simulationMode = SimulationMode.Script;
            var car = (Rigidbody)TestAccess.Get(game, "carBody");
            car.position = new Vector3(0f, FreeFallCourse.SpawnHeight + 3.2f, 9f);
            Physics.SyncTransforms();
            TestAccess.Run(game, "Launch", 1f);
            car.constraints = RigidbodyConstraints.FreezeAll;
            var course = UnityEngine.Object.FindAnyObjectByType<FreeFallCourse>();
            var crates = course.Obstacles.Where(o => o.Kind == FreeFallObstacle.Type.Crate).ToArray();
            Check(crates.Length == 9, "Nine bonus crates were not generated");
            foreach (var crate in crates)
            {
                int index = course.Obstacles.ToList().IndexOf(crate);
                Check(index > 0 && index < course.Obstacles.Count - 1 &&
                    course.Obstacles[index - 1].Kind != FreeFallObstacle.Type.Crate && course.Obstacles[index + 1].Kind != FreeFallObstacle.Type.Crate,
                    "Crate does not sit between ring/dart encounters");
                Check(crate.transform.position.y < course.Obstacles[index - 1].transform.position.y && crate.transform.position.y > course.Obstacles[index + 1].transform.position.y,
                    "Crate is outside its target gap");
            }
            var target = crates[0]; target.gameObject.SetActive(true);
            var shape = target.GetComponent<BoxCollider>();
            var pieces = target.GetComponentsInChildren<Rigidbody>(true);
            Check(shape.enabled && !shape.isTrigger && target.GetComponent<Renderer>().enabled, "Crate has no solid visible shell");
            Check(pieces.Length == 8 && pieces.All(p => p.isKinematic && !p.GetComponent<Renderer>().enabled), "Debris is visible before impact");
            var foreign = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            foreign.transform.position = shape.bounds.center + Vector3.up * 4f;
            var stray = foreign.AddComponent<Rigidbody>(); stray.linearVelocity = Vector3.down * 10f;
            for (int i = 0; i < 30; i++) Physics.Simulate(Time.fixedDeltaTime);
            Check(!target.Scored && course.BonusScore == 0, "Non-player contact awarded crate points");
            UnityEngine.Object.DestroyImmediate(foreign);
            var rig = TestAccess.Get(game, "driver");
            var bodies = ((IEnumerable)rig.GetType().GetProperty("Bodies").GetValue(rig)).Cast<Rigidbody>().ToArray();
            var chest = (Rigidbody)rig.GetType().GetProperty("ChestBody").GetValue(rig);
            Vector3 delta = shape.bounds.center + Vector3.up * 5f - chest.position;
            foreach (var body in bodies) { body.position += delta; body.linearVelocity = Vector3.down * 38f; body.angularVelocity = Vector3.zero; }
            Physics.SyncTransforms();
            for (int i = 0; i < 30 && !target.Scored; i++) Physics.Simulate(Time.fixedDeltaTime);
            Check(target.Scored && course.BonusScore == 100 && course.Notice == "CRATE +100", "Physical crate hit did not award +100");
            Check(!shape.enabled && !target.GetComponent<Renderer>().enabled, "Broken crate still blocks the player");
            Check(pieces.All(p => !p.isKinematic && p.GetComponent<Renderer>().enabled && !p.detectCollisions && p.angularVelocity.sqrMagnitude > 1f), "Crate did not scatter into safe moving fragments");
            Check(bodies.Any(b => Vector3.Distance(b.linearVelocity, Vector3.down * 38f) > 1f), "Crate contact did not affect the ragdoll");
            for (int i = 0; i < 8; i++) Physics.Simulate(Time.fixedDeltaTime);
            Check(course.BonusScore == 100 && !course.Landed, "Crate scored twice or ended the fall");
            return "PASS: nine optional crates between targets, intact shell/hidden fragments, non-player rejection, real ragdoll collision response, +100 once, physical wood breakup, no false landing";
        }
        finally { Physics.simulationMode = mode; UnityEngine.Random.state = random; SceneManager.LoadScene("MainMenu"); }
    }

    public static async Task<string> Car()
    {
        var load = SceneManager.LoadSceneAsync("Bowling");
        while (!load.isDone) await Task.Delay(20);
        await Task.Delay(100);
        var game = UnityEngine.Object.FindAnyObjectByType<StuntManager>();
        game.enabled = false;
        try
        {
            var crates = (BoxCollider[])TestAccess.Get(game, "breakableCrates");
            var skins = (Transform[])TestAccess.Get(game, "crateSkins");
            var car = (Rigidbody)TestAccess.Get(game, "carBody");
            var shape = (BoxCollider)TestAccess.Get(game, "carCollider");
            var crate = crates.First(c => c.enabled);
            car.interpolation = RigidbodyInterpolation.None;
            Physics.SyncTransforms();
            car.transform.position += crate.bounds.center - shape.bounds.center;
            car.position = car.transform.position;
            car.linearVelocity = Vector3.forward * 20f;
            Physics.SyncTransforms();
            var pieces = crate.GetComponentsInChildren<Rigidbody>();
            var effects = typeof(StuntManager).Assembly.GetType("VehicleEffects");
            effects.GetMethod("HitCrates", BindingFlags.Static | BindingFlags.Public).Invoke(null, new object[] { shape, car, crates, skins });
            Check(!crate.enabled && pieces.All(p => !p.isKinematic && p.GetComponent<Renderer>().enabled && !p.detectCollisions), "Car crate breakup regressed: collider=" + crate.enabled + ", pieces=" + pieces.Length + ", dynamic=" + pieces.Count(p => !p.isKinematic) + ", visible=" + pieces.Count(p => p.GetComponent<Renderer>().enabled) + ", collisions=" + pieces.Count(p => p.detectCollisions));
            return "PASS: existing car collision still breaks crates using the shared fragment effect";
        }
        finally { SceneManager.LoadScene("MainMenu"); }
    }
}
