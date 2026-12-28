using UnityEngine;

public sealed class StuntLongJump : StuntJumpEvent
{
    [SerializeField] Transform distanceOrigin;
    internal override bool DistanceCamera => true;
    public override StuntKind Kind => StuntKind.LongJump;
    internal override bool UsesRamp => true;
    internal override float RampLipZ => distanceOrigin.position.z;
    internal override void StepFlight(Vector3 from, Vector3 to) => MeasureDistance(distanceOrigin.position.z);
    internal override Vector3 LaunchVelocity(Vector3 origin, float force) => CalculateLaunch(force, Game.CarBody.linearVelocity);
    public static Vector3 CalculateLaunch(float force, Vector3 v) => new(Mathf.Clamp(v.x, -2f, 2f),
        Mathf.Clamp(v.y, 0f, 16f) + 6f, Mathf.Max(12f, v.z) + Mathf.Lerp(3f, 19f, force));
}
