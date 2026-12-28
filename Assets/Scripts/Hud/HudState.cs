using UnityEngine;

public enum HudAction { None, TogglePause, Restart, MainMenu, AdvanceRound, OpenRankings }

internal readonly struct ResultView
{
    public readonly string Title, Value, Detail, Total;
    public readonly bool BowlingLayout;
    public ResultView(string title, string value, string detail, string total, bool bowlingLayout = false)
    { Title = title; Value = value; Detail = detail; Total = total; BowlingLayout = bowlingLayout; }
}

// A display snapshot: rendering can request an action, but does not change match state.
internal struct HudState
{
    public StuntKind Kind;
    public RoundPhase Phase;
    public bool Playing, MenuOpen, Ejected, Splash, CanDrive, CanAim, CanAirSteer, CanNudge, MatchFinished, FreeFallLanded;
    public int Round, Rounds, RoundHits, PinCount, DartTilesHit, FootballPoints, RingHits, RingCount, TargetBonus, DartPoints;
    public float Score, Force, BestJump, JumpMetres, AirSpeed, CarKmh, Altitude, BonusUntil, GoAt, ShowResultAt, FlightTime, FreeFallNoticeUntil;
    public int DriveFinger, AirSteer;
    public Vector2 Stick, StickOrigin;
    public string Records, RecordNotice, FootballResult, FreeFallNotice;
    public Vector3 BoneScreenPoint;
    public BoneDamage Damage;
    public LeaderboardPopup Leaderboard;
    public ResultView Result;
}

internal static class HudLayout
{
    public const float StickTravel = 42f;
    public static float Scale => Mathf.Min(Screen.width / 800f, Screen.height / 450f);
    public static Vector2 AirPad => new(Screen.safeArea.xMin / Scale + 70f, (Screen.height - Screen.safeArea.yMin) / Scale - 96f);
    public static void ControlRects(out Rect left, out Rect right, out Rect aim)
    {
        Rect safe = Screen.safeArea;
        float start = safe.xMin / Scale + 16f, end = safe.xMax / Scale - 16f;
        float bottom = (Screen.height - safe.yMin) / Scale - 16f;
        left = new Rect(start, bottom - 92, 104, 92);
        right = new Rect(left.xMax + 12, left.y, 104, 92);
        aim = new Rect(end - 116, bottom - GameHud.SpeedometerSize - 52f, 116, 44);
    }
}
