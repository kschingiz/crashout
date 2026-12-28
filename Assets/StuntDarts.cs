using UnityEngine;

public sealed class StuntDarts : StuntEvent
{
    [SerializeField] Transform dartboard;
    int dartPoints, dartTilesHit;
    float bonusUntil;
    internal override bool DistanceCamera => true;
    public override StuntKind Kind => StuntKind.Darts;
    internal override float AutoEjectForce => 0f;
    protected override void Initialize()
    {
        foreach (var tile in dartboard.GetComponentsInChildren<DartTile>()) tile.Bind(Game);
    }
    internal override Vector3 LaunchVelocity(Vector3 origin, float force) =>
        CalculateLaunch(origin, force, Game.CarBody.linearVelocity, Game.Car.forward, Game.FlightGravity, dartboard.position);
    public static Vector3 CalculateLaunch(Vector3 origin, float force, Vector3 v, Vector3 heading, Vector3 gravity, Vector3 target)
    {
        float forward = Mathf.Clamp(v.z * .55f + 15f + force * 6f, 19f, 38f);
        float time = Mathf.Max((target.z - origin.z) / forward, .25f);
        float yaw = Mathf.Atan2(heading.x, heading.z) * Mathf.Rad2Deg;
        Vector3 point = target + new Vector3(Mathf.Clamp(yaw / 8f, -1f, 1f) * 10f, (force - .55f) * 18f, 0f);
        Vector3 velocity = (point - origin) / time - .5f * gravity * time;
        float lift = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.15f, .6f, force));
        return new Vector3(velocity.x * lift, Mathf.Lerp(4.5f, Mathf.Min(velocity.y, 34f), lift), forward);
    }
    internal override bool ScoreTile(DartTile tile, int points, float speed)
    {
        foreach (var collider in tile.GetComponentsInChildren<Collider>()) Game.Driver.IgnoreCollisionWith(collider);
        dartPoints += points;
        dartTilesHit++;
        bonusUntil = Time.time + 1f;
        Game.Sound.StructureImpact(speed, false);
        return true;
    }
    internal override float FinishRound() => dartPoints;
    internal override void FillHud(ref StuntHudState state)
    { state.DartPoints = dartPoints; state.DartTilesHit = dartTilesHit; state.BonusUntil = bonusUntil; }
    internal override StuntResultView BuildResult(float total, float best, bool lastRound) =>
        new("DARTS", $"+{dartPoints} POINTS", null, $"Total score  {total:0}");
}
