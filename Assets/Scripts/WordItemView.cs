using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class WordItemView : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
    IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerClickHandler
{
    [SerializeField] RectTransform visual;
    [SerializeField] TextMeshProUGUI label;
    [SerializeField] Image background;
    [SerializeField] NarrativeFrameGraphic outline;
    [SerializeField] CanvasGroup opacity;
    [SerializeField] LayoutElement layout;

    NarrativeStageController stage;
    Color ink;
    bool hovered, lifted, dropTarget;
    float displacement, shake;
    Vector2 restingOffset;
    Coroutine motion;
    int visualState;

    public string WordId { get; private set; }
    public string LineGroup { get; private set; }
    public float LeadingSpace { get; private set; }
    public RectTransform Rect => (RectTransform)transform;
    internal bool IsBlank => visualState == 1;
    internal bool IsGhost => visualState == 2;
    internal bool IsMoved => visualState == 3;
    internal bool IsWord { get; private set; }

    internal void SetVisuals(RectTransform holder, TextMeshProUGUI text, Image fill,
        NarrativeFrameGraphic border, CanvasGroup group, LayoutElement size)
    {
        visual = holder;
        label = text;
        background = fill;
        outline = border;
        opacity = group;
        layout = size;
    }

    internal void Bind(NarrativeStageController owner, TMP_FontAsset font, string id, string lineGroup,
        string text, float spacing, int state, bool isWord)
    {
        stage = owner;
        WordId = id;
        LineGroup = lineGroup;
        LeadingSpace = spacing;
        visualState = state;
        IsWord = isWord;
        label.font = font;
        label.text = text;
        label.fontStyle = state == 3 ? FontStyles.Strikethrough : FontStyles.Normal;
        ink = state is 2 or 3 ? NarrativeUiFactory.MutedInk : NarrativeUiFactory.Ink;
        layout.preferredWidth = state == 1 ? 80 : Mathf.Ceil(label.GetPreferredValues(text).x) +
            (state == 2 ? 29 : 1);
        layout.preferredHeight = 32;
        label.rectTransform.offsetMin = new Vector2(state == 2 ? 18 : 0, 0);
        outline.ShowRestoreMark(state == 2);
        background.raycastTarget = isWord || state is 1 or 2;
        name = state == 1 ? "BlankSlot" : state == 2 ? "GhostSlot" : "WordItem";
        SetTarget(false);
        ShowLifted(false);
        label.color = ink;
    }

    internal void SetTarget(bool active)
    {
        dropTarget = active;
        outline.Configure(IsBlank || IsGhost ? new Color(.07f, .048f, .034f, .62f) : Color.clear,
            active ? NarrativeUiFactory.LiftEdge : IsBlank || IsGhost ? NarrativeUiFactory.Copper : Color.clear,
            IsBlank || IsGhost);
    }

    internal void SetDisplacement(float value) => displacement = value;
    internal void ShowLifted(bool value)
    {
        lifted = value;
        opacity.alpha = value ? .25f : 1;
    }
    internal void Bounce() => Animate(false);
    internal void Reject() => Animate(true);

    void Update()
    {
        if (!stage) return;
        float blend = 1 - Mathf.Exp(-21 * Time.unscaledDeltaTime);
        bool highlight = hovered && !stage.IsDragging && (IsGhost || (IsWord && !IsMoved));
        Vector2 offset = new(displacement, highlight ? 2 : 0);
        restingOffset = Vector2.Lerp(restingOffset, offset, blend);
        visual.anchoredPosition = restingOffset + Vector2.right * shake;
        Color textColor = lifted || dropTarget ? NarrativeUiFactory.LiftInk :
            highlight ? NarrativeUiFactory.HoverInk : ink;
        Color fill = dropTarget ? new Color32(38, 91, 83, 158) :
            highlight ? NarrativeUiFactory.HoverFill : Color.clear;
        label.color = Color.Lerp(label.color, textColor, blend);
        background.color = Color.Lerp(background.color, fill, blend);
    }

    void Animate(bool rejected)
    {
        if (motion != null) StopCoroutine(motion);
        motion = StartCoroutine(Response(rejected));
    }

    IEnumerator Response(bool rejected)
    {
        float duration = rejected ? .30f : .19f;
        for (float elapsed = 0; elapsed < duration; elapsed += Time.unscaledDeltaTime)
        {
            float t = elapsed / duration;
            if (rejected) shake = Mathf.Sin(t * Mathf.PI * 6) * 4 * (1 - t);
            else
            {
                float scale = t < .58f ? Mathf.Lerp(1.15f, .96f, t / .58f) :
                    Mathf.Lerp(.96f, 1, (t - .58f) / .42f);
                visual.localScale = Vector3.one * scale;
            }
            yield return null;
        }
        shake = 0;
        visual.localScale = Vector3.one;
        motion = null;
    }

    public void OnPointerEnter(PointerEventData eventData) => hovered = true;
    public void OnPointerExit(PointerEventData eventData) => hovered = false;

    public void OnBeginDrag(PointerEventData eventData)
    {
        if (stage && eventData.button == PointerEventData.InputButton.Left && IsWord && !IsGhost && !IsMoved)
            stage.BeginDrag(this, eventData);
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (stage) stage.Drag(this, eventData);
    }
    public void OnEndDrag(PointerEventData eventData)
    {
        if (stage) stage.Drop(this, eventData);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (!stage || eventData.button != PointerEventData.InputButton.Left) return;
        if (IsGhost) stage.RestoreWord(WordId);
        else if (IsWord) stage.InspectWord(WordId);
    }
}
