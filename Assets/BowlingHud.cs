using UnityEngine;

[ExecuteAlways]
[DisallowMultipleComponent]
public sealed class BowlingHud : MonoBehaviour
{
    static readonly Color TextColor = new(.95f, .90f, .82f);
    static readonly Color AccentColor = new(1f, .70f, .10f);
    GUIStyle caption, value, speed, message, countdown, action, darkAction, recordMessage, graphite, amber, rankingName;
    Texture2D icons, skeleton;
    Texture2D[] boneFrames;
    [SerializeField] StuntManager game;
    [SerializeField] Texture2D dial, needle, forceGauge;
    internal const float SpeedometerSize = 145f;

    void InitializeStyles()
    {
        if (caption != null) return;
        caption = Label(11, TextColor, FontStyle.Bold);
        value = Label(20, TextColor, FontStyle.Bold);
        speed = Label(30, TextColor, FontStyle.BoldAndItalic);
        message = Label(13, TextColor, FontStyle.Bold);
        countdown = Label(60, AccentColor, FontStyle.BoldAndItalic);
        action = Label(18, TextColor, FontStyle.BoldAndItalic);
        darkAction = Label(18, new Color(.13f, .11f, .08f), FontStyle.BoldAndItalic);
        recordMessage = Label(11, AccentColor, FontStyle.Bold);
        recordMessage.wordWrap = true;
        rankingName = new GUIStyle(message) { alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Clip, richText = false };
        graphite = PlateStyle("GraphitePlate");
        amber = PlateStyle("AmberPlate");
        icons = Resources.Load<Texture2D>("DockyardHUD/ControlIcons");
        skeleton = Resources.Load<Texture2D>("BoneDamage/Skeleton");
        string[] anatomy = { "Skull", "Ribs", "Pelvis", "Humerus", "Forearm", "Femur", "Shin", "Spine" };
        boneFrames = new Texture2D[anatomy.Length];
        for (int i = 0; i < anatomy.Length; i++)
            boneFrames[i] = Resources.Load<Texture2D>("BoneDamage/" + anatomy[i]);
    }

    static GUIStyle PlateStyle(string name) => new GUIStyle
    {
        border = new RectOffset(10, 10, 10, 10),
        normal = { background = Resources.Load<Texture2D>("DockyardHUD/" + name) }
    };

