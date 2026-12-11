using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Small helpers that build good-looking UI from code (rounded panels, buttons, text, inputs, lists),
/// plus the shared color palette.
/// </summary>
public static class UIFactory
{
    // Colors come from the selected UI style template (see UIStyle)
    static UIStyle S => UIStyle.Current;
    public static Color PanelBg => S.panelBg;
    public static Color PanelSoft => S.panelSoft;
    public static Color Card => S.card;
    public static Color CardLight => S.cardLight;
    public static Color Selected => S.selected;
    public static Color Accent => S.accent;
    public static Color Teal => S.secondary;
    public static Color TealDark => S.secondaryDark;
    public static Color Gold => S.gold;
    public static Color TextMain => S.text;
    public static Color TextMuted => S.textMuted;
    public static Color TextDark => S.onAccent;
    public static Color Danger => S.danger;
    public static Color DangerDark => S.dangerDark;
    public static Color Success => S.success;
    public static Color Dim => S.dim;

    static Sprite rounded, circle;

    public static Sprite Rounded => rounded != null ? rounded : (rounded = Resources.Load<Sprite>("UI/Rounded"));
    public static Sprite Circle => circle != null ? circle : (circle = Resources.Load<Sprite>("UI/Circle"));

    // ---------- Canvas ----------

