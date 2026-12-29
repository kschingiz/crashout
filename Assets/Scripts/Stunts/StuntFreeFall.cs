using UnityEngine;

public sealed class StuntFreeFall : StuntEvent
{
    [SerializeField] FreeFallCourse freeFall;
    internal override bool AllowsForwardAirThrust => true;
    public override StuntKind Kind => StuntKind.FreeFall;
    internal override bool AllowsAirInput => !freeFall.Landed;
    internal override bool AppliesCustomGravity => true;
    internal override bool FlightPathCamera => !freeFall.Descending;
    internal override bool FreeFallCamera => freeFall.Descending && !freeFall.Landed && !Game.HasSplash;
    internal override bool DistanceCamera => true;
    internal override Transform CameraIgnoredObstacles => freeFall.transform;
    internal override Collider LandingSurface => freeFall.LandingDeck;
    internal override float AutoEjectForce => 0f;
    internal override float MaxRagdollSpeed => 75f;
    internal override System.Action StabilizeImpact => freeFall.StabilizeImpact;
    internal override float ResultDelay => .25f;
    protected override void Initialize()
    {
        Game.CarController.maxAcceleration *= 1.35f;
        Game.Camera.farClipPlane = 5000f;
        Game.Camera.nearClipPlane = .12f;
        RenderSettings.fogColor = new Color(.18f, .28f, .34f);
        RenderSettings.fogStartDistance = 600f;
        RenderSettings.fogEndDistance = 4000f;
    }
    internal override void StartRound() => freeFall.ResetRound();
    internal override Vector3 LaunchVelocity(Vector3 origin, float force) => CalculateLaunch(force, Game.Car.forward);
    public static Vector3 CalculateLaunch(float force, Vector3 forward) => StuntRingOfFire.CalculateLaunch(force, forward);
    protected override void Launched(Vector3 origin) => freeFall.Prepare(Game, Game.Driver.Bodies, Game.Driver.IgnoreCollisionWith,
        (_, _) => Game.Sound.RingPassed());
    internal override void StepFlight(Vector3 from, Vector3 to) => freeFall.Step(Game, from, to, Game.Driver.Bodies, AllowsAirInput);
    internal override bool TryEnterWater(out Vector3 point)
    {
        point = Game.Driver.ChestBody.position;
        return !Game.HasLanded && point.y <= Game.WaterLevel;
    }
    internal override bool ReadyToFinish(float settled, float elapsed) =>
        freeFall.Landed && Time.fixedTime - freeFall.LandedAt > 1.3f && !Game.HasBonePresentation;
    internal override bool ScoreTile(DartTile tile, int points, float speed) => freeFall.DartHit(tile, points);
    internal override float FinishRound() => freeFall.Score;
    internal override void FillHud(ref HudState state)
    {
        if (state.Phase != RoundPhase.Result) state.Score += freeFall.Score;
        state.FreeFallNotice = freeFall.Notice;
        state.FreeFallNoticeUntil = freeFall.NoticeUntil;
        float height = Game.Driver?.ChestBody != null ? Game.Driver.ChestBody.position.y : Game.Car.position.y;
        state.Altitude = freeFall.Landed ? 0f : Mathf.Max(0f, height - freeFall.GroundLevel);
    }
    internal override ResultView BuildResult(float total, float best, bool lastRound) =>
        new("FREE FALL", $"+{freeFall.Score} POINTS", $"Bonuses {freeFall.BonusScore}   Landing {freeFall.LandingScore}", $"Total score {total:0}");
}
