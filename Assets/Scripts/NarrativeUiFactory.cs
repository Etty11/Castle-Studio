using TMPro;
using UnityEngine;
using UnityEngine.UI;

public static class NarrativeUiFactory
{
    internal static readonly Color Ink = new Color32(237, 227, 207, 255);
    internal static readonly Color MutedInk = new Color32(173, 151, 124, 255);
    internal static readonly Color Copper = new Color32(74, 59, 44, 255);
    internal static readonly Color Gold = new Color32(212, 155, 66, 255);
    internal static readonly Color HoverInk = new Color32(255, 205, 112, 255);
    internal static readonly Color HoverFill = new Color32(178, 113, 39, 67);
    internal static readonly Color LiftInk = new Color32(172, 245, 230, 255);
    internal static readonly Color LiftEdge = new Color32(102, 202, 183, 255);
    internal static readonly Color LiftSurface = new Color32(23, 50, 48, 255);
    internal static readonly Color Danger = new Color32(184, 51, 42, 255);

    public static NarrativeStageController CreateStage()
    {
        var root = Rect("NarrativeCanvas", null);
        var canvas = root.gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 40;
        var scaler = root.gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280, 720);
        scaler.matchWidthOrHeight = .5f;
        root.gameObject.AddComponent<GraphicRaycaster>();

        var stage = Rect("NarrativeStageRect", root);
        stage.anchorMin = Vector2.zero;
        stage.anchorMax = Vector2.right;
        stage.pivot = new Vector2(.5f, 0);
        stage.anchoredPosition = new Vector2(0, 14);
        stage.sizeDelta = new Vector2(-48, 253);
        var parchment = stage.gameObject.AddComponent<Image>();
        parchment.color = new Color32(31, 26, 22, 255);
        var grain = Frame("Parchment grain", stage);
        grain.Configure(Color.clear, Color.clear, drawGrain: true);
        var frame = Frame("Copper frame", stage);
        frame.Configure(Color.clear, Copper, edgeWidth: 2);
        var inner = Rect("Inner rule", stage);
        FillParent(inner, 6);
        inner.gameObject.AddComponent<NarrativeFrameGraphic>().Configure(Color.clear,
            new Color32(76, 57, 34, 165));

        var title = Text("Passage title", stage, 26, Ink);
        title.fontStyle = FontStyles.Bold;
        Top(title.rectTransform, 24, 0, 15, 42);
        title.rectTransform.anchorMax = new Vector2(.39f, 1);
        var status = Text("Status", stage, 16, new Color32(214, 178, 126, 255));
        status.alignment = TextAlignmentOptions.MidlineRight;
        status.textWrappingMode = TextWrappingModes.Normal;
        Top(status.rectTransform, 12, 24, 12, 47);
        status.rectTransform.anchorMin = new Vector2(.36f, 1);

        var rule = Rect("Header divider", stage);
        Top(rule, 24, 24, 58, 1);
        var ruleImage = rule.gameObject.AddComponent<Image>();
        ruleImage.color = Copper;
        ruleImage.raycastTarget = false;

        var flow = Rect("SentenceFlow", stage);
        Top(flow, 24, 24, 72, 131);
        flow.gameObject.AddComponent<FlowLayoutGroup>();

        var instruction = Text("Instruction", stage, 16, MutedInk);
        instruction.alignment = TextAlignmentOptions.MidlineLeft;
        Bottom(instruction.rectTransform, 24, 250, 12, 34);

        var undo = RightButton("Undo", stage, 131, 79, "Undo", out _);
        var next = RightButton("Continue", stage, 24, 100, "Continue", out var nextLabel);

        var dragLayer = Rect("DragLayer", root);
        FillParent(dragLayer);
        var overlay = dragLayer.gameObject.AddComponent<Canvas>();
        overlay.overrideSorting = true;
        overlay.sortingOrder = 80;
        var interaction = dragLayer.gameObject.AddComponent<CanvasGroup>();
        interaction.blocksRaycasts = false;
        interaction.interactable = false;

