using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class CheckImpactAudio
{
    const BindingFlags F = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    public static async Task<string> Main()
    {
        void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
        var records = typeof(Records).GetField("shared", BindingFlags.Static | BindingFlags.NonPublic);
        var online = typeof(OnlineService).GetField("shared", BindingFlags.Static | BindingFlags.NonPublic);
        var oldRecords = records.GetValue(null); var oldOnline = online.GetValue(null);
        string folder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "crashout-audio-" + Guid.NewGuid().ToString("N"));
        var probes = new List<GameObject>();
        try
        {
            records.SetValue(null, new Records(System.IO.Path.Combine(folder, "records.json")));
            online.SetValue(null, new OnlineService(false, null));
            StuntManager game = null;
            Rigidbody[] bodies = null;
            foreach (string scene in new[] { "Bowling", "HighJump", "LongJump", "Darts", "Football", "RingOfFire" })
            {
                var load = SceneManager.LoadSceneAsync(scene);
                while (!load.isDone) await Task.Delay(20);
                await Task.Delay(80);
                game = UnityEngine.Object.FindAnyObjectByType<StuntManager>();
                TestAccess.Run(game, "Launch", .5f);
                var driver = TestAccess.Get(game, "driver");
                bodies = ((IEnumerable)driver.GetType().GetProperty("Bodies").GetValue(driver)).Cast<Rigidbody>().ToArray();
                Check(bodies.All(b => b.GetComponents<CollisionRelay>().Length == 1 &&
                    typeof(CollisionRelay).GetProperty("Contact", F).GetValue(b.GetComponent<CollisionRelay>()) != null),
                    scene + ": shared impact callback was not attached exactly once");
            }
            // Freeze the real driver while probes exercise its actual shared event callback.
            game.enabled = false;
            foreach (var body in bodies) body.isKinematic = true;
            object sound = TestAccess.Get(game, "gameAudio");
            Type audioType = sound.GetType();
            audioType.GetMethod("Pause").Invoke(sound, new object[] { false });
            var effects = (AudioSource)audioType.GetField("effects", F).GetValue(sound);
            var cooldown = audioType.GetField("nextImpactSound", F);
            var clipFor = audioType.GetMethod("ClipForSurface", F);
            var impact = audioType.GetMethod("Impact", F);
            var callback = typeof(CollisionRelay).GetProperty("Contact", F).GetValue(bodies[0].GetComponent<CollisionRelay>());
            Check((AudioClip)clipFor.Invoke(sound, new object[] { ImpactMaterial.Metal }) == Resources.Load<AudioClip>("StuntAudio/SteelImpact"), "Wrong metal clip");
            Check((AudioClip)clipFor.Invoke(sound, new object[] { ImpactMaterial.Concrete }) == Resources.Load<AudioClip>("StuntAudio/Ground"), "Wrong concrete clip");
            Check((AudioClip)clipFor.Invoke(sound, new object[] { ImpactMaterial.Net }) == Resources.Load<AudioClip>("StuntAudio/NetImpact"), "Wrong net clip");
            Check((AudioClip)clipFor.Invoke(sound, new object[] { ImpactMaterial.Pins }) == Resources.Load<AudioClip>("StuntAudio/Pins"), "Wrong pins clip");
            foreach (ImpactMaterial material in Enum.GetValues(typeof(ImpactMaterial)))
                Check((AudioClip)clipFor.Invoke(sound, new object[] { material }), "Missing impact clip for " + material);

            async Task Collide(Collider wall, bool expectSound)
            {
                Physics.SyncTransforms();
                effects.Stop(); cooldown.SetValue(sound, 0f);
                var probe = new GameObject("Shared impact audio probe"); probes.Add(probe);
                Vector3 direction = wall.transform.forward;
                probe.transform.position = wall.bounds.center - direction * 2f;
                probe.AddComponent<SphereCollider>().radius = .08f;
                var body = probe.AddComponent<Rigidbody>(); body.useGravity = false;
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                bool hit = false;
                var relay = probe.AddComponent<CollisionRelay>();
                Action<Collision> contact = c =>
                {
                    if (c.collider != wall) return;
                    hit = true;
                    ((Action<Collision>)callback)(c);
                };
                typeof(CollisionRelay).GetProperty("Contact", F).SetValue(relay, contact);
                body.linearVelocity = direction * 25f;
                Physics.SyncTransforms();
                var timer = System.Diagnostics.Stopwatch.StartNew();
                while (!hit && timer.ElapsedMilliseconds < 2500) await Task.Delay(15);
                Check(hit, "Probe missed physical collider " + wall.name + "; probe " + body.position + ", wall " + wall.bounds.center + ", timeScale " + Time.timeScale);
                Check(((float)cooldown.GetValue(sound) > 0f) == expectSound, "Shared callback did not honor flight guard: " + wall.name);
                if (expectSound) Check(effects.isPlaying, "No AudioSource playback after " + wall.name);
                UnityEngine.Object.Destroy(probe);
            }

            for (int i = 0; i < 4; i++)
            {
                var root = new GameObject("Labeled impact test " + i); probes.Add(root);
                root.transform.position = new Vector3(250f, 100f, i * 10f);
                ImpactSurface.Set(root, ImpactMaterial.Concrete);
                var target = GameObject.CreatePrimitive(PrimitiveType.Cube); probes.Add(target); target.name = "Impact " + (ImpactMaterial)i;
                target.transform.SetParent(root.transform, false);
                ImpactSurface.Set(target, (ImpactMaterial)i);
                var collider = target.GetComponent<Collider>();
                Check(ImpactSurface.Resolve(collider) == (ImpactMaterial)i, "Nearest surface override lost");
                await Collide(collider, true);
                float deadline = (float)cooldown.GetValue(sound);
                impact.Invoke(sound, new object[] { ImpactMaterial.Metal, 25f });
                Check((float)cooldown.GetValue(sound) == deadline, "Multiple limbs bypassed shared audio cooldown");
                cooldown.SetValue(sound, 0f);
                impact.Invoke(sound, new object[] { ImpactMaterial.Metal, .5f });
                Check((float)cooldown.GetValue(sound) == 0f, "Tiny contacts played impact audio");
            }
            var rims = (LineRenderer[])TestAccess.Get(game, "ringRims");
            var rim = rims[0].transform.Find("Rim collision").GetComponentInChildren<CapsuleCollider>();
            Check(ImpactSurface.Resolve(rim) == ImpactMaterial.Metal, "Generated fire-ring collider did not inherit Metal");
            await Collide(rim, true);
            ImpactSurface.Set(rims[0].gameObject, ImpactMaterial.Wood);
            _ = new FireRingCourse(new[] { rims[0] });
            Check(ImpactSurface.Resolve(rim) == ImpactMaterial.Wood, "Runtime ring setup overwrote an authored surface");
            ImpactSurface.Set(rims[0].gameObject, ImpactMaterial.Metal);
            var phase = typeof(StuntManager).GetField("phase", F);
            phase.SetValue(game, Enum.Parse(phase.FieldType, "Result"));
            await Collide(rim, false);
            Debug.Log("[Impact audio checks] PASS: shared callbacks in six stunts, physical concrete/metal/net/pin hits and fire-ring audio, clips, cooldown and result guard.");
            return "PASS: shared callbacks in all six release stunts; actual surface and fire-ring collisions play audio; all six materials have clips; nearest labels, cooldown, weak-hit and result guards";
        }
        finally
        {
            foreach (var probe in probes) if (probe) UnityEngine.Object.Destroy(probe);
            SceneManager.LoadScene("MainMenu");
            records.SetValue(null, oldRecords); online.SetValue(null, oldOnline);
            if (System.IO.Directory.Exists(folder)) System.IO.Directory.Delete(folder, true);
        }
    }
}
