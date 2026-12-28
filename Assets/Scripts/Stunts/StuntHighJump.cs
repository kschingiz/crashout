using UnityEngine;

public sealed class StuntHighJump : StuntJumpEvent
{
    [SerializeField] HighJumpCourse jumpCourse;
    public override StuntKind Kind => StuntKind.HighJump;
    internal override bool UsesRamp => true;
    internal override float RampLipZ => jumpCourse.LipZ;
    protected override void Initialize() => jumpCourse.EnableCatchSurface();
    internal override Vector3 LaunchVelocity(Vector3 origin, float force) => CalculateLaunch(force, Game.CarBody.linearVelocity);
    public static Vector3 CalculateLaunch(float force, Vector3 v) => new(Mathf.Clamp(v.x, -1f, 1f),
        Mathf.Clamp(v.y, -8f, 24f) + Mathf.Lerp(8f, 21f, force), Mathf.Clamp(v.z * .68f, 9f, 23f));
    internal override void StepFlight(Vector3 from, Vector3 to)
    {
        jumpMetres = Mathf.Max(jumpMetres, to.y - Game.RunwayBounds.max.y);
        jumpCourse.MarkHeight(jumpMetres);
    }
}