        var controller = root.gameObject.AddComponent<NarrativeStageController>();
        controller.SetLayout(stage, flow, dragLayer, frame, title, status, instruction, undo, next, nextLabel);
        return controller;
    }

    internal static TextMeshProUGUI CreateTopNotice(RectTransform canvas)
    {
        var notice = Rect("NarrativeNotice", canvas);
        notice.anchorMin = new Vector2(.16f, 1);
        notice.anchorMax = new Vector2(.84f, 1);
        notice.offsetMin = new Vector2(0, -88);
        notice.offsetMax = new Vector2(0, -24);
        Frame("Notice frame", notice).Configure(new Color32(27, 21, 17, 246),
            new Color32(126, 87, 47, 255), edgeWidth: 1);

        var text = Text("Message", notice, 20, Ink);
        text.alignment = TextAlignmentOptions.Midline;
        text.textWrappingMode = TextWrappingModes.Normal;
        text.overflowMode = TextOverflowModes.Ellipsis;
        FillParent(text.rectTransform, 12);
        notice.gameObject.SetActive(false);
        return text;
    }

    public static WordItemView CreateWord(RectTransform parent = null)
    {
        var root = Rect("WordItem", parent);
        var background = root.gameObject.AddComponent<Image>();
        background.color = Color.clear;
        var layout = root.gameObject.AddComponent<LayoutElement>();
        var visual = Rect("Visual", root);
        FillParent(visual);
        var opacity = visual.gameObject.AddComponent<CanvasGroup>();
        opacity.blocksRaycasts = false;
        var outline = Frame("Slot outline", visual);
        outline.Configure(Color.clear, Color.clear);
        var label = Text("Text", visual, 22, Ink);
        label.alignment = TextAlignmentOptions.Center;
        FillParent(label.rectTransform);

        var view = root.gameObject.AddComponent<WordItemView>();
        view.SetVisuals(visual, label, background, outline, opacity, layout);
        return view;
    }

    public static RectTransform CreateCard(RectTransform parent = null)
    {
        var root = Rect("FloatingWordCard", parent);
        root.sizeDelta = new Vector2(100, 51);
        var shadow = Frame("Shadow", root);
        shadow.rectTransform.anchoredPosition = new Vector2(3, -5);
        shadow.Configure(new Color(0, 0, 0, .54f), Color.clear);
        var border = Frame("Gilt wood", root);
        border.Configure(LiftSurface, LiftEdge, drawGrain: true, edgeWidth: 2);
        var inset = Rect("Inner border", root);
        FillParent(inset, 5);
        inset.gameObject.AddComponent<NarrativeFrameGraphic>().Configure(Color.clear,
            new Color32(90, 163, 148, 180));
        var text = Text("Inscription", root, 24, LiftInk);
        FillParent(text.rectTransform, 6);
        text.alignment = TextAlignmentOptions.Midline;
        var interaction = root.gameObject.AddComponent<CanvasGroup>();
        interaction.blocksRaycasts = false;
        interaction.interactable = false;
        return root;
    }

    static Button RightButton(string name, RectTransform parent, float right, float width,
        string content, out TextMeshProUGUI label)
    {
        var rect = Rect(name, parent);
        rect.anchorMin = rect.anchorMax = Vector2.right;
        rect.pivot = new Vector2(1, 0);
        rect.anchoredPosition = new Vector2(-right, 12);
        rect.sizeDelta = new Vector2(width, 34);
        var image = rect.gameObject.AddComponent<Image>();
        image.color = Color.white;
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        var colors = button.colors;
        colors.normalColor = new Color32(53, 40, 29, 255);
        colors.highlightedColor = new Color32(82, 59, 37, 255);
        colors.pressedColor = new Color32(103, 70, 42, 255);
        colors.selectedColor = colors.highlightedColor;
        colors.disabledColor = new Color32(36, 30, 25, 255);
        button.colors = colors;
        Frame("Border", rect).Configure(Color.clear, Copper);
        label = Text("Label", rect, 14, Ink);
        label.text = content;
        label.alignment = TextAlignmentOptions.Midline;
        FillParent(label.rectTransform);
        return button;
    }

    static NarrativeFrameGraphic Frame(string name, RectTransform parent)
    {
        var rect = Rect(name, parent);
        FillParent(rect);
        return rect.gameObject.AddComponent<NarrativeFrameGraphic>();
    }

    static TextMeshProUGUI Text(string name, RectTransform parent, float size, Color ink)
    {
        var label = Rect(name, parent).gameObject.AddComponent<TextMeshProUGUI>();
        label.fontSize = size;
        label.color = ink;
        label.alignment = TextAlignmentOptions.MidlineLeft;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.raycastTarget = false;
        return label;
    }

    static RectTransform Rect(string name, Transform parent)
    {
        var child = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        child.SetParent(parent, false);
        return child;
    }

    static void FillParent(RectTransform rect, float inset = 0)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.one * inset;
        rect.offsetMax = -Vector2.one * inset;
    }

    static void Top(RectTransform rect, float left, float right, float top, float height)
    {
        rect.anchorMin = Vector2.up;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(left, -top - height);
        rect.offsetMax = new Vector2(-right, -top);
    }

    static void Bottom(RectTransform rect, float left, float right, float bottom, float height)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.right;
        rect.offsetMin = new Vector2(left, bottom);
        rect.offsetMax = new Vector2(-right, bottom + height);
    }
}
