using System;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(StuntManager))]
public abstract class StuntEvent : MonoBehaviour
{
    protected StuntManager Game { get; private set; }
    public abstract StuntKind Kind { get; }
    internal virtual bool SmoothFlightCamera => false;
    internal virtual bool DistanceCamera => false;
    internal virtual bool FlightPathCamera => false;
    internal virtual Collider LandingSurface => Game.Floor;
    internal virtual bool UsesCar => true;
    internal virtual bool FreeFallCamera => !UsesCar;
    internal virtual bool AppliesCustomGravity => !UsesCar;
    internal virtual bool UsesRamp => false;
    internal virtual float RampLipZ => float.PositiveInfinity;
    internal virtual float AutoEjectForce => .5f;
    internal virtual float GravityScale => 1f;
    internal virtual float MaxRagdollSpeed => float.PositiveInfinity;
    internal virtual bool AllowsAirInput => true;
    internal virtual bool AllowsForwardAirThrust => false;
    internal virtual float ResultDelay => .9f;
    internal virtual float Measurement => 0f;
    internal virtual bool HasSettled => true;
    internal virtual Action StabilizeImpact => null;
    internal virtual Transform CameraGoal => null;
    internal virtual Transform CameraIgnoredObstacles => null;

    internal void Bind(StuntManager manager) { Game = manager; Initialize(); }
    protected virtual void Initialize() { }
    internal virtual void PositionVehicle(Transform car) { }
    internal virtual void StartRound() { }
    internal virtual void CountdownCompleted() { }
    internal void OnLaunched(Vector3 origin)
    {
        foreach (var body in Game.Driver.Bodies)
            body.gameObject.AddComponent<CollisionRelay>().Contact = Contact;
        Launched(origin);
    }
    protected virtual void Launched(Vector3 origin) { }
    void Contact(Collision collision)
    {
        if (!Game.IsFlying || Game.HasSplash || collision.contactCount == 0) return;
        foreach (var body in Game.Driver.Bodies)
            if (collision.rigidbody == body) return;
        Game.Sound.Impact(ImpactSurface.Resolve(collision.collider), collision.relativeVelocity.magnitude);
    }
    internal virtual void StepFlight(Vector3 from, Vector3 to) { }
    internal virtual bool ScoreTile(DartTile tile, int points, float speed) => false;
    internal virtual bool IgnoreForSettling(Rigidbody body) => false;
    internal virtual object CaptureCarry() => null;
    internal virtual void RestoreRound(object state) { }
    internal abstract Vector3 LaunchVelocity(Vector3 origin, float force);
    internal abstract float FinishRound();
    internal abstract ResultView BuildResult(float total, float best, bool lastRound);

    // First contact and elapsed flight time cannot end a still-moving ragdoll.
    internal virtual bool ReadyToFinish(float settled, float elapsed) => settled >= .7f;

    internal virtual bool TryEnterWater(out Vector3 point)
    {
        foreach (var body in Game.Driver.Bodies)
            if (body.position.y <= Game.WaterLevel) { point = body.position; return true; }
        point = default;
        return false;
    }

    internal virtual void FillHud(ref HudState state)
    {
        state.JumpMetres = Measurement;
    }
}
