using System;
using System.Collections.Generic;
using UnityEngine;

public static class CheckRingOffsets
{
    static void Check(bool value, string message) { if (!value) throw new Exception(message); }
    public static string Main()
    {
        var random = UnityEngine.Random.state;
        var root = new GameObject("Ring variation checks");
        var rings = new LineRenderer[14];
        var positions = new Vector3[14];
        var rotations = new Quaternion[14];
        var supports = new Transform[14];
        var layouts = new HashSet<string>();
        try
        {
            for (int i = 0; i < rings.Length; i++)
            {
                var item = new GameObject("Hoop " + i);
                item.transform.SetParent(root.transform);
                rings[i] = item.AddComponent<LineRenderer>();
                positions[i] = new Vector3(i < 7 ? 0f : 8f, 20f + i, i * 20f);
                rotations[i] = Quaternion.Euler(i < 7 ? -35f : 35f, 0f, 0f);
                supports[i] = new GameObject("Support collider").transform;
                supports[i].SetParent(item.transform, false);
                supports[i].localPosition = new Vector3(8f, -10f, 0f);
                supports[i].gameObject.AddComponent<BoxCollider>();
            }
            for (int seed = 0; seed < 100; seed++)
            {
                for (int i = 0; i < rings.Length; i++) rings[i].transform.SetPositionAndRotation(positions[i], rotations[i]);
                UnityEngine.Random.InitState(seed);
                FireRingCourse.RandomizeOffsets(rings);
                float previous = 0f;
                string layout = "";
                for (int i = 0; i < rings.Length; i++)
                {
                    Vector3 offset = rings[i].transform.position - positions[i];
                    Check(Mathf.Abs(offset.x) <= 9.001f && Mathf.Abs(offset.y) < .001f && Mathf.Abs(offset.z) < .001f, "Offset exceeds reachable bounds");
                    Check(Mathf.Abs(offset.x - previous) <= 5.501f, "Consecutive offsets jump too far");
                    if (i == 0 || i == rings.Length - 1) Check(Mathf.Abs(offset.x) <= 3.501f, "Launch/final hoop shifted too far");
                    if (i == 2) Check(Mathf.Abs(offset.x) >= 7.49f, "Layout never leaves the easy straight flight line");
                    Check(Quaternion.Angle(rings[i].transform.rotation, rotations[i]) < .01f, "Randomization changed hoop orientation");
                    Check(Vector3.Distance(supports[i].localPosition, new Vector3(8f, -10f, 0f)) < .001f && supports[i].GetComponent<Collider>().enabled, "Support/collider did not stay attached");
                    previous = offset.x;
                    layout += offset.ToString("F2");
                }
                layouts.Add(layout);
                var before = Array.ConvertAll(rings, r => r.transform.position);
                _ = new FireRingCourse(rings);
                _ = new FireRingCourse(rings);
                for (int i = 0; i < rings.Length; i++) Check(Vector3.Distance(before[i], rings[i].transform.position) < .001f, "Scoring setup rerolled the layout");
            }
            Check(layouts.Count == 100, "Layouts did not change across seeds");
            return "PASS: 100 distinct bounded layouts; meaningful lateral deviation, reachable consecutive shifts, safe first/final hoops, preserved orientation/support colliders and no rerolls during scoring setup";
        }
        finally
        {
            UnityEngine.Random.state = random;
            UnityEngine.Object.DestroyImmediate(root);
        }
    }
}
