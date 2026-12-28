using UnityEngine;

public sealed class StuntFootball : StuntEvent
{
    [SerializeField] FootballCourse football;
    float bonusUntil;
    internal override bool DistanceCamera => true;
    public override StuntKind Kind => StuntKind.Football;
    internal override bool AllowsNudge => !football.Judged;
    internal override Transform CameraGoal => football.Points > 0 && !Game.HasSplash ? football.transform : null;
    internal override Vector3 LaunchVelocity(Vector3 origin, float force) => CalculateLaunch(force, Game.CarBody.linearVelocity, Game.Car.forward);
    public static Vector3 CalculateLaunch(float force, Vector3 velocity, Vector3 forward)
    {
        float charge = Mathf.Clamp01(force);
        Vector3 heading = Vector3.ProjectOnPlane(forward, Vector3.up).normalized;
        float speed = Mathf.Max(0, Vector3.Dot(velocity, heading));
        return heading * (speed + Mathf.Lerp(4f, 12f, charge)) + Vector3.up * Mathf.Lerp(4f, 19f, charge);
    }
    internal override void StepFlight(Vector3 from, Vector3 to)
    {
        if (!football.CheckPassage(from, to)) return;
        bonusUntil = Time.time + 2f;
        Game.Sound.RingPassed();
    }
    internal override float FinishRound() => football.Points;
    internal override void FillHud(ref StuntHudState state)
    {
        state.FootballPoints = football.Points;
        state.FootballResult = Game.HasSplash ? "SPLASH!" : football.Result;
        state.BonusUntil = bonusUntil;
    }
    internal override StuntResultView BuildResult(float total, float best, bool lastRound) =>
        new("FOOTBALL · " + (Game.HasSplash ? "SPLASH!" : football.Result), $"+{football.Points} POINTS", null, $"Total score  {total:0}");
}
