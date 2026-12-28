using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;

public enum StuntLeaderboardMetric { Round, Match, Measurement }

// Values match the existing saved records and event artwork IDs.
public enum StuntKind { Bowling, HighJump, LongJump, RingOfFire, Darts, Football, FreeFall }

public sealed class StuntDefinition
{
    public readonly StuntKind Kind;
    public readonly string Title;
    public readonly bool Released;
    public readonly int MenuOrder;
    public string SceneName => Kind.ToString();
    public string ScenePath => "Assets/" + SceneName + ".unity";
    public bool HasMeasurement => Kind is StuntKind.HighJump or StuntKind.LongJump;
    public StuntLeaderboardMetric PrimaryMetric => HasMeasurement ? StuntLeaderboardMetric.Measurement : StuntLeaderboardMetric.Round;

    internal StuntDefinition(StuntKind kind, string title, int menuOrder, bool released = true)
    { Kind = kind; Title = title; MenuOrder = menuOrder; Released = released; }
}

public static class StuntCatalog
{
    static readonly StuntDefinition[] definitions =
    {
        new(StuntKind.Bowling, "BOWLING", 3),
        new(StuntKind.HighJump, "HIGH JUMP", 1),
        new(StuntKind.LongJump, "LONG JUMP", 2),
        new(StuntKind.RingOfFire, "RING OF FIRE", 5),
        new(StuntKind.Darts, "DARTS", 4),
        new(StuntKind.Football, "FOOTBALL", 0),
        new(StuntKind.FreeFall, "FREE FALL", 6, false)
    };
    public static readonly ReadOnlyCollection<StuntKind> MenuOrder = Array.AsReadOnly(
        definitions.Where(d => d.Released).OrderBy(d => d.MenuOrder).Select(d => d.Kind).ToArray());
    // Preserve the existing build indices independently of menu display order.
    public static string[] ReleaseScenes => new[] { "Assets/MainMenu.unity" }
        .Concat(definitions.Where(d => d.Released).Select(d => d.ScenePath)).ToArray();

    public static StuntDefinition Get(StuntKind kind)
    {
        if ((uint)kind >= definitions.Length) throw new ArgumentOutOfRangeException(nameof(kind));
        return definitions[(int)kind];
    }
    public static string MetricTitle(StuntLeaderboardMetric metric) => metric switch
    {
        StuntLeaderboardMetric.Match => "3-ROUND TOTAL",
        StuntLeaderboardMetric.Measurement => "BEST SINGLE JUMP",
        _ => "BEST ROUND"
    };
    public static string FormatScore(double value, bool measurement) =>
        value.ToString(measurement ? "0.0" : "0.#", CultureInfo.InvariantCulture);
}
