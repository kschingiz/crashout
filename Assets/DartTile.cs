using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public sealed class DartTile : MonoBehaviour
{
    [SerializeField, Min(1)] int points = 1;
    StuntBowling game;

    internal void Bind(StuntBowling stunt) => game = stunt;

    void OnCollisionEnter(Collision collision)
    {
        if (!game || !game.ScoreDartTile(this, collision.rigidbody, points, collision.relativeVelocity.magnitude)) return;
        // Clear the scorer before releasing the panel. Bounces cannot award the same tile again.
        game = null;
        var body = GetComponent<Rigidbody>();
        body.isKinematic = false;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        // Carry debris forward without applying a torque that can wedge it into adjacent panels.
        body.linearVelocity = Vector3.ClampMagnitude(collision.relativeVelocity, 12f);
    }
}
