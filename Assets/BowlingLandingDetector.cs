using System.Collections.Generic;
using UnityEngine;

public sealed class BowlingLandingDetector : MonoBehaviour
{
    internal IReadOnlyList<Rigidbody> Bodies { private get; set; }
    internal float LandedAt { get; private set; } = float.PositiveInfinity;

    void OnCollisionEnter(Collision collision)
    {
        if (LandedAt < float.PositiveInfinity || Bodies == null) return;
        for (int i = 0; i < Bodies.Count; i++)
        {
            if (collision.rigidbody != Bodies[i]) continue;
            LandedAt = Time.fixedTime;
            return;
        }
    }
}