    public static RectTransform CreateCanvas(Transform parent, string name, int sortingOrder)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        go.transform.SetParent(parent, false);
        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;
        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        return (RectTransform)go.transform;
    }

    public static void EnsureEventSystem()
    {
        if (Object.FindAnyObjectByType<EventSystem>() != null) return;
        new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
    }

    // ---------- Layout helpers ----------

    public static RectTransform MakeRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = 5;
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        return rt;
    }

    public static RectTransform Place(this RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
    {
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = pivot;
        rt.anchoredPosition = position;
        rt.sizeDelta = size;
        return rt;
    }

    public static RectTransform Stretch(this RectTransform rt, float left = 0f, float right = 0f, float top = 0f, float bottom = 0f)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = new Vector2(left, bottom);
        rt.offsetMax = new Vector2(-right, -top);
        return rt;
    }

    public static LayoutElement Layout(Component c, float height, float flexibleWidth = -1f, float width = -1f)
    {
        var le = c.gameObject.GetComponent<LayoutElement>();
        if (le == null) le = c.gameObject.AddComponent<LayoutElement>();
        le.preferredHeight = height;
        le.minHeight = height;
        if (flexibleWidth >= 0f) le.flexibleWidth = flexibleWidth;
        if (width >= 0f)
        {
            le.preferredWidth = width;
            le.minWidth = width;
        }
        return le;
    }

    public static RectTransform Row(Transform parent, float height, float spacing = 14f, bool expand = true)
    {
        RectTransform row = MakeRect("Row", parent);
        var h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.spacing = spacing;
        h.childControlWidth = true;
        h.childControlHeight = true;
        h.childForceExpandWidth = expand;
        h.childForceExpandHeight = true;
        h.childAlignment = TextAnchor.MiddleCenter;
        Layout(row, height);
        return row;
    }

    public static VerticalLayoutGroup Column(GameObject go, float spacing)
    {
        var v = go.AddComponent<VerticalLayoutGroup>();
        v.spacing = spacing;
        v.childControlWidth = true;
        v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;
        v.childAlignment = TextAnchor.UpperCenter;
        return v;
    }

    // ---------- Elements ----------

    public static Image MakeImage(Transform parent, string name, Color color, Sprite sprite = null, float cornerScale = 1f)
    {
        RectTransform rt = MakeRect(name, parent);
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        if (sprite != null && sprite.border != Vector4.zero)
        {
            img.type = UnityEngine.UI.Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = cornerScale;
        }
        return img;
    }

    public static Image Panel(Transform parent, string name, Color color, float cornerScale = 1f)
    {
        return MakeImage(parent, name, color, Rounded, cornerScale);
    }

    public static TextMeshProUGUI MakeText(Transform parent, string name, string text, float size, Color color,
        TextAlignmentOptions align = TextAlignmentOptions.Left, FontStyles style = FontStyles.Normal)
    {
        RectTransform rt = MakeRect(name, parent);
        var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        t.text = text;
        t.fontSize = size;
        t.color = color;
        t.alignment = align;
        t.fontStyle = style;
        t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.Normal;
        t.overflowMode = TextOverflowModes.Ellipsis;
        return t;
    }

    public static Button MakeButton(Transform parent, string name, string label, Color background, Color textColor,
        UnityAction onClick, float fontSize = 26f)
    {
        Image img = Panel(parent, name, background);
        var button = img.gameObject.AddComponent<Button>();
        ColorBlock colors = button.colors;
        colors.normalColor = new Color(0.92f, 0.92f, 0.92f);
        colors.highlightedColor = Color.white;
        colors.selectedColor = new Color(0.92f, 0.92f, 0.92f);
        colors.pressedColor = new Color(0.75f, 0.75f, 0.75f);
        colors.disabledColor = new Color(0.55f, 0.55f, 0.6f, 0.55f);
        colors.fadeDuration = 0.08f;
        button.colors = colors;
        button.onClick.AddListener(() =>
        {
            SoundFX.Click();
            onClick?.Invoke();
        });

        TextMeshProUGUI t = MakeText(img.transform, "Label", label, fontSize, textColor, TextAlignmentOptions.Center, FontStyles.Bold);
        t.rectTransform.Stretch(8f, 8f, 0f, 0f);
        t.textWrappingMode = TextWrappingModes.NoWrap;
        return button;
    }

    public static TMP_InputField MakeInput(Transform parent, string placeholder, float fontSize = 26f)
    {
        RectTransform rt = MakeRect("Input", parent);
        rt.gameObject.SetActive(false);
        var bg = rt.gameObject.AddComponent<Image>();
        bg.sprite = Rounded;
        bg.type = UnityEngine.UI.Image.Type.Sliced;
        bg.color = Card;

        RectTransform area = MakeRect("Text Area", rt).Stretch(20f, 20f, 6f, 6f);
        area.gameObject.AddComponent<RectMask2D>();

        TextMeshProUGUI ph = MakeText(area, "Placeholder", placeholder, fontSize, TextMuted, TextAlignmentOptions.MidlineLeft, FontStyles.Italic);
        ph.rectTransform.Stretch();
        ph.textWrappingMode = TextWrappingModes.NoWrap;

        TextMeshProUGUI txt = MakeText(area, "Text", "", fontSize, TextMain, TextAlignmentOptions.MidlineLeft);
        txt.rectTransform.Stretch();
        txt.textWrappingMode = TextWrappingModes.NoWrap;
        txt.overflowMode = TextOverflowModes.Overflow;

        var field = rt.gameObject.AddComponent<TMP_InputField>();
        field.textViewport = area;
        field.textComponent = txt;
        field.placeholder = ph;
        field.targetGraphic = bg;
        field.characterLimit = 80;
        field.customCaretColor = true;
        field.caretColor = Accent;
        field.caretWidth = 3;
        field.selectionColor = new Color(1f, 0.6f, 0.26f, 0.35f);
        field.lineType = TMP_InputField.LineType.SingleLine;
        rt.gameObject.SetActive(true);
        return field;
    }

    /// <summary>Scroll area; returns the content transform that items go into.</summary>
    public static RectTransform ScrollArea(Transform parent, bool grid, Vector2 cellSize, int columns)
    {
        Image viewport = MakeImage(parent, "Viewport", new Color(0f, 0f, 0f, 0f));
        viewport.rectTransform.Stretch();
        viewport.gameObject.AddComponent<RectMask2D>();

        RectTransform content = MakeRect("Content", viewport.transform);
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.anchoredPosition = Vector2.zero;
        content.sizeDelta = Vector2.zero;

        if (grid)
        {
            var g = content.gameObject.AddComponent<GridLayoutGroup>();
            g.cellSize = cellSize;
            g.spacing = new Vector2(18f, 18f);
            g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            g.constraintCount = columns;
            g.childAlignment = TextAnchor.UpperCenter;
        }
        else
        {
            VerticalLayoutGroup v = Column(content.gameObject, 10f);
            v.padding = new RectOffset(2, 2, 2, 2);
        }
        var fitter = content.gameObject.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        var scroll = viewport.gameObject.AddComponent<ScrollRect>();
        scroll.content = content;
        scroll.viewport = viewport.rectTransform;
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 40f;
        return content;
    }

    public static Slider MakeSlider(Transform parent, float min, float max, float value, UnityAction<float> onChange)
    {
        RectTransform rt = MakeRect("Slider", parent);
        Image track = Panel(rt, "Track", CardLight, 3f);
        track.rectTransform.anchorMin = new Vector2(0f, 0.5f);
        track.rectTransform.anchorMax = new Vector2(1f, 0.5f);
        track.rectTransform.sizeDelta = new Vector2(0f, 12f);

        RectTransform fillArea = MakeRect("Fill Area", rt);
        fillArea.anchorMin = new Vector2(0f, 0.5f);
        fillArea.anchorMax = new Vector2(1f, 0.5f);
        fillArea.sizeDelta = new Vector2(0f, 12f);
        Image fill = Panel(fillArea, "Fill", Accent, 3f);
        fill.rectTransform.sizeDelta = Vector2.zero;

        RectTransform handleArea = MakeRect("Handle Area", rt);
        handleArea.anchorMin = new Vector2(0f, 0.5f);
        handleArea.anchorMax = new Vector2(1f, 0.5f);
        handleArea.sizeDelta = new Vector2(-28f, 30f);
        Image handle = MakeImage(handleArea, "Handle", TextMain, Circle);
        handle.rectTransform.sizeDelta = new Vector2(30f, 0f);

        var slider = rt.gameObject.AddComponent<Slider>();
        slider.fillRect = fill.rectTransform;
        slider.handleRect = handle.rectTransform;
        slider.targetGraphic = handle;
        slider.direction = Slider.Direction.LeftToRight;
        slider.minValue = min;
        slider.maxValue = max;
        slider.value = value;
        slider.onValueChanged.AddListener(onChange);
        return slider;
    }

    /// <summary>A small gold coin icon.</summary>
    public static RectTransform Coin(Transform parent, float size)
    {
        Image outer = MakeImage(parent, "Coin", Gold, Circle);
        Image inner = MakeImage(outer.transform, "Inner", new Color(0.95f, 0.66f, 0.15f), Circle);
        inner.rectTransform.Stretch(size * 0.2f, size * 0.2f, size * 0.2f, size * 0.2f);
        outer.raycastTarget = false;
        inner.raycastTarget = false;
        RectTransform rt = outer.rectTransform;
        rt.sizeDelta = new Vector2(size, size);
        return rt;
    }

    public static void ClearChildren(Transform t)
    {
        for (int i = t.childCount - 1; i >= 0; i--) Object.Destroy(t.GetChild(i).gameObject);
    }
}
