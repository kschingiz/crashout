using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

public sealed class CreditsPopup : MonoBehaviour
{
    static CreditsPopup instance;
    static int closedAtFrame = -1;
    static readonly Color Amber = new(1f, .68f, .10f);
    public static bool IsOpen => instance;
    public static bool BlocksInput => instance || closedAtFrame == Time.frameCount;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset() { instance = null; closedAtFrame = -1; }

    public static void Open()
    {
        if (instance) return;
        var root = new GameObject("Credits popup", typeof(RectTransform), typeof(Canvas), typeof(UnityEngine.UI.CanvasScaler), typeof(UnityEngine.UI.GraphicRaycaster));
        instance = root.AddComponent<CreditsPopup>();
        instance.Build();
    }

    public static void Close()
    {
        if (!instance) return;
        closedAtFrame = Time.frameCount;
        var root = instance.gameObject;
        instance = null;
        root.SetActive(false);
        Destroy(root);
    }

    void Update() { if (Input.GetKeyDown(KeyCode.Escape)) Close(); }
    void OnDestroy() { if (instance == this) instance = null; }

    void Build()
    {
        var canvas = GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 1000;
        var scaler = GetComponent<UnityEngine.UI.CanvasScaler>();
        scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = .5f;
        if (!EventSystem.current)
        {
            var input = new GameObject("Credits input", typeof(EventSystem), typeof(StandaloneInputModule));
            input.transform.SetParent(transform, false);
        }
        var backdrop = Box("Credits backdrop", transform, new Color(0f, 0f, 0f, .82f));
        Stretch(backdrop);
        var panel = Box("Credits panel", transform, new Color(.07f, .08f, .09f, .99f));
        // Use the device safe area for the modal, including notches and rounded corners.
        Rect safe = Screen.safeArea;
        panel.anchorMin = new Vector2(safe.xMin / Screen.width + safe.width / Screen.width * .05f, safe.yMin / Screen.height + safe.height / Screen.height * .04f);
        panel.anchorMax = new Vector2(safe.xMax / Screen.width - safe.width / Screen.width * .05f, safe.yMax / Screen.height - safe.height / Screen.height * .04f);
        panel.offsetMin = panel.offsetMax = Vector2.zero;
        var title = Text("CREDITS", panel, 54, Amber);
        AtTop(title.rectTransform, 30, -22, 900, 66);
        var subtitle = Text("Thanks to the artists and creators who helped make Crashout.", panel, 26, Color.white);
        AtTop(subtitle.rectTransform, 32, -86, 1340, 40);
        var close = Button("CLOSE", panel, Close);
        close.anchorMin = close.anchorMax = close.pivot = Vector2.one;
        close.anchoredPosition = new Vector2(-24, -24);
        close.sizeDelta = new Vector2(180, 64);

        var scrollRoot = new GameObject("Credits scroll", typeof(RectTransform), typeof(UnityEngine.UI.ScrollRect)).GetComponent<RectTransform>();
        scrollRoot.SetParent(panel, false); Stretch(scrollRoot);
        scrollRoot.offsetMin = new Vector2(30, 26); scrollRoot.offsetMax = new Vector2(-30, -140);
        var viewport = Box("Viewport", scrollRoot, Color.clear);
        Stretch(viewport); viewport.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();
        var content = new GameObject("Credits content", typeof(RectTransform), typeof(UnityEngine.UI.VerticalLayoutGroup), typeof(UnityEngine.UI.ContentSizeFitter)).GetComponent<RectTransform>();
        content.SetParent(viewport, false);
        content.anchorMin = new Vector2(0, 1); content.anchorMax = Vector2.one; content.pivot = new Vector2(.5f, 1);
        content.sizeDelta = Vector2.zero;
        var layout = content.GetComponent<UnityEngine.UI.VerticalLayoutGroup>();
        layout.spacing = 14; layout.padding = new RectOffset(8, 18, 8, 12);
        layout.childControlWidth = true; layout.childControlHeight = true;
        layout.childForceExpandWidth = true; layout.childForceExpandHeight = false;
        content.GetComponent<UnityEngine.UI.ContentSizeFitter>().verticalFit = UnityEngine.UI.ContentSizeFitter.FitMode.PreferredSize;
        var scroll = scrollRoot.GetComponent<UnityEngine.UI.ScrollRect>();
        scroll.viewport = viewport; scroll.content = content; scroll.horizontal = false;
        scroll.movementType = UnityEngine.UI.ScrollRect.MovementType.Clamped; scroll.scrollSensitivity = 45;
        string category = null;
        foreach (var credit in CreditsCatalog.Entries)
        {
            if (category != credit.category)
            {
                category = credit.category;
                var heading = Text(category, content, 34, Amber);
                heading.gameObject.AddComponent<UnityEngine.UI.LayoutElement>().preferredHeight = 52;
            }
            var row = Box(credit.title, content, new Color(.12f, .13f, .14f));
            row.gameObject.AddComponent<UnityEngine.UI.LayoutElement>().preferredHeight = 204;
            AtTop(Text(credit.title, row, 32, Color.white).rectTransform, 20, -12, 1200, 42);
            AtTop(Text(credit.creator + "  |  " + credit.license, row, 26, Amber).rectTransform, 20, -57, 1340, 36);
            AtTop(Text(credit.notes, row, 24, new Color(.85f, .86f, .87f)).rectTransform, 20, -96, 1400, 54);
            var source = Button("SOURCE", row, () => Application.OpenURL(credit.source));
            AtTop(source, 20, -153, 230, 44);
            var license = Button("LICENSE", row, () => Application.OpenURL(credit.licenseUrl));
            AtTop(license, 270, -153, 230, 44);
        }
        var original = Text("Original game art and effects\nCrashout - original UI, course graphics, bone illustrations, generated sound effects and procedural effects.", content, 25, Color.white);
        original.gameObject.AddComponent<UnityEngine.UI.LayoutElement>().preferredHeight = 100;
        var notice = Text("LIBERATION SANS - FONT LICENSE\n\n" + Resources.Load<TextAsset>("Credits/LiberationSans-OFL").text, content, 22, new Color(.8f, .81f, .82f));
        notice.gameObject.name = "Bundled font license";
        Canvas.ForceUpdateCanvases();
        UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(content);
        scroll.verticalNormalizedPosition = 1f;
    }

    static RectTransform Box(string name, Transform parent, Color color)
    {
        var image = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image)).GetComponent<UnityEngine.UI.Image>();
        image.transform.SetParent(parent, false); image.color = color;
        return image.rectTransform;
    }
    static TextMeshProUGUI Text(string value, Transform parent, float size, Color color)
    {
        var text = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        text.transform.SetParent(parent, false); text.text = value; text.fontSize = size; text.color = color;
        text.richText = false; text.raycastTarget = false; text.alignment = TextAlignmentOptions.TopLeft;
        return text;
    }
    static RectTransform Button(string label, Transform parent, UnityEngine.Events.UnityAction action)
    {
        var root = Box(label, parent, Amber);
        root.gameObject.AddComponent<UnityEngine.UI.Button>().onClick.AddListener(action);
        var text = Text(label, root, 26, new Color(.08f, .08f, .08f));
        Stretch(text.rectTransform); text.alignment = TextAlignmentOptions.Center; text.fontStyle = FontStyles.Bold;
        return root;
    }
    static void Stretch(RectTransform rect)
    { rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero; }
    static void AtTop(RectTransform rect, float x, float y, float width, float height)
    { rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1); rect.anchoredPosition = new Vector2(x, y); rect.sizeDelta = new Vector2(width, height); }
}
