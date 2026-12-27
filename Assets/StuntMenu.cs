using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed partial class StuntMenu : MonoBehaviour
{
    enum Page { Driver, Car, Stunt, Leaderboard, SignIn }
    public enum Stunt { Bowling, HighJump, LongJump, RingOfFire, Darts, Football, FreeFall }
    public static Stunt SelectedStunt { get; private set; } = Stunt.Football;

    readonly string[] driverNames = { "DAN", "ELLA" };
    readonly string[] stuntNames = { "BOWLING", "HIGH JUMP", "LONG JUMP", "RING OF FIRE", "DARTS", "FOOTBALL", "FREE FALL" };
    readonly Stunt[] stuntOrder = { Stunt.Football, Stunt.HighJump, Stunt.LongJump, Stunt.Bowling, Stunt.Darts, Stunt.RingOfFire };
    readonly Dictionary<string, Sprite> art = new();
    [SerializeField] Texture2D ringOfFirePreview, dartsPreview;
    StuntLoadout loadout;
    RectTransform canvasRect, panel;
    Image backdrop;
    AspectRatioFitter backdropFit;
    ScrollRect stuntScrollRect;
    Button stuntLeft, stuntRight;
    float stuntScrollPosition;
    Page page;
    bool setup;
    int driver, car;
    Rect lastSafe;
    Vector2 lastSize;

    void Start()
    {
        if (SelectedStunt == Stunt.FreeFall) SelectedStunt = Stunt.Football;
        loadout = StuntLoadout.Load();
        driver = PlayerPrefs.GetInt(StuntLoadout.DriverKey, -1);
        car = PlayerPrefs.GetInt(StuntLoadout.CarKey, -1);
        if (car >= loadout.cars.Length)
        {
            car = loadout.cars.Length - 1;
            PlayerPrefs.SetInt(StuntLoadout.CarKey, car);
        }
        setup = driver < 0 || driver >= driverNames.Length || car < 0 || car >= loadout.cars.Length;
        driver = Mathf.Clamp(driver, 0, driverNames.Length - 1);
        car = Mathf.Clamp(car, 0, loadout.cars.Length - 1);
        var canvas = new GameObject("Menu canvas", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasRect = (RectTransform)canvas.transform;
        canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvas.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = .5f;
        new GameObject("Menu input", typeof(EventSystem), typeof(StandaloneInputModule));
        backdrop = new GameObject("Dockyard", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        backdrop.transform.SetParent(canvasRect, false);
        backdrop.rectTransform.anchorMin = Vector2.zero;
        backdrop.rectTransform.anchorMax = Vector2.one;
        backdrop.rectTransform.sizeDelta = Vector2.zero;
        backdropFit = backdrop.gameObject.AddComponent<AspectRatioFitter>();
        backdropFit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        backdrop.sprite = Artwork("Yard");
        backdropFit.aspectRatio = backdrop.sprite.rect.width / backdrop.sprite.rect.height;
        backdrop.color = new Color(.69f, .69f, .69f);
        backdrop.raycastTarget = false;
        var backgroundCamera = new GameObject("Menu camera", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();
        backgroundCamera.clearFlags = CameraClearFlags.SolidColor;
        backgroundCamera.backgroundColor = Color.black;
        backgroundCamera.cullingMask = 0;
        StuntMusic.Play(.18f);
        Show(setup ? Page.Driver : Page.Stunt);
        OfferStartupSignIn();
    }

    Sprite Artwork(string key)
    {
        if (!art.TryGetValue(key, out var sprite))
        {
            string path = "StuntMenu/" + key;
            sprite = Resources.Load<Sprite>(path);
            Texture2D texture = key switch { "Event3" => ringOfFirePreview, "Event4" => dartsPreview, _ => null };
            if (!sprite && texture)
                sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(.5f, .5f));
            art.Add(key, sprite);
        }
        return sprite;
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape)) Back();
        if (lastSafe != Screen.safeArea || lastSize != canvasRect.rect.size) Fit();
    }

    void Fit()
    {
        lastSafe = Screen.safeArea;
        lastSize = canvasRect.rect.size;
        Vector2 units = new(lastSize.x / Screen.width, lastSize.y / Screen.height);
        panel.anchoredPosition = Vector2.Scale(lastSafe.center - new Vector2(Screen.width, Screen.height) / 2, units);
        float scale = Mathf.Min(lastSafe.width * units.x / 1920f, lastSafe.height * units.y / 1080f);
        panel.localScale = Vector3.one * scale;
        if (stuntScrollRect)
        {
            var rect = (RectTransform)stuntScrollRect.transform;
            rect.sizeDelta = new Vector2(lastSafe.width * units.x / scale - 96f, rect.sizeDelta.y);
            stuntScrollRect.horizontal = stuntScrollRect.content.rect.width > rect.rect.width;
            if (stuntScrollRect.horizontal) stuntScrollRect.horizontalNormalizedPosition = stuntScrollPosition;
            else stuntScrollRect.content.anchoredPosition = Vector2.zero;
            UpdateStuntArrows();
        }
    }

    void Show(Page next)
    {
        if (panel)
        {
            panel.gameObject.SetActive(false);
            Destroy(panel.gameObject);
        }
        stuntScrollRect = null;
        stuntLeft = stuntRight = null;
        page = next;
        panel = new GameObject(next + " picker", typeof(RectTransform)).GetComponent<RectTransform>();
        panel.SetParent(canvasRect, false);
        panel.sizeDelta = new Vector2(1920, 1080);
        Fit();
        if (next is Page.Leaderboard or Page.SignIn) { DrawOnline(next); return; }

        // Full-bleed trim extends beyond the safe area. Every interactive element stays inside it.
        Plate("SteelRail", 960, 40, 5000, 80);
        Plate("SteelRail", 960, 1058, 5000, 44);
        Plate("HazardStripe", 1773, 46, 245, 41);
        Plate("HazardStripe", 131, 1057, 188, 27);
        Plate("CrashoutLogo", 85, 44, 80, 80);
        Plate("Wordmark", 293, 49, 320, 78);
        if (next != Page.Driver)
        {
            Plate("DarkTab", 1745, 100, 258, 65);
            Label($"{StuntBowling.RoundsPerMatch} ROUNDS", 1745, 100, 230, 58, 43);
        }
        string noun = next == Page.Driver ? "DRIVER" : next == Page.Car ? "CAR" : "STUNT";
        Plate("DarkTab", 960, 132, 920, 112);
        Label("CHOOSE YOUR " + noun, 960, 128, 880, 109, 89);
        if (next == Page.Driver)
        {
            for (int i = 0; i < driverNames.Length; i++)
            {
                int id = i;
                Card(657 + i * 606, 568, 560, 675, driverNames[i], "Portrait" + i,
                    driver == i, () => { driver = id; Show(Page.Driver); });
            }
            ActionButton(setup ? "CONTINUE" : "CONFIRM", Confirm);
        }
        else if (next == Page.Car)
        {
            Plate(CarArt(car), 1070, 502, 1000, 436).preserveAspect = true;
            Plate("DarkTab", 286, 323, 455, 92);
            var profile = loadout.cars[car];
            Label(profile.name.ToUpperInvariant(), 286, 320, 410, 84, 64);
            int maxAccel = 1, maxSpeed = 1, maxNitro = 1;
            foreach (var option in loadout.cars)
            {
                maxAccel = Mathf.Max(maxAccel, option.accelerationPercent);
                maxSpeed = Mathf.Max(maxSpeed, option.topSpeedKmh);
                maxNitro = Mathf.Max(maxNitro, option.nitroBonusPercent);
            }
            CarStat(421, "ACCELERATION", $"{profile.accelerationPercent}%", profile.accelerationPercent, maxAccel);
            CarStat(518, "TOP SPEED", $"{profile.topSpeedKmh} KM/H", profile.topSpeedKmh, maxSpeed);
            CarStat(615, "NITRO BONUS", $"+{profile.nitroBonusPercent}%", profile.nitroBonusPercent, maxNitro);
            float step = Mathf.Min(220f, 1320f / loadout.cars.Length);
            for (int i = 0; i < loadout.cars.Length; i++)
            {
                int id = i;
                float x = 960 + (i - (loadout.cars.Length - 1) * .5f) * step;
                Card(x, 836, step - 12, 118, null, CarArt(i), car == i, () => SelectCar(id));
            }
            float arrowOffset = step * loadout.cars.Length / 2 + 54;
            Arrow(960 - arrowOffset, "<", -1);
            Arrow(960 + arrowOffset, ">", 1);
            ActionButton(setup ? "CONTINUE" : "CONFIRM", Confirm);
        }
        else
        {
            DrawLoadout();
            OnlineButton("LEADERBOARD", 300, 234, 410, () => OpenLeaderboard());
            OnlineButton(StuntOnline.Shared.CanSubmit ? "ACCOUNT" : "SIGN IN", 1640, 234, 350, () => OpenSignIn(Page.Stunt));
            var musicCredit = Plate(null, 1530, 1058, 690, 38);
            musicCredit.color = Color.clear;
            Click(musicCredit, () => Application.OpenURL("https://creativecommons.org/licenses/by/4.0/"));
            Label("GEARHEAD · KEVIN MACLEOD (INCOMPETECH.COM) · CC BY 4.0 · LOOP EDIT", 1530, 1058, 690, 36, 23);
            DrawStuntCards();
            ActionButton("START", () => SceneManager.LoadScene(SelectedStunt.ToString()));
        }
        if (page != Page.Stunt && (!setup || page == Page.Car))
        {
            Click(Plate("DarkTab", 135, 143, 170, 84), Back);
            Label("< BACK", 135, 141, 145, 70, 42);
        }
    }

    void DrawStuntCards()
    {
        const float width = 460f, height = 615f, gap = 24f;
        var root = Rect("Stunt scroller", 960, 594, 1800, height);
        var viewport = new GameObject("Viewport", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
        viewport.transform.SetParent(root, false);
        var viewportRect = (RectTransform)viewport.transform;
        viewportRect.anchorMin = Vector2.zero;
        viewportRect.anchorMax = Vector2.one;
        viewportRect.sizeDelta = Vector2.zero;
        viewport.GetComponent<Image>().color = Color.clear;
        var content = new GameObject("Stunt cards", typeof(RectTransform)).GetComponent<RectTransform>();
        content.SetParent(viewportRect, false);
        content.sizeDelta = new Vector2(stuntOrder.Length * width + (stuntOrder.Length - 1) * gap, height);
        for (int i = 0; i < stuntOrder.Length; i++)
        {
            int id = (int)stuntOrder[i];
            var card = Card(960, 540, width, height, stuntNames[id], "Event" + id,
                (int)SelectedStunt == id, () => { SelectedStunt = (Stunt)id; Show(Page.Stunt); });
            string records = StuntRecords.Shared.Summary((Stunt)id);
            if (records.Length > 0)
            {
                Plate("DarkTab", 960, 708, width - 26, 96, card);
                Label(records, 960, 708, width - 52, 84, 28, card);
            }
            card.SetParent(content, false);
            card.anchorMin = card.anchorMax = new Vector2(0f, .5f);
            card.anchoredPosition = new Vector2(width / 2 + i * (width + gap), 0f);
        }
        stuntScrollRect = root.gameObject.AddComponent<ScrollRect>();
        stuntScrollRect.viewport = viewportRect;
        stuntScrollRect.content = content;
        stuntScrollRect.vertical = false;
        stuntScrollRect.movementType = ScrollRect.MovementType.Clamped;
        stuntScrollRect.scrollSensitivity = 45f;
        Fit();
        stuntScrollRect.onValueChanged.AddListener(position =>
        {
            stuntScrollPosition = position.x;
            UpdateStuntArrows();
        });
        var left = Plate("OrangeTab", 570, 980, 100, 110);
        Click(left, () => ScrollStunts(-1));
        stuntLeft = left.GetComponent<Button>();
        Label("<", 570, 977, 76, 92, 73);
        var right = Plate("OrangeTab", 1350, 980, 100, 110);
        Click(right, () => ScrollStunts(1));
        stuntRight = right.GetComponent<Button>();
        Label(">", 1350, 977, 76, 92, 73);
        UpdateStuntArrows();
    }

    void ScrollStunts(int direction)
    {
        float overflow = stuntScrollRect.content.rect.width - stuntScrollRect.viewport.rect.width;
        if (overflow <= 0) return;
        stuntScrollRect.StopMovement();
        stuntScrollPosition = Mathf.Clamp01(stuntScrollRect.horizontalNormalizedPosition + direction * 484f / overflow);
        stuntScrollRect.horizontalNormalizedPosition = stuntScrollPosition;
        UpdateStuntArrows();
    }

    void UpdateStuntArrows()
    {
        if (!stuntLeft || !stuntRight) return;
        bool scrollable = stuntScrollRect.horizontal;
        float position = stuntScrollRect.horizontalNormalizedPosition;
        stuntLeft.interactable = scrollable && position > .001f;
        stuntRight.interactable = scrollable && position < .999f;
    }

    void CarStat(float y, string stat, string reading, int amount, int maximum)
    {
        Plate("DarkTab", 286, y, 455, 89);
        Label(stat, 211, y - 9, 254, 56, 41).alignment = TextAlignmentOptions.Left;
        Label(reading, 408, y - 9, 147, 56, 44).alignment = TextAlignmentOptions.Right;

        const float left = 85, width = 396;
        Plate(null, left + width / 2, y + 23, width, 9).color = new Color(.31f, .30f, .28f);
        float fill = width * Mathf.Clamp01((float)amount / maximum);
        Plate(null, left + fill / 2, y + 23, fill, 9).color = new Color(1f, .61f, .09f);
    }

    static string CarArt(int index) => "Finish" + index;

    void SelectCar(int id)
    {
        car = id;
        Show(Page.Car);
    }

    void Confirm()
    {
        if (page == Page.Driver && setup) { Show(Page.Car); return; }
        PlayerPrefs.SetInt(StuntLoadout.DriverKey, driver);
        PlayerPrefs.SetInt(StuntLoadout.CarKey, car);
        PlayerPrefs.Save();
        setup = false;
        Show(Page.Stunt);
    }

    void Back()
    {
        if (page == Page.SignIn) { CloseSignIn(); return; }
        if (page == Page.Leaderboard) { Show(setup ? Page.Driver : Page.Stunt); return; }
        if (page == Page.Stunt || (setup && page == Page.Driver)) return;
        if (setup) { Show(Page.Driver); return; }
        driver = PlayerPrefs.GetInt(StuntLoadout.DriverKey);
        car = PlayerPrefs.GetInt(StuntLoadout.CarKey);
        Show(Page.Stunt);
    }

    void DrawLoadout()
    {
        // Keep both saved choices editable without taking a row away from the stunt cards.
        Click(Plate("DarkTab", 748, 234, 372, 76), () => Show(Page.Driver));
        Crop("Portrait" + driver, 609, 231, 50, 55);
        Label(driverNames[driver], 745, 231, 190, 62, 40);
        Plate("EditIcon", 888, 231, 43, 43);
        if (SelectedStunt == Stunt.FreeFall) { Label("SKYDIVE · NO CAR", 1160, 234, 424, 76, 33); return; }
        Click(Plate("DarkTab", 1160, 234, 424, 76), () => Show(Page.Car));
        Plate(CarArt(car), 1018, 231, 99, 52).preserveAspect = true;
        Label(loadout.cars[car].name.ToUpperInvariant(), 1182, 231, 215, 62, 40);
        Plate("EditIcon", 1324, 231, 43, 43);
    }

    void Crop(string key, float x, float y, float w, float h, RectTransform parent = null)
    {
        var crop = Rect("Artwork crop", x, y, w, h, parent);
        crop.gameObject.AddComponent<RectMask2D>();
        var image = Plate(key, x, y, w, h, parent);
        image.transform.SetParent(crop, false);
        bool portrait = key.StartsWith("Portrait", StringComparison.Ordinal);
        if (portrait) image.rectTransform.pivot = new Vector2(.5f, 1f);
        image.rectTransform.anchoredPosition = Vector2.zero;
        var fit = image.gameObject.AddComponent<AspectRatioFitter>();
        fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        fit.aspectRatio = image.sprite ? image.sprite.rect.width / image.sprite.rect.height : w / h;
    }

    RectTransform Card(float x, float y, float w, float h, string title, string sprite, bool selected, Action choose)
    {
        var root = Rect(title ?? sprite, x, y, w, h);
        bool portrait = sprite.StartsWith("Portrait", StringComparison.Ordinal);
        float caption = title == null ? 0f : 83f;
        if (title == null)
            Plate(sprite, 960, 540, w - 18, h - 16, root).preserveAspect = true;
        else
            Crop(sprite, 960, 540 - caption / 2, w - 12, h - caption - 9, root);
        if (title != null)
        {
            Plate("CaptionRail", 960, 540 + (h - caption) / 2, w - 8, caption, root);
            Label(title, 960, 540 + (h - caption) / 2, w - 36, caption, 64, root);
        }
        var frame = Plate(portrait ? "CardDefaultFrame" :
            selected ? "CardSelectedFrame" : "CardDefaultFrame", 960, 540, w, h, root);
        if (portrait && selected)
            frame.color = new Color(1f, .72f, .3f);
        Click(frame, choose);
        return root;
    }

    void Arrow(float x, string glyph, int step)
    {
        Click(Plate("DarkTab", x, 836, 92, 98), () =>
            SelectCar((car + step + loadout.cars.Length) % loadout.cars.Length));
        Label(glyph, x, 832, 76, 89, 65);
    }

    void ActionButton(string title, Action action)
    {
        Click(Plate("OrangeTab", 960, 980, 560, 110), action);
        Label(title + "   »", 960, 977, 474, 100, 73);
    }

    RectTransform Rect(string name, float x, float y, float w, float h, RectTransform parent = null)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent ? parent : panel, false);
        rect.anchoredPosition = new Vector2(x - 960, 540 - y);
        rect.sizeDelta = new Vector2(w, h);
        return rect;
    }

    Image Plate(string key, float x, float y, float w, float h, RectTransform parent = null)
    {
        var image = Rect(key ?? "Card", x, y, w, h, parent).gameObject.AddComponent<Image>();
        if (key != null)
        {
            image.sprite = Artwork(key);
            image.type = image.sprite && image.sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
        }
        if (key != null && !image.sprite) image.color = new Color(.22f, .22f, .22f);
        image.raycastTarget = false;
        return image;
    }

    static void Click(Image image, Action action)
    {
        image.raycastTarget = true;
        var button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(() => action());
    }

    TextMeshProUGUI Label(string value, float x, float y, float w, float h, float size, RectTransform parent = null)
    {
        var text = Rect(value, x, y, w, h, parent).gameObject.AddComponent<TextMeshProUGUI>();
        // Tight, tall display lettering like the lettering on the reference plates.
        text.rectTransform.sizeDelta = new Vector2(w / .72f, h);
        text.rectTransform.localScale = new Vector3(.72f, 1f, 1f);
        text.text = value;
        text.alignment = TextAlignmentOptions.Center;
        text.fontStyle = FontStyles.Bold | FontStyles.Italic;
        text.fontSize = size;
        text.enableAutoSizing = true;
        text.fontSizeMin = size * .7f;
        text.fontSizeMax = size;
        text.characterSpacing = -2f;
        text.color = new Color(.98f, .96f, .92f);
        text.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(2, -3);
        text.raycastTarget = false;
        return text;
    }

}
