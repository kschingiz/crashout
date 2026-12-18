using UnityEngine;

[ExecuteAlways]
[DisallowMultipleComponent]
public sealed class BowlingHud : MonoBehaviour
{
    static readonly Color TextColor = new(.95f, .90f, .82f);
    static readonly Color AccentColor = new(1f, .70f, .10f);
    GUIStyle caption, value, speed, message, countdown, action, darkAction, graphite, amber;
    Texture2D icons;
    [SerializeField] StuntBowling game;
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
        graphite = PlateStyle("GraphitePlate");
        amber = PlateStyle("AmberPlate");
        icons = Resources.Load<Texture2D>("DockyardHUD/ControlIcons");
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

    public void DrawAction(Rect rect, string text, bool charge, bool active = false)
    {
        Panel(rect, charge);
        if (active) Shape(new Rect(rect.x + 10f, rect.yMax - 4f, rect.width - 20f, 2f), AccentColor);
        DrawIcon(new Rect(rect.x + 6f, rect.center.y - 11f, 22f, 22f), charge ? 3 : 2);
        GUI.Label(new Rect(rect.x + 26f, rect.y, rect.width - 31f, rect.height), text, charge ? darkAction : action);
    }

    bool TextButton(Rect rect, string text)
    {
        Panel(rect, true);
        GUI.Label(rect, text, darkAction);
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
        if (!game || !game.isActiveAndEnabled) return;
        InitializeStyles();
        game.DrawHud(this, Application.IsPlaying(gameObject));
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

    public void DrawCountdown(Vector2 center, float remaining)
    {
        Rect rect = new(center.x - 81f, center.y - 47f, 162f, 94f);
        Panel(rect);
        string text = remaining > 0f ? Mathf.CeilToInt(remaining).ToString() : "GO!";
        GUI.Label(rect, text, countdown);
    }

    public bool DrawJumpResult(Vector2 center, float height, float best, float total, bool lastRound, bool longJump)
    {
        Rect rect = new(center.x - 120f, center.y - 78f, 240f, 156f);
        Panel(rect);
        GUI.Label(new Rect(rect.x, rect.y + 8f, rect.width, 22f), longJump ? "LONG JUMP" : "HIGH JUMP", caption);
        GUI.Label(new Rect(rect.x, rect.y + 32f, rect.width, 34f), $"{height:F1} m", speed);
        GUI.Label(new Rect(rect.x, rect.y + 73f, rect.width, 22f), $"Max jump  {best:0.#} m     Score  {total:0.#}", message);
        return TextButton(new Rect(rect.x + 30f, rect.y + 109f, 180f, 34f), lastRound ? "PLAY AGAIN" : "NEXT ROUND");
    }

    public bool DrawResult(Vector2 center, int pinsDown, int pinCount, int pointsPerPin, bool lastRound, int total)
    {
        Rect rect = new(center.x - 127f, center.y - 83f, 254f, 166f);
        Panel(rect);
        GUI.Label(new Rect(rect.x, rect.y + 11f, rect.width, 19f), "PINS KNOCKED DOWN", caption);
        GUI.Label(new Rect(rect.x, rect.y + 31f, rect.width, 33f), $"{pinsDown} / {pinCount}", speed);
        GUI.Label(new Rect(rect.x, rect.y + 66f, rect.width, 20f),
            $"{pinsDown} × {pointsPerPin} points  =  +{pinsDown * pointsPerPin}", message);
        GUI.Label(new Rect(rect.x, rect.y + 90f, rect.width, 20f),
            $"{(lastRound ? "Final score" : "Total score")}  {total:N0}", value);
        return TextButton(new Rect(rect.x + 37f, rect.y + 120f, 180f, 34f), lastRound ? "PLAY AGAIN" : "NEXT ROUND");
    }
}
