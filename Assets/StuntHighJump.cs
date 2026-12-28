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
    internal override void OnLaunched(Vector3 origin)
    {
        foreach (var body in Game.Driver.Bodies) body.gameObject.AddComponent<HighJumpImpactAudio>().Contact = Contact;
    }
    void Contact(Collision collision)
    {
        if (!Game.IsFlying || collision.collider == Game.Floor) return;
        float speed = collision.relativeVelocity.magnitude;
        if (collision.collider == jumpCourse.CatchCollider) Game.Sound.NetImpact(speed);
        else Game.Sound.StructureImpact(speed, jumpCourse.IsMetal(collision.collider));
    }
}
