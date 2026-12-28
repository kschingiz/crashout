using UnityEngine;

public sealed class FireRingCourse
{
    public const int BonusPerRing = 50;
    readonly LineRenderer[] rims;
    readonly bool[] cleared;
    public int Count => rims.Length;
    public int Hits { get; private set; }

    public FireRingCourse(LineRenderer[] sceneRims)
    {
        rims = sceneRims;
        cleared = new bool[rims.Length];
        foreach (var rim in rims) AddRimColliders(rim);
    }

    public static void RandomizeOffsets(LineRenderer[] sceneRims)
    {
        float lateral = 0f, target = 0f;
        for (int i = 0; i < sceneRims.Length; i++)
        {
            if (i % 3 == 0) target = Random.Range(7.5f, 9f) * (Random.value < .5f ? -1f : 1f);
            lateral = Mathf.MoveTowards(lateral, target, 3.5f);
            if (i == sceneRims.Length - 1) lateral = Mathf.Clamp(lateral, -3.5f, 3.5f);
            // Move each complete hoop/support assembly once; the route stays still during flight.
            sceneRims[i].transform.position += Vector3.right * lateral;
        }
    }

    static void AddRimColliders(LineRenderer rim)
    {
        if (!rim.GetComponent<ImpactSurface>()) ImpactSurface.Set(rim.gameObject, ImpactMaterial.Metal);
        if (rim.transform.Find("Rim collision")) return;
        var root = new GameObject("Rim collision").transform;
        root.SetParent(rim.transform, false);
        int segments = Mathf.Min(32, rim.positionCount);
        float radius = rim.widthMultiplier * .5f;
        for (int i = 0; i < segments; i++)
        {
            Vector3 a = rim.GetPosition(i * rim.positionCount / segments);
            Vector3 b = rim.GetPosition(((i + 1) * rim.positionCount / segments) % rim.positionCount);
            var segment = new GameObject($"Rim segment {i + 1}");
            segment.layer = rim.gameObject.layer;
            segment.transform.SetParent(root, false);
            segment.transform.localPosition = (a + b) * .5f;
            segment.transform.localRotation = Quaternion.FromToRotation(Vector3.up, b - a);
            var capsule = segment.AddComponent<CapsuleCollider>();
            capsule.radius = radius;
            capsule.height = Vector3.Distance(a, b) + radius * 2f;
        }
    }

    public void CheckPassage(Vector3 from, Vector3 to)
    {
        for (int i = 0; i < rims.Length; i++)
        {
            if (cleared[i]) continue;
            var rim = rims[i];
            // Measure the segment in the authored hoop's XY plane, including scene edits to its pose.
            Vector3 a = rim.transform.InverseTransformPoint(from);
            Vector3 b = rim.transform.InverseTransformPoint(to);
            if (a.z >= 0f || b.z < 0f) continue;
            Vector2 offset = Vector3.Lerp(a, b, -a.z / (b.z - a.z));
            float radius = rim.GetPosition(0).magnitude - rim.widthMultiplier * .5f;
            if (offset.magnitude >= radius) continue;
            cleared[i] = true;
            Hits++;
        }
    }
}
