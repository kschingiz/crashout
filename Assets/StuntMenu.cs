using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class StuntMenu : MonoBehaviour
{
    enum Page { Driver, Car, Stunt }
    public enum Stunt { Bowling, HighJump, LongJump }
    public static Stunt SelectedStunt { get; private set; }

    readonly string[] driverNames = { "MAN", "WOMAN" };
    readonly string[] stuntNames = { "BOWLING", "HIGH JUMP", "LONG JUMP" };
    readonly Dictionary<string, Sprite> art = new();
    StuntLoadout loadout;
    RectTransform canvasRect, panel;
    Image backdrop;
    AspectRatioFitter backdropFit;
    Page page;
    bool setup;
    int driver, car;
    Rect lastSafe;
    Vector2 lastSize;

    void Start()
    {
        loadout = StuntLoadout.Load();
        driver = PlayerPrefs.GetInt(StuntLoadout.DriverKey, -1);
        car = PlayerPrefs.GetInt(StuntLoadout.CarKey, -1);
        setup = driver < 0 || driver >= driverNames.Length || car < 0 || car >= loadout.finishes.Length;
        driver = Mathf.Clamp(driver, 0, driverNames.Length - 1);
        car = Mathf.Clamp(car, 0, loadout.finishes.Length - 1);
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
        var backgroundCamera = new GameObject("Menu camera", typeof(Camera)).GetComponent<Camera>();
        backgroundCamera.clearFlags = CameraClearFlags.SolidColor;
        backgroundCamera.backgroundColor = Color.black;
        backgroundCamera.cullingMask = 0;
        Show(setup ? Page.Driver : Page.Stunt);
    }

    Sprite Artwork(string key)
    {
        if (!art.TryGetValue(key, out var sprite))
        {
            sprite = Resources.Load<Sprite>("StuntMenu/" + key);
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
    }

    void Show(Page next)
    {
        if (panel)
        {
            panel.gameObject.SetActive(false);
            Destroy(panel.gameObject);
        }
        page = next;
        panel = new GameObject(next + " picker", typeof(RectTransform)).GetComponent<RectTransform>();
        panel.SetParent(canvasRect, false);
        panel.sizeDelta = new Vector2(1920, 1080);
        Fit();


        // Full-bleed trim extends beyond the safe area. Every interactive element stays inside it.
        Plate("SteelRail", 960, 40, 5000, 80);
        Plate("SteelRail", 960, 1058, 5000, 44);
        Plate("HazardStripe", 1773, 46, 245, 41);
        Plate("HazardStripe", 131, 1057, 188, 27);
        Plate("Wordmark", 205, 49, 320, 78);
        if (next != Page.Driver)
        {
            Plate("DarkTab", 1745, 100, 258, 65);
            Label("5 ROUNDS", 1745, 100, 230, 58, 43);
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
            var profile = loadout.finishes[car];
            Label(profile.name.ToUpperInvariant(), 286, 320, 410, 84, 64);
            int maxAccel = 1, maxSpeed = 1, maxNitro = 1;
            foreach (var option in loadout.finishes)
            {
                maxAccel = Mathf.Max(maxAccel, option.accelerationPercent);
                maxSpeed = Mathf.Max(maxSpeed, option.topSpeedKmh);
                maxNitro = Mathf.Max(maxNitro, option.nitroBonusPercent);
            }
            CarStat(421, "ACCELERATION", $"{profile.accelerationPercent}%", profile.accelerationPercent, maxAccel);
            CarStat(518, "TOP SPEED", $"{profile.topSpeedKmh} KM/H", profile.topSpeedKmh, maxSpeed);
            CarStat(615, "NITRO BONUS", $"+{profile.nitroBonusPercent}%", profile.nitroBonusPercent, maxNitro);
            float step = Mathf.Min(220f, 1320f / loadout.finishes.Length);
            for (int i = 0; i < loadout.finishes.Length; i++)
            {
                int id = i;
                float x = 960 + (i - (loadout.finishes.Length - 1) * .5f) * step;
                Card(x, 836, step - 12, 118, null, CarArt(i), car == i, () => SelectCar(id));
            }
            float arrowOffset = step * loadout.finishes.Length / 2 + 54;
            Arrow(960 - arrowOffset, "<", -1);
            Arrow(960 + arrowOffset, ">", 1);
            ActionButton(setup ? "CONTINUE" : "CONFIRM", Confirm);
        }
        else
        {
            DrawLoadout();
            for (int i = 0; i < stuntNames.Length; i++)
            {
                int id = i;
                Card(397 + i * 563, 594, 535, 615, stuntNames[i], "Event" + i,
                    (int)SelectedStunt == i, () => { SelectedStunt = (Stunt)id; Show(Page.Stunt); });
            }
            ActionButton("START", () => SceneManager.LoadScene(SelectedStunt == Stunt.Bowling ? "Bowling" : "HighJump"));
        }
        if (page != Page.Stunt && (!setup || page == Page.Car))
        {
            Click(Plate("DarkTab", 135, 143, 170, 84), Back);
            Label("< BACK", 135, 141, 145, 70, 42);
        }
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
        Click(Plate("DarkTab", 1160, 234, 424, 76), () => Show(Page.Car));
        Plate(CarArt(car), 1018, 231, 99, 52).preserveAspect = true;
        Label(loadout.finishes[car].name.ToUpperInvariant(), 1182, 231, 215, 62, 40);
        Plate("EditIcon", 1324, 231, 43, 43);
    }

    void Crop(string key, float x, float y, float w, float h)
    {
        var crop = Rect("Artwork crop", x, y, w, h);
        crop.gameObject.AddComponent<RectMask2D>();
        var image = Plate(key, x, y, w, h);
        image.transform.SetParent(crop, false);
        bool portrait = key.StartsWith("Portrait", StringComparison.Ordinal);
        if (portrait) image.rectTransform.pivot = new Vector2(.5f, 1f);
        image.rectTransform.anchoredPosition = Vector2.zero;
        var fit = image.gameObject.AddComponent<AspectRatioFitter>();
        fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        fit.aspectRatio = image.sprite.rect.width / image.sprite.rect.height;
    }

    void Card(float x, float y, float w, float h, string title, string sprite, bool selected, Action choose)
    {
        float caption = title == null ? 0f : 83f;
        if (title == null)
            Plate(sprite, x, y, w - 18, h - 16).preserveAspect = true;
        else
            Crop(sprite, x, y - caption / 2, w - 12, h - caption - 9);
        if (title != null)
        {
            Plate("CaptionRail", x, y + (h - caption) / 2, w - 8, caption);
            Label(title, x, y + (h - caption) / 2, w - 36, caption, 64);
        }
        Click(Plate(selected ? "CardSelectedFrame" : "CardDefaultFrame", x, y, w, h), choose);
    }

    void Arrow(float x, string glyph, int step)
    {
        Click(Plate("DarkTab", x, 836, 92, 98), () =>
            SelectCar((car + step + loadout.finishes.Length) % loadout.finishes.Length));
        Label(glyph, x, 832, 76, 89, 65);
    }

    void ActionButton(string title, Action action)
    {
        Click(Plate("OrangeTab", 960, 980, 560, 110), action);
        Label(title + "   »", 960, 977, 474, 100, 73);
    }

    RectTransform Rect(string name, float x, float y, float w, float h)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(panel, false);
        rect.anchoredPosition = new Vector2(x - 960, 540 - y);
        rect.sizeDelta = new Vector2(w, h);
        return rect;
    }

    Image Plate(string key, float x, float y, float w, float h)
    {
        var image = Rect(key ?? "Card", x, y, w, h).gameObject.AddComponent<Image>();
        if (key != null)
        {
            image.sprite = Artwork(key);
            image.type = image.sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
        }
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

    TextMeshProUGUI Label(string value, float x, float y, float w, float h, float size)
    {
        var text = Rect(value, x, y, w, h).gameObject.AddComponent<TextMeshProUGUI>();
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