    static GUIStyle Label(int size, Color color, FontStyle weight)
    {
        return new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = size,
            fontStyle = weight,
            padding = new RectOffset(),
            wordWrap = false,
            normal = { textColor = color }
        };
    }

    void Panel(Rect rect, bool primary = false) =>
        GUI.Box(rect, GUIContent.none, primary ? amber : graphite);

    void DrawIcon(Rect rect, int index) =>
        GUI.DrawTextureWithTexCoords(rect, icons, new Rect(index * .25f, 0f, .25f, 1f));

    public bool MenuButton(Rect rect, bool restart)
    {
        Panel(rect);
        DrawIcon(new Rect(rect.center.x - 13f, rect.center.y - 13f, 26f, 26f), restart ? 0 : 1);
        return GUI.Button(rect, new GUIContent("", restart ? "Restart" : "Stunt menu"), GUIStyle.none);
    }

    public void DrawChargeButton(Rect rect, string text)
    {
        Panel(rect, true);
        DrawIcon(new Rect(rect.x + 6f, rect.center.y - 11f, 22f, 22f), 3);
        GUI.Label(new Rect(rect.x + 26f, rect.y, rect.width - 31f, rect.height), text, darkAction);
    }

    public void DrawPausePanel(Vector2 center)
    {
        Panel(new Rect(center.x - 124, center.y - 86, 248, 172));
        GUI.Label(new Rect(center.x - 110, center.y - 70, 220, 30), "STUNT PAUSED", value);
    }

    public bool PauseChoice(Vector2 center, int row, string label) =>
        TextButton(new Rect(center.x - 96, center.y - 24 + row * 47, 192, 39), label);

    bool TextButton(Rect rect, string text, bool primary = true)
    {
        Panel(rect, primary);
        GUI.Label(rect, text, primary ? darkAction : action);
        return GUI.Button(rect, GUIContent.none, GUIStyle.none);
    }

    static void Shape(Rect rect, Color color, float radius = 0f)
    {
        if (Event.current.type == EventType.Repaint)
            GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, color, 0f, radius);
    }

    internal void DrawDrivePad(Vector2 origin, Vector2 input, float travel)
    {
        float radius = travel + 12f;
        Rect disc = new(origin.x - radius, origin.y - radius, 2f * radius, 2f * radius);
        Shape(disc, new Color(.77f, .70f, .60f, .75f), radius);
        Shape(new Rect(disc.x + 1f, disc.y + 1f, disc.width - 2f, disc.height - 2f),
            new Color(.22f, .21f, .20f, .94f), radius - 1f);
        for (int sign = -1; sign <= 1; sign += 2)
        {
            Shape(new Rect(origin.x + sign * (radius - 8f) - 4f, origin.y - .6f, 8f, 1.2f), TextColor);
            Shape(new Rect(origin.x - .6f, origin.y + sign * (radius - 8f) - 4f, 1.2f, 8f), TextColor);
        }
        Vector2 knob = origin + Vector2.ClampMagnitude(new Vector2(input.x, -input.y), 1f) * travel;
        Shape(new Rect(knob.x - 12f, knob.y - 12f, 24f, 24f), AccentColor, 12f);
    }

    void OnGUI()
    {
        if (!game || !game.isActiveAndEnabled || !game.Event) return;
        InitializeStyles();
        Matrix4x4 matrix = GUI.matrix;
        try { game.HandleHudAction(DrawGame(game.CaptureHud(Application.IsPlaying(gameObject)))); }
        finally { GUI.matrix = matrix; }
    }

    public void DrawScore(float x, float y, int round, int rounds, float score, string stat, string reading)
    {
        Panel(new Rect(x, y, 230f, 50f));
        ScoreCell(x, y, 65f, "ROUND", $"{round}/{rounds}");
        ScoreCell(x + 65f, y, 77f, "SCORE", score.ToString("0.#"));
        ScoreCell(x + 142f, y, 88f, stat, reading);
        Shape(new Rect(x + 65f, y + 8f, 1f, 34f), Color.gray);
        Shape(new Rect(x + 142f, y + 8f, 1f, 34f), Color.gray);
    }

    void ScoreCell(float x, float y, float width, string title, string reading)
    {
        GUI.Label(new Rect(x, y + 3f, width, 17f), title, caption);
        GUI.Label(new Rect(x, y + 18f, width, 29f), reading, value);
    }

    public void DrawInstruments(float right, float bottom, float kmh, float force)
    {
        Rect meter = new(right - SpeedometerSize, bottom - SpeedometerSize, SpeedometerSize, SpeedometerSize);
        Rect gauge = new(meter.x - 70f, bottom - 109f, 110f, 110f);
        int frame = Mathf.RoundToInt(Mathf.Clamp01(force) * 31f);
        GUI.DrawTextureWithTexCoords(gauge, forceGauge,
            new Rect(frame % 8 / 8f, (3 - frame / 8) / 4f, 1f / 8f, 1f / 4f));
        GUI.Label(new Rect(gauge.x + 12f, gauge.y + 43f, 64f, 18f), "FORCE", caption);
        var tint = GUI.color;
        GUI.color = AccentColor;
        GUI.Label(new Rect(gauge.x + 12f, gauge.y + 59f, 64f, 24f), $"{Mathf.RoundToInt(force * 100f)}%", value);
        GUI.color = tint;
        GUI.DrawTexture(meter, dial);
        Matrix4x4 matrix = GUI.matrix;
        Vector3 pivot = meter.center;
        Quaternion rotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(-125f, 125f, kmh / 200f));
        GUI.matrix = matrix * Matrix4x4.Translate(pivot) * Matrix4x4.Rotate(rotation) * Matrix4x4.Translate(-pivot);
        GUI.DrawTexture(meter, needle);
        GUI.matrix = matrix;
        GUI.Label(new Rect(meter.x, meter.center.y + 4f, meter.width, 37f), Mathf.RoundToInt(kmh).ToString(), speed);
        GUI.Label(new Rect(meter.x, meter.center.y + 39f, meter.width, 17f), "km/h", caption);
    }

    public void DrawPrompt(Rect rect, string text)
    {
        Panel(rect);
        GUI.Label(rect, text, message);
    }

    public void DrawAirSpeed(float right, float bottom, float kmh)
    {
        Rect rect = new(right - 150f, bottom - 56f, 150f, 56f);
        Panel(rect);
        GUI.Label(new Rect(rect.x, rect.y + 6f, rect.width, 16f), "FLIGHT SPEED", caption);
        GUI.Label(new Rect(rect.x, rect.y + 23f, rect.width, 28f), $"{kmh:0} km/h", value);
    }

    public void DrawSteerButton(Rect rect, bool right, bool pressed)
    {
        Panel(rect);
        GUI.Label(rect, right ? "STEER ▶" : "◀ STEER", action);
        if (pressed) Shape(new Rect(rect.x + 12f, rect.yMax - 7f, rect.width - 24f, 3f), AccentColor);
    }

    public void DrawCountdown(Vector2 center, float remaining)
    {
        Rect rect = new(center.x - 81f, center.y - 47f, 162f, 94f);
        Panel(rect);
        string text = remaining > 0f ? Mathf.CeilToInt(remaining).ToString() : "GO!";
        GUI.Label(rect, text, countdown);
    }

    static Rect ResultRect(Vector2 center) => new(center.x - 127f, center.y - 146f, 254f, 236f);

    bool ContinueButton(Rect rect, bool lastRound) =>
        TextButton(new Rect(rect.x + 37f, rect.y + 139f, 180f, 36f), lastRound ? "PLAY AGAIN" : "NEXT ROUND");

    public bool ResultMenuButton(Vector2 center)
    {
        Rect rect = ResultRect(center);
        return TextButton(new Rect(rect.x + 37f, rect.y + 183f, 180f, 34f), "MAIN MENU", false);
    }

    public bool LeaderboardButton(Rect rect) => TextButton(rect, "GLOBAL RANKINGS", false);

    public StuntHudAction DrawLeaderboardPopup(StuntLeaderboardPopup popup, Rect area)
    {
        Panel(area);
        float x = area.x + 18f, width = area.width - 36f;
        GUI.Label(new Rect(x, area.y + 10f, width, 28f), "GLOBAL RANKINGS", value);
        string title = StuntCatalog.Get(popup.Stunt).Title;
        string rank = popup.Player == null ? "UNRANKED" : "YOUR BEST · #" + popup.Player.rank;
        GUI.Label(new Rect(x, area.y + 39f, width, 20f), title + "   ·   " + (popup.Loading ? "LOADING…" : rank), caption);
        for (int tab = 0; tab < 2; tab++)
        {
            string label = tab == 1 ? "BEST " + StuntCatalog.MetricTitle(StuntLeaderboardMetric.Match) : StuntCatalog.MetricTitle(StuntCatalog.Get(popup.Stunt).PrimaryMetric);
            if (TextButton(new Rect(x + tab * (width + 10f) / 2f, area.y + 66f, (width - 10f) / 2f, 34f), label, popup.Tab == tab)) popup.SelectTab(tab);
        }
        float headerY = area.y + 108f, rowsY = headerY + 24f;
        GUI.Label(new Rect(x, headerY, 48f, 20f), "RANK", caption);
        GUI.Label(new Rect(x + 54f, headerY, width - 148f, 20f), "PLAYER", rankingName);
        GUI.Label(new Rect(x + width - 86f, headerY, 86f, 20f), popup.Measurement ? "METRES" : "SCORE", caption);
        if (popup.Loading || popup.Error != null)
            GUI.Label(new Rect(x, rowsY + 35f, width, 100f), popup.Error ?? "Updating your place…", recordMessage);
        else if (popup.Page != null)
        {
            float y = rowsY, rowHeight = Mathf.Min(22f, (area.height - 210f) / 10f);
            int previousRank = 0;
            foreach (var row in popup.Page.rows)
            {
                if (previousRank > 0 && row.rank > previousRank + 1)
                {
                    Shape(new Rect(x, y + 5f, width, 1f), new Color(.65f, .61f, .53f, .45f));
                    y += 11f;
                }
                bool own = row.playerId == popup.PlayerId;
                if (own) Shape(new Rect(x, y, width, rowHeight), new Color(.62f, .40f, .05f, .48f));
                GUI.Label(new Rect(x, y, 48f, rowHeight), "#" + row.rank, own ? recordMessage : caption);
                GUI.Label(new Rect(x + 54f, y, width - 148f, rowHeight), (own ? "YOU · " : "") + (string.IsNullOrWhiteSpace(row.name) ? "PLAYER" : row.name), rankingName);
                GUI.Label(new Rect(x + width - 86f, y, 86f, rowHeight), StuntCatalog.FormatScore(row.score, popup.Measurement) + (popup.Measurement ? " m" : ""), own ? recordMessage : caption);
                previousRank = row.rank;
                y += rowHeight;
            }
            for (int empty = popup.Page.rows.Count; empty < 10; empty++)
            {
                GUI.Label(new Rect(x, y, 48f, rowHeight), "—", caption);
                GUI.Label(new Rect(x + 54f, y, width - 148f, rowHeight), "—", rankingName);
                GUI.Label(new Rect(x + width - 86f, y, 86f, rowHeight), "—", caption);
                y += rowHeight;
            }
        }
        string notice = !popup.LocalRecordSaved ? "Couldn't save this result on your device." :
            popup.SubmissionFailed ? "Upload failed. Your local record is saved." :
            popup.Tab == 1 && !popup.MatchFinished ? "Three-round totals are submitted after round 3." :
            !popup.Loading && popup.Error == null && popup.Player == null ? "No global record yet." : null;
        if (notice != null) GUI.Label(new Rect(x, area.yMax - 65f, width, 25f), notice, recordMessage);
        if (TextButton(new Rect(x, area.yMax - 39f, 190f, 29f), "MAIN MENU", false)) return StuntHudAction.MainMenu;
        if (TextButton(new Rect(area.xMax - 208f, area.yMax - 39f, 190f, 29f), popup.MatchFinished ? "PLAY AGAIN" : "NEXT ROUND")) return StuntHudAction.AdvanceRound;
        return StuntHudAction.None;
    }

    public void DrawFreeFallScore(float x, float y, float score, float altitude, int broken)
    {
        Panel(new Rect(x, y, 276f, 50f));
        ScoreCell(x, y, 92f, "SCORE", $"{score:0}");
        ScoreCell(x + 92f, y, 92f, "ALTITUDE", $"{altitude:0} m");
        ScoreCell(x + 184f, y, 92f, "BONES", $"{broken}/12");
    }
    public void DrawRecords(Vector2 center, string records, string notice)
    {
        if (string.IsNullOrEmpty(records) && string.IsNullOrEmpty(notice)) return;
        Rect rect = new(center.x - 127f, center.y + 102f, 254f, 78f);
        Panel(rect);
        GUI.Label(new Rect(rect.x + 8f, rect.y + 5f, rect.width - 16f, 40f), string.IsNullOrEmpty(records) ? "PERSONAL BESTS" : records, caption);
        GUI.Label(new Rect(rect.x + 8f, rect.y + 41f, rect.width - 16f, 32f), notice ?? "PERSONAL BESTS", recordMessage);
    }

    bool DrawResult(Vector2 center, StuntResultView result, bool lastRound)
    {
        Rect rect = ResultRect(center);
        Panel(rect);
        GUI.Label(new Rect(rect.x, rect.y + (result.BowlingLayout ? 11f : 8f), rect.width, result.BowlingLayout ? 19f : 22f), result.Title, caption);
        GUI.Label(new Rect(rect.x, rect.y + (result.BowlingLayout ? 31f : 32f), rect.width, result.BowlingLayout ? 33f : 34f), result.Value, speed);
        if (result.Detail != null) GUI.Label(new Rect(rect.x + 12f, rect.y + 77f, rect.width - 24f, 26f), result.Detail, message);
        GUI.Label(new Rect(rect.x + 12f, rect.y + (result.Detail == null ? 91f : 103f), rect.width - 24f, result.Detail == null ? 28f : 26f), result.Total, message);
        return ContinueButton(rect, lastRound);
    }

    // Bounds in the generated front-view skeleton, measured from the top left.
    static readonly Rect[] BoneRegions =
    {
        new(.405f, .025f, .19f, .135f), new(.35f, .16f, .30f, .23f),
        new(.355f, .39f, .29f, .105f),
        new(.62f, .19f, .11f, .155f), new(.66f, .345f, .19f, .23f),
        new(.27f, .19f, .11f, .155f), new(.15f, .345f, .19f, .23f),
        new(.54f, .495f, .105f, .19f), new(.54f, .685f, .16f, .29f),
        new(.355f, .495f, .105f, .19f), new(.30f, .685f, .16f, .29f),
        new(.477f, .16f, .073f, .23f)
    };
    static readonly int[] BoneArt = { 0, 1, 2, 3, 4, 3, 4, 5, 6, 5, 6, 7 };

    static void Stroke(Vector2 a, Vector2 b, float width, Color color)
    {
        Matrix4x4 previous = GUI.matrix;
        GUI.matrix = previous * Matrix4x4.Translate(a) * Matrix4x4.Rotate(Quaternion.Euler(0, 0, Vector2.SignedAngle(Vector2.right, b - a)));
        Shape(new Rect(0, -width * .5f, Vector2.Distance(a, b), width), color, width * .5f);
        GUI.matrix = previous;
    }

    internal void DrawBoneMap(Rect rect, StuntBoneDamage damage)
    {
        Panel(rect);
        GUI.Label(new Rect(rect.x, rect.y + 7f, rect.width, 23f), "ROUND DAMAGE", value);
        GUI.Label(new Rect(rect.x, rect.y + 31f, rect.width, 18f), $"{damage.Count} / {StuntBoneDamage.Bones.Length} REGIONS CRUSHED", caption);
        if (!skeleton) return;
        float height = rect.height - 57f;
        float width = height * skeleton.width / skeleton.height;
        Rect image = new(rect.center.x - width * .5f, rect.y + 51f, width, height);
        GUI.DrawTexture(image, skeleton);
        Color previous = GUI.color;
        GUI.color = new Color(1f, .52f, .12f) * previous;
        for (int i = 0; i < BoneRegions.Length; i++)
        {
            if (!damage.IsBroken(i)) continue;
            Rect region = BoneRegions[i];
            Rect target = new(image.x + region.x * image.width, image.y + region.y * image.height,
                region.width * image.width, region.height * image.height);
            GUI.DrawTextureWithTexCoords(target, skeleton,
                new Rect(region.x, 1f - region.yMax, region.width, region.height));
        }
        // Keep the central spine distinct when only the surrounding ribs are fractured.
        if (damage.IsBroken(1) && !damage.IsBroken(11))
        {
            GUI.color = previous;
            Rect spine = BoneRegions[11];
            GUI.DrawTextureWithTexCoords(new Rect(image.x + spine.x * image.width, image.y + spine.y * image.height,
                spine.width * image.width, spine.height * image.height), skeleton,
                new Rect(spine.x, 1f - spine.yMax, spine.width, spine.height));
        }
        GUI.color = previous;
    }

    internal void DrawBoneBreak(Vector2 center, StuntBoneDamage damage, Vector2 hit)
    {
        int region = damage.Active;
        if (region < 0 || boneFrames == null) return;
        Texture2D frames = boneFrames[BoneArt[region]];
        if (!frames) return;
        float p = damage.Progress;
        int frame = p < .18f ? 0 : p < .36f ? 1 : p < .64f ? 2 : 3;
        Stroke(hit, center, 1.5f, AccentColor);
        Shape(new Rect(hit.x - 4f, hit.y - 4f, 8f, 8f), AccentColor, 4f);
        Rect panel = new(center.x - 103f, center.y - 109f, 206f, 254f);
        Panel(panel);
        Shape(new Rect(panel.x + 12f, panel.y + 11f, panel.width - 24f, 2f), AccentColor);
        GUI.Label(new Rect(panel.x, panel.y + 18f, panel.width, 20f), StuntBoneDamage.Names[region], caption);
        float size = Mathf.Lerp(158f, 181f, Mathf.Clamp01(p * 7f));
        Vector2 pivot = center + Vector2.up * 4f;
        float shake = frame == 1 ? Mathf.Sin(p * 140f) * 2f : 0f;
        Rect image = new(pivot.x - size * .5f + shake, pivot.y - size * .5f, size, size);
        Matrix4x4 previous = GUI.matrix;
        float angle = region is >= 3 and <= 10 ? -24f : -5f;
        GUI.matrix = previous * Matrix4x4.Translate(pivot) * Matrix4x4.Rotate(Quaternion.Euler(0, 0, angle)) * Matrix4x4.Translate(-pivot);
        // Each anatomy sheet is a 2 x 2 animation: intact, cracked, snapped, shattered.
        float u = frame % 2 * .5f;
        float v = frame < 2 ? .5f : 0f;
        bool mirror = region is 5 or 6 or 9 or 10;
        GUI.DrawTextureWithTexCoords(image, frames,
            new Rect(mirror ? u + .5f : u, v, mirror ? -.5f : .5f, .5f));
        GUI.matrix = previous;
        GUI.Label(new Rect(panel.x, panel.yMax - 34f, panel.width, 25f), "BONE CRUSHED", value);
    }
    StuntHudAction DrawGame(StuntHudState s)
    {
        GUI.matrix = Matrix4x4.Scale(Vector3.one * StuntScreen.Scale);
        Rect safe = Screen.safeArea;
        float leftEdge = safe.xMin / StuntScreen.Scale + 16f;
        float rightEdge = safe.xMax / StuntScreen.Scale - 16f;
        float top = (Screen.height - safe.yMax) / StuntScreen.Scale + 16f;
        float bottom = (Screen.height - safe.yMin) / StuntScreen.Scale - 16f;
        Vector2 center = new((leftEdge + rightEdge) * .5f, (top + bottom) * .5f);
        bool mobile = Application.isMobilePlatform;
        float force = s.Force;

        if (s.Playing && s.Phase == StuntPhase.Result && Time.time >= s.ShowResultAt && s.Leaderboard != null && s.Leaderboard.Visible)
        {
            float popupHeight = Mathf.Min(s.Leaderboard.PreferredHeight, bottom - top);
            return DrawLeaderboardPopup(s.Leaderboard, new Rect(center.x - Mathf.Min(500f, rightEdge - leftEdge) / 2f, center.y - popupHeight / 2f,
                Mathf.Min(500f, rightEdge - leftEdge), popupHeight));
        }

        if (s.Kind == StuntKind.FreeFall) DrawFreeFallScore(leftEdge, top, s.Score, s.Altitude, s.Damage.Count);
        else DrawScore(leftEdge, top, s.Round, s.Rounds, s.Score,
            s.Kind == StuntKind.Football ? "GOAL" : s.Kind == StuntKind.Darts ? "TILES" : s.Kind == StuntKind.RingOfFire ? "RINGS" : (s.Kind != StuntKind.Bowling) ? "MAX JUMP" : "PINS DOWN",
            s.Kind == StuntKind.Football ? s.FootballPoints.ToString() : s.Kind == StuntKind.Darts ? s.DartTilesHit.ToString() : s.Kind == StuntKind.RingOfFire ? $"{s.RingHits}/{s.RingCount}" : (s.Kind != StuntKind.Bowling) ? $"{s.BestJump:0.#} m" : $"{s.RoundHits}/{s.PinCount}");
        if (s.Kind != StuntKind.FreeFall && s.Phase != StuntPhase.Result && s.Damage.Remaining <= 0f)
        {
            if (s.Ejected)
            {
                if (!s.Splash) DrawAirSpeed(rightEdge, bottom, s.AirSpeed);
            }
            else
                DrawInstruments(rightEdge, bottom,
                    s.CarKmh, force);
        }
        if (!s.Playing) return StuntHudAction.None;

        if (s.MenuOpen)
        {
            DrawPausePanel(center);
            if (PauseChoice(center, 0, "RESUME")) return StuntHudAction.TogglePause;
            if (PauseChoice(center, 1, "STUNT SELECT")) return StuntHudAction.MainMenu;
            return StuntHudAction.None;
        }
        if (MenuButton(new Rect(rightEdge - 94f, top, 44f, 44f), true)) return StuntHudAction.Restart;
        if (MenuButton(new Rect(rightEdge - 44f, top, 44f, 44f), false)) return StuntHudAction.TogglePause;
        if (s.Kind == StuntKind.FreeFall)
        {
            DrawPrompt(new Rect(center.x - 75f, top, 150f, 30f), $"FREE FALL · {s.Round}/{s.Rounds}");
            if (Time.time < s.FreeFallNoticeUntil) DrawPrompt(new Rect(center.x - 100f, top + 36f, 200f, 30f), s.FreeFallNotice);
            if (s.Phase == StuntPhase.Flying && !s.FreeFallLanded && !s.Splash)
            {
                DrawDrivePad(StuntScreen.FreeFallPad, s.Stick, StuntScreen.StickTravel);
                DrawPrompt(new Rect(StuntScreen.FreeFallPad.x - 55f, StuntScreen.FreeFallPad.y + 58f, 110f, 22f), "AIR STEER");
                int seconds = Mathf.CeilToInt(Mathf.Max(0f, FreeFallCourse.RoundSeconds - s.FlightTime));
                DrawPrompt(new Rect(rightEdge - 100f, bottom - 35f, 100f, 35f), $"TIME {seconds / 60}:{seconds % 60:00}");
            }
        }
        if (s.Splash && s.Phase == StuntPhase.Flying)
            DrawPrompt(new Rect(center.x - 118f, top, 236f, 30f), "SPLASH! SWIM BREAK");
        else if (s.Kind == StuntKind.Football && s.Phase == StuntPhase.Flying && Time.time < s.BonusUntil)
            DrawPrompt(new Rect(center.x - 118f, top, 236f, 30f), $"{s.FootballResult} +{s.FootballPoints}");
        if (!s.Splash && s.Kind == StuntKind.Darts && s.Phase == StuntPhase.Flying && Time.time < s.BonusUntil)
            DrawPrompt(new Rect(center.x - 64f, top, 128f, 30f), $"{s.DartPoints} POINTS");
        if (s.Kind != StuntKind.FreeFall && !s.Splash && (s.Kind != StuntKind.Bowling) && s.Kind != StuntKind.Darts && s.Kind != StuntKind.Football && s.Ejected && s.Phase == StuntPhase.Flying)
            DrawPrompt(new Rect(center.x - 64f, top, 128f, 30f), Time.time < s.BonusUntil
                ? (s.TargetBonus > 0 ? $"TARGET +{s.TargetBonus}" : $"RING +{FireRingCourse.BonusPerRing}") : $"{s.JumpMetres:F1} m");
        if (s.CanDrive)
        {
            string prompt = s.Phase == StuntPhase.Aiming ? "Release to eject" : mobile ? null : "Hold Space to charge force";
            if (prompt != null)
                DrawPrompt(new Rect(center.x - 118f, top, 236f, 30f), prompt);

            {
                StuntScreen.ControlRects(out _, out _, out Rect aim);
                Vector2 origin = s.DriveFinger >= 0 ? s.StickOrigin : new Vector2(leftEdge + 58f, bottom - 58f);
                if (mobile) DrawDrivePad(origin, s.Stick, StuntScreen.StickTravel);
                GUI.enabled = s.CanAim || s.Phase == StuntPhase.Aiming;
                DrawChargeButton(aim, s.Phase == StuntPhase.Aiming ? "RELEASE" : "CHARGE");
                GUI.enabled = true;
            }
        }

        if (s.Kind != StuntKind.FreeFall && s.CanNudge)
        {
            if (mobile)
            {
                StuntScreen.ControlRects(out Rect left, out Rect right, out _);
                DrawSteerButton(left, false, s.AirSteer < 0);
                DrawSteerButton(right, true, s.AirSteer > 0);
            }
            else DrawPrompt(new Rect(center.x - 90f, bottom - 30f, 180f, 30f), "Hold A / D to steer");
        }

        if (s.Playing && !s.MenuOpen && s.Phase == StuntPhase.Flying && s.Damage.Remaining > 0f)
        {
            Vector3 hit = s.BoneScreenPoint;
            Vector2 anchor = new(hit.x / StuntScreen.Scale, (Screen.height - hit.y) / StuntScreen.Scale);
            DrawBoneBreak(new Vector2(rightEdge - 105f, center.y), s.Damage,
                hit.z > 0f ? anchor : new Vector2(rightEdge - 105f, center.y));
        }
        Vector2 resultCenter = center + Vector2.right * 137f;
        if (s.Phase == StuntPhase.Result && Time.time >= s.ShowResultAt)
        {
            DrawBoneMap(new Rect(center.x - 264f, center.y - 146f, 254f, 326f), s.Damage);
            DrawRecords(resultCenter, s.Records, s.RecordNotice);
            if (s.Leaderboard != null && LeaderboardButton(new Rect(center.x - 90f, top + 4f, 180f, 30f)))
            { return StuntHudAction.OpenRankings; }
        }
        float untilGo = s.GoAt - Time.unscaledTime;
        if (s.Phase == StuntPhase.Countdown || (s.CanDrive && untilGo > -.7f))
            DrawCountdown(center, untilGo);
        else if (s.Phase == StuntPhase.Result && Time.time >= s.ShowResultAt && DrawResult(resultCenter, s.Result, s.MatchFinished))
        { return StuntHudAction.AdvanceRound; }

        if (s.Phase == StuntPhase.Result && Time.time >= s.ShowResultAt && ResultMenuButton(resultCenter))
        { return StuntHudAction.MainMenu; }

        return StuntHudAction.None;
    }

}
