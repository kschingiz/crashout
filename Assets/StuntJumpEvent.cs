using UnityEngine;

// Shared distance/height accounting; each course owns how it measures the flight.
public abstract class StuntJumpEvent : StuntEvent
{
    protected float jumpMetres;
    protected virtual int BonusPoints => 0;
    protected virtual string Detail(float best) => $"Max jump  {best:0.#} m";
    internal override float Measurement => jumpMetres;
    internal override float FinishRound()
    {
        jumpMetres = Mathf.Round(jumpMetres * 10f) / 10f;
        return jumpMetres + BonusPoints;
    }
    internal override StuntResultView BuildResult(float total, float best, bool lastRound) =>
        new(StuntCatalog.Get(Kind).Title, $"{jumpMetres:F1} m", Detail(best), $"Score  {total:0.#}");
    protected void MeasureDistance(float start) =>
        jumpMetres = Mathf.Max(0f, Mathf.Min(Game.Driver.ChestBody.position.z, Game.RunwayBounds.max.z) - start);
}
