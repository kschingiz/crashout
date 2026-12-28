using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class CheckHitVoiceAndMotion
{
    const BindingFlags F = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
    static async Task<StuntManager> Load(string scene)
    {
        var load = SceneManager.LoadSceneAsync(scene);
        while (!load.isDone) await Task.Delay(20);
        await Task.Delay(100);
        var game = UnityEngine.Object.FindAnyObjectByType<StuntManager>();
        game.enabled = false;
        TestAccess.Run(game, "Launch", .5f);
        return game;
    }
    public static async Task<string> Main()
    {
        await Voice();
        await Motion();
        Debug.Log("[Voice and motion] PASS: hit voices never overlap or restart, weak hits stay quiet, and all six stunts keep moving beyond old timers until settled.");
        return "PASS: throttled, non-interrupting hit voice; weak-contact filtering; all six stunts preserve airborne/sliding/rolling motion beyond both old cutoffs and end once settled";
    }
    public static async Task<string> Voice()
    {
        float timeScale = Time.timeScale;
        try
        {
            var game = await Load("LongJump");
            object audio = TestAccess.Get(game, "gameAudio");
            Type type = audio.GetType();
            type.GetMethod("Pause").Invoke(audio, new object[] { false });
            var voice = (AudioSource)type.GetField("voice", F).GetValue(audio);
            var last = type.GetField("lastImpactVoice", F);
            var react = type.GetMethod("ReactToImpact", F);
            void Hit(float speed) => react.Invoke(audio, new object[] { speed });
            // The launch voice must finish before a hit reaction can start.
            last.SetValue(audio, float.NegativeInfinity);
            Check(voice.isPlaying, "Launch voice fixture is silent");
            Hit(20f);
            Check(float.IsNegativeInfinity((float)last.GetValue(audio)), "Collision interrupted the launch voice");
            voice.Stop();
            Time.timeScale = .1f;
            await Task.Delay(100);
            Hit(20f);
            float first = (float)last.GetValue(audio);
            Check(voice.isPlaying && Mathf.Abs(first - Time.unscaledTime) < .05f, "Hit voice did not start on the real-time clock");
            // Even after the cooldown, a playing reaction cannot be restarted.
            last.SetValue(audio, Time.unscaledTime - 10f);
            float active = (float)last.GetValue(audio);
            Hit(20f);
            Check((float)last.GetValue(audio) == active && voice.pitch == 1f, "Playing hit voice was restarted by another limb/surface");
            voice.Stop();
            last.SetValue(audio, Time.unscaledTime);
            float recent = (float)last.GetValue(audio);
            Hit(20f);
            Check(!voice.isPlaying && (float)last.GetValue(audio) == recent, "Hit voice ignored its independent cooldown");
            last.SetValue(audio, Time.unscaledTime - 10f);
            Hit(2f);
            Check(!voice.isPlaying, "Small settling contacts still trigger pain voices");
            Hit(12f);
            Check(voice.isPlaying, "A later strong impact never recovered after cooldown");
            return "PASS: launch/hit clips finish, repeated limbs are muted, real-time cooldown, weak-hit filter and later strong-hit recovery";
        }
        finally { Time.timeScale = timeScale; SceneManager.LoadScene("MainMenu"); }
    }
    public static async Task<string> Motion()
    {
        var records = typeof(Records).GetField("shared", BindingFlags.Static | BindingFlags.NonPublic);
        var online = typeof(OnlineService).GetField("shared", BindingFlags.Static | BindingFlags.NonPublic);
        var oldRecords = records.GetValue(null); var oldOnline = online.GetValue(null);
        string folder = Path.Combine(Path.GetTempPath(), "crashout-motion-" + Guid.NewGuid().ToString("N"));
        try
        {
            records.SetValue(null, new Records(Path.Combine(folder, "records.json")));
            online.SetValue(null, new OnlineService(false, null));
            foreach (string scene in new[] { "LongJump", "HighJump", "Bowling", "RingOfFire", "Darts", "Football" })
            {
                var game = await Load(scene);
                var rig = TestAccess.Get(game, "driver");
                var bodies = ((IEnumerable)rig.GetType().GetProperty("Bodies").GetValue(rig)).Cast<Rigidbody>().ToArray();
                if (game.Event is StuntBowling)
                    foreach (var pin in (Rigidbody[])TestAccess.Get(game, "pins"))
                    {
                        pin.linearVelocity = pin.angularVelocity = Vector3.zero;
                        pin.constraints = RigidbodyConstraints.FreezeAll;
                    }
                var landing = TestAccess.Get(game, "landingDetector");
                var landedAt = typeof(LandingDetector).GetField("<LandedAt>k__BackingField", F);
                foreach (var body in bodies) body.position += Vector3.up * 50f;
                void Movement(Vector3 linear, Vector3 angular)
                {
                    foreach (var body in bodies) { body.linearVelocity = linear; body.angularVelocity = angular; }
                }
                string Phase() => TestAccess.Get(game, "phase").ToString();
                void Tick() => TestAccess.Run(game, "UpdateShot");
                Movement(Vector3.forward * 12f, Vector3.zero);
                landedAt.SetValue(landing, float.PositiveInfinity);
                TestAccess.Set(game, "flightTime", 16f);
                Tick();
                Check(Phase() == "Flying" && bodies.All(b => !b.isKinematic), scene + ": old flight timer froze a moving airborne driver");
                landedAt.SetValue(landing, Time.fixedTime - 10f);
                TestAccess.Set(game, "flightTime", 120f);
                Tick();
                Check(Phase() == "Flying", scene + ": old landing timer froze a sliding driver");
                Movement(Vector3.zero, Vector3.up * 3f);
                Tick();
                Check(Phase() == "Flying", scene + ": rotating bodies were frozen before settling");
                foreach (var torso in bodies.Where(body => body.name is "pelvis" or "spine_02"))
                {
                    Movement(Vector3.zero, Vector3.zero);
                    torso.linearVelocity = Vector3.forward;
                    TestAccess.Set(game, "settledTime", .65f);
                    Tick();
                    Check(Phase() == "Flying" && (float)TestAccess.Get(game, "settledTime") == 0f, scene + ": moving " + torso.name + " was ignored");
                    torso.linearVelocity = Vector3.zero;
                    torso.angularVelocity = Vector3.up * 3f;
                    TestAccess.Set(game, "settledTime", .65f);
                    Tick();
                    Check(Phase() == "Flying" && (float)TestAccess.Get(game, "settledTime") == 0f, scene + ": rolling " + torso.name + " was ignored");
                }
                // Actual physics must keep advancing after those timers, not just the phase flag.
                Movement(Vector3.forward * 8f, Vector3.zero);
                Vector3 before = bodies[0].position;
                await Task.Delay(100);
                Check(Vector3.Distance(before, bodies[0].position) > .1f, scene + ": physics stopped while movement was still active");
                Movement(Vector3.zero, Vector3.zero);
                var head = bodies.Single(body => body.name == "head");
                head.linearVelocity = Vector3.right * .6f;
                head.angularVelocity = Vector3.up * 6f;
                TestAccess.Set(game, "settledTime", .65f);
                Tick();
                Check(Phase() == "Flying", scene + ": round skipped the continuous quiet period");
                Check((float)TestAccess.Get(game, "settledTime") > .65f, scene + ": head wobble reset the settled-body timer");
                Movement(Vector3.forward, Vector3.zero);
                Tick();
                Check((float)TestAccess.Get(game, "settledTime") == 0f, scene + ": renewed movement did not reset settling");
                Movement(Vector3.zero, Vector3.zero);
                head.linearVelocity = Vector3.left * .6f;
                head.angularVelocity = Vector3.down * 6f;
                TestAccess.Set(game, "settledTime", .7f);
                Tick();
                Check(Phase() == "Result" && bodies.All(b => b.isKinematic), scene + ": settled round failed to finish and freeze its score");
            }
            return "PASS: airborne, sliding, rolling and resumed motion in all six release stunts; physics advances beyond old cutoffs; quiet-period completion ignores head wobble while preserving torso movement";
        }
        finally
        {
            SceneManager.LoadScene("MainMenu");
            records.SetValue(null, oldRecords); online.SetValue(null, oldOnline);
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }
    }
}
