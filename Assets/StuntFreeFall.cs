using UnityEngine;

public sealed class StuntFreeFall : StuntEvent
{
    [SerializeField] FreeFallCourse freeFall;
    Vector3[] freeFallSpin;
    public override StuntKind Kind => StuntKind.FreeFall;
    internal override bool UsesCar => false;
    internal override bool AllowsNudge => false;
    internal override bool AllowsAirInput => !freeFall.Landed && !Game.HasSplash;
    internal override float MaxRagdollSpeed => 75f;
    internal override float ResultDelay => .25f;
    internal override void PositionVehicle(Transform car) => car.position = freeFall.SpawnPoint;
    internal override Vector3 LaunchVelocity(Vector3 origin, float force) => CalculateLaunch();
    public static Vector3 CalculateLaunch() => Vector3.down * FreeFallCourse.FallSpeed;
    internal override void StartRound()
    {
        Game.Launch(0f);
        freeFall.Prepare(Game, Game.Driver.Bodies, Game.Driver.ChestBody, Game.Driver.IgnoreCollisionWith,
            (_, _) => Game.Sound.RingPassed(), Game.Sound.Land);
        freeFallSpin = new Vector3[Game.Driver.Bodies.Count];
        for (int i = 0; i < Game.Driver.Bodies.Count; i++)
        {
            var body = Game.Driver.Bodies[i];
            freeFallSpin[i] = body.angularVelocity;
            body.isKinematic = true;
        }
        Game.BeginCountdown();
        Game.Car.gameObject.SetActive(false);
        Game.Camera.farClipPlane = 5000f; Game.Camera.nearClipPlane = .12f;
        RenderSettings.fogStartDistance = 600f; RenderSettings.fogEndDistance = 4000f;
    }
    internal override void CountdownCompleted()
    {
        for (int i = 0; i < Game.Driver.Bodies.Count; i++)
        {
            var body = Game.Driver.Bodies[i]; body.isKinematic = false;
            body.linearVelocity = CalculateLaunch(); body.angularVelocity = freeFallSpin[i];
        }
    }
    internal override void StepFlight(Vector3 from, Vector3 to)
    {
        freeFall.Step(from, to, Game.Driver.Bodies, Game.Stick, AllowsAirInput);
        if (freeFall.Landed)
            foreach (var body in Game.Driver.Bodies) if (!body.isKinematic) body.AddForce(Physics.gravity, ForceMode.Acceleration);
        if (Game.HasLanded) freeFall.Land(Game.LandingPoint);
    }
    internal override bool TryEnterWater(out Vector3 point)
    {
        point = Game.Driver.ChestBody.position;
        return !Game.HasLanded && point.y <= Game.WaterLevel;
    }
    internal override bool ReadyToFinish(float settled, float elapsed) =>
        (freeFall.Landed && Time.fixedTime - freeFall.LandedAt > 1.3f && !Game.HasBonePresentation) || elapsed > FreeFallCourse.RoundSeconds + 30f;
    internal override bool ScoreTile(DartTile tile, int points, float speed) => freeFall.DartHit(tile, points);
    internal override float FinishRound() => freeFall.Score;
    internal override void FillHud(ref StuntHudState state)
    {
        if (state.Phase != StuntPhase.Result) state.Score += freeFall.Score;
        state.FreeFallLanded = freeFall.Landed; state.FreeFallNotice = freeFall.Notice;
        state.FreeFallNoticeUntil = freeFall.NoticeUntil;
    }
    internal override StuntResultView BuildResult(float total, float best, bool lastRound) =>
        new("FREE FALL", $"+{freeFall.Score} POINTS", $"Bonuses {freeFall.BonusScore}   Landing {freeFall.LandingScore}", $"Total score {total:0}");
}
