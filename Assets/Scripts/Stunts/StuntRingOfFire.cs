using System;
using UnityEngine;

public sealed class StuntRingOfFire : StuntJumpEvent
{
    [SerializeField] LineRenderer[] ringRims;
    [SerializeField] Transform landingTarget, distanceOrigin;
    [SerializeField] BoxCollider landingDeck;
    FireRingCourse fireRings;
    float launchDistanceOrigin, bonusUntil;
    int targetBonus;
    bool landingJudged;
    int RingBonus => (fireRings?.Hits ?? 0) * FireRingCourse.BonusPerRing;
    internal override bool DistanceCamera => true;
    internal override bool FlightPathCamera => true;
    internal override Transform CameraIgnoredObstacles => ringRims[0].transform.parent;
    internal override Collider LandingSurface => landingDeck;
    internal override bool AllowsForwardAirThrust => true;
    public override StuntKind Kind => StuntKind.RingOfFire;
    internal override float AutoEjectForce => 0f;
    internal override float MaxRagdollSpeed => 75f;
    internal override Action StabilizeImpact => Stabilize;
    protected override int BonusPoints => RingBonus + targetBonus;
    protected override string Detail(float best) => $"Rings +{RingBonus}   Target +{targetBonus}";
    protected override void Initialize()
    {
        FireRingCourse.RandomizeOffsets(ringRims);
        fireRings = new FireRingCourse(ringRims);
        Game.CarController.maxAcceleration *= 1.35f;
    }
    internal override Vector3 LaunchVelocity(Vector3 origin, float force) => CalculateLaunch(force, Game.Car.forward);
    public static Vector3 CalculateLaunch(float force, Vector3 forward)
    {
        float charge = Mathf.Clamp01(force);
        Vector3 heading = Vector3.ProjectOnPlane(forward, Vector3.up).normalized;
        // Fence impacts remove car momentum before ejection; charge sets a repeatable arc.
        return heading * Mathf.Lerp(24f, 32f, charge) + Vector3.up * Mathf.Lerp(36f, 46f, charge);
    }
    protected override void Launched(Vector3 origin)
    {
        launchDistanceOrigin = origin.z;
        Game.Camera.farClipPlane = Mathf.Max(Game.Camera.farClipPlane, 1500f);
        if (origin.z < Game.Fence.position.z - 4f) return;
        var rails = Game.Fence.GetComponentsInChildren<Collider>();
        foreach (var part in Game.Driver.Bodies)
            foreach (var shape in part.GetComponentsInChildren<Collider>())
                foreach (var rail in rails) Physics.IgnoreCollision(shape, rail);
    }
    void Stabilize()
    {
        if (!Game.IsFlying) return;
        foreach (var body in Game.Driver.Bodies) body.linearVelocity = Vector3.ClampMagnitude(body.linearVelocity, MaxRagdollSpeed);
    }
    internal override void StepFlight(Vector3 from, Vector3 to)
    {
        if (!Game.HasLanded)
        {
            int before = fireRings.Hits;
            fireRings.CheckPassage(from, to);
            if (fireRings.Hits > before) { bonusUntil = Time.time + .85f; Game.Sound.RingPassed(); }
        }
        if (landingTarget && !landingJudged && Game.HasLanded)
        {
            landingJudged = true;
            Vector3 offset = Game.LandingPoint - landingTarget.position;
            float distance = new Vector2(offset.x, offset.z).magnitude;
            targetBonus = distance <= 3f ? 350 : distance <= 6f ? 200 : distance <= 10f ? 100 : 0;
            if (targetBonus > 0) bonusUntil = Time.time + 1.5f;
        }
        jumpMetres = Mathf.Max(jumpMetres, Mathf.Max(0f, to.z - launchDistanceOrigin));
    }
    internal override void FillHud(ref HudState state)
    {
        base.FillHud(ref state);
        state.RingHits = fireRings?.Hits ?? 0; state.RingCount = fireRings?.Count ?? ringRims.Length;
        state.TargetBonus = targetBonus; state.BonusUntil = bonusUntil;
    }
}
