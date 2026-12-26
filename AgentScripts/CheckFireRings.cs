using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using UnityEngine;

// Run in Play mode in RingOfFire: unity command script run --file AgentScripts/CheckFireRings.cs
public static class CheckFireRings
{
    public static async Task<string> Main()
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var game = UnityEngine.Object.FindAnyObjectByType<StuntBowling>();
        var rims = (LineRenderer[])typeof(StuntBowling).GetField("ringRims", flags).GetValue(game);
        void Check(bool pass, string message) { if (!pass) throw new Exception(message); }
        Check(rims.Length == 11, "Expected all eleven fire rings");
        Physics.SyncTransforms();
        foreach (var rim in rims)
        {
            var root = rim.transform.Find("Rim collision");
            Check(root && root.GetComponentsInChildren<CapsuleCollider>().Length == 32, "Rim colliders missing: " + rim.name);
            foreach (var capsule in root.GetComponentsInChildren<CapsuleCollider>())
            {
                Check(capsule.enabled && !capsule.isTrigger, "Rim must be physically solid");
                Vector3 point = capsule.transform.position;
                Check(Physics.Raycast(point - rim.transform.forward, rim.transform.forward, out var hit, 2f) && hit.collider.transform.IsChildOf(root), "Gap in rim collision: " + rim.name);
            }
            Check(!Physics.RaycastAll(rim.transform.position - rim.transform.forward, rim.transform.forward, 2f)
                .Any(h => h.collider.transform.IsChildOf(root)), "Ring opening was blocked");
        }
        var scoring = new FireRingCourse(rims);
        Check(rims.All(r => r.transform.Find("Rim collision").GetComponentsInChildren<CapsuleCollider>().Length == 32), "Duplicate rim colliders created");
        var first = rims[0];
        scoring.CheckPassage(first.transform.position - first.transform.forward, first.transform.position + first.transform.forward);
        Check(scoring.Hits == 1, "Clean passage did not award ring bonus");
        scoring.CheckPassage(first.transform.position - first.transform.forward, first.transform.position + first.transform.forward);
        Check(scoring.Hits == 1, "Repeated crossing awarded duplicate bonus");
        var second = rims[1];
        var edge = second.transform.TransformPoint(second.GetPosition(0));
        scoring.CheckPassage(edge - second.transform.forward, edge + second.transform.forward);
        Check(scoring.Hits == 1, "Hitting the rim incorrectly awarded passage bonus");

        object[] rects = { null, null, null };
        typeof(StuntBowling).GetMethod("TouchControlRects", flags).Invoke(game, rects);
        var left = (Rect)rects[0]; var right = (Rect)rects[1];
        Check(left.width == 104f && left.height == 92f && right.size == left.size, "Steer touch areas were not enlarged");
        Check(!left.Overlaps(right) && right.xMin - left.xMax == 12f, "Steer buttons overlap");

        var probes = new List<GameObject>();
        var bodies = new List<Rigidbody>();
        var hits = new bool[4];
        try
        {
            for (int i = 0; i < 5; i++)
            {
                var probe = new GameObject("Fire ring collision check " + i);
                probes.Add(probe);
                float angle = (45f + i * 90f) * Mathf.Deg2Rad;
                Vector3 offset = i == 4 ? Vector3.zero : new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * first.GetPosition(0).magnitude;
                probe.transform.position = first.transform.TransformPoint(offset) - first.transform.forward * 2.5f;
                var shape = probe.AddComponent<CapsuleCollider>();
                shape.radius = .08f; shape.height = .35f;
                var body = probe.AddComponent<Rigidbody>();
                body.mass = 4f; body.useGravity = false;
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                body.linearVelocity = first.transform.forward * 60f;
                bodies.Add(body);
                if (i == 4) continue;
                int index = i;
                var listener = probe.AddComponent<HighJumpImpactAudio>();
                typeof(HighJumpImpactAudio).GetProperty("Contact", flags).SetValue(listener, (Action<Collision>)(collision =>
                {
                    if (collision.collider.transform.IsChildOf(first.transform.Find("Rim collision"))) hits[index] = true;
                }));
            }
            Physics.SyncTransforms();
            for (int i = 0; i < 25; i++)
            {
                await Task.Delay(50);
                if (hits.All(h => h) && Vector3.Dot(bodies[4].position - first.transform.position, first.transform.forward) > 1f) break;
            }
            Check(hits.All(h => h), "High-speed ragdoll-sized capsules passed through the rim without collision callbacks");
            Check(bodies.Take(4).All(b => Vector3.Dot(b.position - first.transform.position, first.transform.forward) < .5f), "Rim collision did not physically stop the probes");
            Check(Vector3.Dot(bodies[4].position - first.transform.position, first.transform.forward) > 1f, "Clean center passage was blocked");
        }
        finally { foreach (var probe in probes) UnityEngine.Object.Destroy(probe); }
        return "PASS: 11 solid rims, 352 gap checks, open centers, idempotent setup, passage scoring, enlarged steer hit areas, four 60 m/s collision callbacks and unobstructed center flight";
    }
}
