using System;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class CheckFireRingRecovery
{
    public static async Task<string> Main()
    {
        const BindingFlags f = BindingFlags.Instance | BindingFlags.NonPublic;
        var type = typeof(StuntBowling);
        float worst = 0f;
        for (int trial = 0; trial < 16; trial++)
        {
            var load = SceneManager.LoadSceneAsync("RingOfFire");
            while (!load.isDone) await Task.Delay(20);
            await Task.Delay(80);
            var game = UnityEngine.Object.FindAnyObjectByType<StuntBowling>();
            UnityEngine.Random.InitState(100 + trial);
            type.GetField("selectedDriver", f).SetValue(game, trial / 8);
            type.GetMethod("SelectDriver", f).Invoke(game, null);
            type.GetMethod("Launch", f).Invoke(game, new object[] { 1f });
            var bodies = UnityEngine.Object.FindObjectsByType<StuntBoneContact>(FindObjectsSortMode.None).Select(c => c.GetComponent<Rigidbody>()).ToArray();
            var rims = (LineRenderer[])type.GetField("ringRims", f).GetValue(game);
            var ring = rims[trial % 2 == 0 ? 0 : 5];
            var chest = bodies.Single(b => b.name == "spine_02");
            float angle = (trial % 4 * 90f + 45f) * Mathf.Deg2Rad;
            Vector3 radial = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
            Vector3 destination = ring.transform.position + radial * 4.7f - ring.transform.forward * (trial % 2 == 0 ? .1f : 1.2f);
            Vector3 shift = destination - chest.position;
            foreach (var body in bodies)
            {
                body.position += shift;
                body.linearVelocity = ring.transform.forward * 56f;
                body.angularVelocity = Vector3.zero;
            }
            Physics.SyncTransforms();
            float start = Time.time, peak = 0f, maxDistance = 0f;
            Vector3 center = chest.position;
            for (int i = 0; i < 80 && Time.time - start < .6f; i++)
            {
                await Task.Delay(10);
                peak = Mathf.Max(peak, bodies.Max(b => b.linearVelocity.magnitude));
                maxDistance = Mathf.Max(maxDistance, Vector3.Distance(center, chest.position));
                if (peak > 1000f || !float.IsFinite(peak)) break;
            }
            string row = $"trial {trial}: peak {peak:0.0} m/s, travel {maxDistance:0.0}m, chest {chest.position}, phase {type.GetField("phase", f).GetValue(game)}, elapsed {Time.time - start:0.00}s";
            worst = Mathf.Max(worst, peak);
            if (!float.IsFinite(peak) || peak > 85f || maxDistance > 65f) throw new Exception("Unstable ring collision: " + row);
            Debug.Log(row);
        }
        var lastGame = UnityEngine.Object.FindAnyObjectByType<StuntBowling>();
        var shared = typeof(StuntRecords).GetField("shared", BindingFlags.Static | BindingFlags.NonPublic);
        var previous = shared.GetValue(null);
        string directory = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "crashout-ring-recovery-" + Guid.NewGuid().ToString("N"));
        string path = System.IO.Path.Combine(directory, "records.json");
        shared.SetValue(null, new StuntRecords(path));
        try
        {
            var bodies = UnityEngine.Object.FindObjectsByType<StuntBoneContact>(FindObjectsSortMode.None).Select(c => c.GetComponent<Rigidbody>()).ToArray();
            float level = (float)type.GetProperty("WaterLevel", f).GetValue(lastGame);
            var chest = bodies.Single(b => b.name == "spine_02");
            Vector3 shift = new Vector3(10000f, level - 1f, 10000f) - chest.position;
            foreach (var body in bodies)
            {
                body.position += shift;
                body.linearVelocity = Vector3.down;
            }
            Physics.SyncTransforms();
            type.GetMethod("UpdateShot", f).Invoke(lastGame, null);
            if (type.GetField("waterSplash", f).GetValue(lastGame) == null)
                throw new Exception("Outside the rendered ocean did not trigger a splash");
            for (int i = 0; i < 200 && type.GetField("phase", f).GetValue(lastGame).ToString() != "Result"; i++) await Task.Delay(30);
            if (type.GetField("phase", f).GetValue(lastGame).ToString() != "Result" || bodies.Any(b => !b.isKinematic))
                throw new Exception("Escaped ragdoll did not finish the round and freeze");
            return $"PASS: 16 penetrating/glancing rim contacts with both characters, peak {worst:0.0} m/s; ocean entry at 10km; splash ends at results with frozen ragdoll";
        }
        finally
        {
            shared.SetValue(null, previous);
            if (System.IO.Directory.Exists(directory)) System.IO.Directory.Delete(directory, true);
        }
    }
}
