using System;
using System.Collections;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Serialization;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

public enum NarrativeAction { Swap, Insert, Delete, Restore }

public readonly struct NarrativeEdit
{
    public readonly NarrativeAction Action;
    public readonly string Source, Target;

    public NarrativeEdit(NarrativeAction action, string source, string target = null)
    {
        Action = action;
        Source = source;
        Target = target;
    }
}

public sealed class NarrativeStageController : MonoBehaviour
{
    static readonly Regex Tokens = new(@"\s+|[\p{L}\p{N}]+(?:['’\-][\p{L}\p{N}]+)*|[^\s]");
    const string Rejected = "The words do not fit there. The card returns to its place.";

    [SerializeField] RectTransform narrativeStageRect, flow, dragLayer;
    [SerializeField] NarrativeFrameGraphic stageFrame;
    [SerializeField] TextMeshProUGUI title, status, instruction, continueText;
    [SerializeField] Button undoButton, continueButton;
    [SerializeField] WordItemView wordPrefab;
    [SerializeField] RectTransform floatingWordCard;
    [SerializeField, FormerlySerializedAs("serif")] TMP_FontAsset narrativeFont;

    readonly List<WordItemView> words = new();
    readonly Stack<RewritePuzzle.Snapshot> undo = new();
    CastleRewrite game;
    TMP_FontAsset font;
    RectTransform card;
    TextMeshProUGUI cardLabel, notice;
    float noticeEnd;
    AudioSource audioSource;
    AudioClip tap;
    WordItemView source, target;
    Coroutine flight;
    float tilt, desiredTilt, lastFlowWidth = -1;
    Vector2 lastPointer;
    double pointerTime;
    bool outside, warned;

    public Func<NarrativeEdit, string> ValidateAction { get; set; }
    public bool IsDragging => source;
    bool IsRunning => game && game.IsRunning;
    public bool CoversPointer => IsRunning && (IsDragging || game.Ended ||
        RectTransformUtility.RectangleContainsScreenPoint(narrativeStageRect, GroundMover.Pointer));

    internal void SetLayout(RectTransform stage, RectTransform sentence, RectTransform overlay,
        NarrativeFrameGraphic frame, TextMeshProUGUI heading, TextMeshProUGUI feedback,
        TextMeshProUGUI help, Button undo, Button next, TextMeshProUGUI nextLabel)
    {
        narrativeStageRect = stage;
        flow = sentence;
        dragLayer = overlay;
        stageFrame = frame;
        title = heading;
        status = feedback;
        instruction = help;
        undoButton = undo;
        continueButton = next;
        continueText = nextLabel;
    }

    public void SetTemplates(WordItemView word, RectTransform floatingCard, TMP_FontAsset sourceFont)
    {
        wordPrefab = word;
        floatingWordCard = floatingCard;
        narrativeFont = sourceFont;
        foreach (var text in GetComponentsInChildren<TextMeshProUGUI>(true)) text.font = sourceFont;
    }

    internal void Initialize(CastleRewrite owner)
    {
        game = owner;
        EnsureEventSystem();
        font = narrativeFont ? narrativeFont : TMP_Settings.GetFontAsset();
        foreach (var text in GetComponentsInChildren<TextMeshProUGUI>(true)) text.font = font;
        card = floatingWordCard ? Instantiate(floatingWordCard, dragLayer, false) : NarrativeUiFactory.CreateCard(dragLayer);
        cardLabel = card.GetComponentInChildren<TextMeshProUGUI>();
        cardLabel.font = font;
        cardLabel.color = NarrativeUiFactory.LiftInk;
        card.gameObject.SetActive(false);
        notice = NarrativeUiFactory.CreateTopNotice((RectTransform)transform);
        notice.font = font;

        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        tap = CreateTap();
        undoButton.onClick.AddListener(() => Undo());
        continueButton.onClick.AddListener(game.Continue);
        Show(true);
    }

    static void EnsureEventSystem()
    {
        if (EventSystem.current) return;
        var events = new GameObject("Narrative EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM
        var input = events.AddComponent<InputSystemUIInputModule>();
        if (input.actionsAsset == null) input.AssignDefaultActions();
#else
        events.AddComponent<StandaloneInputModule>();
#endif
    }

    void OnDestroy()
    {
        if (tap) Destroy(tap);
    }

    internal void Show(bool resetHistory)
    {
        if (flight != null) StopCoroutine(flight);
        flight = null;
        ResetDrag();
        HideNotice();
        if (resetHistory) undo.Clear();
        foreach (var word in words)
        {
            word.gameObject.SetActive(false);
            Destroy(word.gameObject);
        }
        words.Clear();

        bool ended = game.Ended;
        narrativeStageRect.anchorMin = new Vector2(0, ended ? .5f : 0);
        narrativeStageRect.anchorMax = new Vector2(1, ended ? .5f : 0);
        narrativeStageRect.pivot = new Vector2(.5f, ended ? .5f : 0);
        narrativeStageRect.anchoredPosition = new Vector2(0, ended ? 0 : 14);
        title.text = game.Title;
        status.text = game.Ending ? "" : game.Feedback;
        instruction.text = game.Ending ? "" : game.Instruction;
        undoButton.gameObject.SetActive(!game.Ending && game.Puzzle != null);
        undoButton.interactable = undo.Count > 0;
        continueButton.gameObject.SetActive(game.CanContinue || ended);
        continueText.text = ended ? "Play again" : "Continue";

        float spacing = 0;
        if (game.Puzzle == null || game.Ending)
        {
            AddText(game.Narration, null, null, 0, ref spacing);
        }
        else
        {
            var puzzle = game.Puzzle;
            foreach (var part in puzzle.Parts)
            {
                if (part.Id == null)
                {
                    AddText(part.Text, null, null, 0, ref spacing);
                    continue;
                }

                string occupant = puzzle.Occupant(part);
                if (part.Action == WordAction.Slot && occupant == null)
                {
                    AddItem("", part.Id, null, spacing, 1, false);
                    spacing = 0;
                }
                else if (puzzle.Removed(part.Id))
                {
                    AddItem(part.Text, part.Id, null, spacing, 2, false);
                    spacing = 0;
                }
                else
                {
                    bool moved = part.Action == WordAction.Move && puzzle.InSlot(part.Id);
                    AddText(puzzle.Visible(part), part.Id, part.Id, moved ? 3 : 0, ref spacing);
                }
            }
        }
        FitPassage();
    }

    void LateUpdate()
    {
        if (IsRunning && !Mathf.Approximately(flow.rect.width, lastFlowWidth)) FitPassage();
    }

    void FitPassage()
    {
        lastFlowWidth = flow.rect.width;
        LayoutRebuilder.ForceRebuildLayoutImmediate(flow);
        var size = narrativeStageRect.sizeDelta;
        size.y = Mathf.Max(253, LayoutUtility.GetPreferredHeight(flow) + 122);
        narrativeStageRect.sizeDelta = size;
    }

    void OnApplicationFocus(bool focused)
    {
        if (focused || !IsRunning || !IsDragging) return;
        if (flight != null) StopCoroutine(flight);
        flight = null;
        ResetDrag();
    }

    void AddText(string prose, string id, string group, int state, ref float spacing)
    {
        foreach (Match token in Tokens.Matches(prose))
        {
            if (char.IsWhiteSpace(token.Value[0]))
            {
                spacing = 9;
                continue;
            }

            AddItem(token.Value, id, group, spacing, state, char.IsLetterOrDigit(token.Value[0]));
            spacing = 0;
        }
    }

    void AddItem(string text, string id, string group, float spacing, int state, bool word)
    {
        var item = wordPrefab ? Instantiate(wordPrefab, flow, false) : NarrativeUiFactory.CreateWord(flow);
        item.Bind(this, font, id, group, text, spacing, state, word);
        words.Add(item);
    }

    internal void BeginDrag(WordItemView item, PointerEventData pointer)
    {
        if (!IsRunning || IsDragging || game.Ending) return;
        var puzzle = game.Puzzle;
        if (puzzle == null ? !game.CanPracticeDragging : puzzle.Solved) return;
        source = item;
        HideNotice();
        status.text = game.Feedback;
        foreach (var word in words)
            if (SameSource(word, item)) word.ShowLifted(true);

        var part = puzzle?.Find(item.WordId);
        cardLabel.text = part == null ? GetText(item) : puzzle.Visible(part);
        card.sizeDelta = new Vector2(Mathf.Max(82, cardLabel.GetPreferredValues(cardLabel.text).x + 30), 51);
        card.localScale = Vector3.one * 1.15f;
        card.localRotation = Quaternion.identity;
        tilt = desiredTilt = 0;
        lastPointer = pointer.position;
        pointerTime = Time.unscaledTimeAsDouble;
        card.gameObject.SetActive(true);
        Drag(item, pointer);
    }

    static string GetText(WordItemView item) => item.GetComponentInChildren<TextMeshProUGUI>().text;

    static bool SameSource(WordItemView item, WordItemView origin) =>
        item == origin || (origin.WordId != null && item.WordId == origin.WordId);

    internal void Drag(WordItemView item, PointerEventData pointer)
    {
        if (!IsRunning || source != item || flight != null) return;
        Vector2 position = InDragLayer(pointer.position);
        card.anchoredPosition = position + new Vector2(0, 16);
        double time = Time.unscaledTimeAsDouble;
        float deltaTime = (float)(time - pointerTime);
        if (deltaTime > 0)
        {
            desiredTilt = Mathf.Clamp(-(pointer.position.x - lastPointer.x) / deltaTime * .016f, -18, 18);
            lastPointer = pointer.position;
            pointerTime = time;
        }

        if (game.CanPracticeDragging) return;

        outside = !RectTransformUtility.RectangleContainsScreenPoint(narrativeStageRect, pointer.position);
        if (outside != warned) SetWarning(outside);
        var hit = pointer.pointerCurrentRaycast.gameObject;
        var candidate = hit ? hit.GetComponentInParent<WordItemView>() : null;
        if (outside || (candidate && (SameSource(candidate, source) ||
            !(candidate.IsWord || candidate.IsBlank) || candidate.IsGhost))) candidate = null;
        SetTarget(candidate);
    }

    void Update()
    {
        if (!IsRunning) return;
        if (notice && notice.transform.parent.gameObject.activeSelf && Time.unscaledTime >= noticeEnd)
            HideNotice();
        if (!IsDragging || flight != null) return;
        if (Time.unscaledTimeAsDouble - pointerTime > .07) desiredTilt = 0;
        tilt = Mathf.Lerp(tilt, desiredTilt, 1 - Mathf.Exp(-15 * Time.unscaledDeltaTime));
        card.localRotation = Quaternion.Euler(0, 0, tilt);
    }

    void SetTarget(WordItemView next)
    {
        if (target == next) return;
        if (target)
        {
            target.SetTarget(false);
            Nudge(target, 0);
        }
        target = next;
        if (!target) return;
        target.SetTarget(true);
        Nudge(target, 8);
    }

    static void Nudge(WordItemView item, float amount)
    {
        int index = item.transform.GetSiblingIndex();
        Transform parent = item.transform.parent;
        if (index > 0 && parent.GetChild(index - 1).TryGetComponent<WordItemView>(out var previous))
            previous.SetDisplacement(-amount);
        if (index + 1 < parent.childCount && parent.GetChild(index + 1).TryGetComponent<WordItemView>(out var next))
            next.SetDisplacement(amount);
    }

    void SetWarning(bool danger)
    {
        warned = danger;
        stageFrame.Configure(Color.clear, danger ? NarrativeUiFactory.Danger : NarrativeUiFactory.Copper,
            edgeWidth: danger ? 3 : 2);
    }

    internal void Drop(WordItemView item, PointerEventData pointer)
    {
        if (!IsRunning || source != item || flight != null) return;
        Drag(item, pointer);
        card.localRotation = Quaternion.identity;
        var part = game.Puzzle?.Find(item.WordId);
        var action = outside ? NarrativeAction.Delete :
            target && (target.IsBlank || part?.Action is WordAction.Move or WordAction.Slot)
                ? NarrativeAction.Insert : NarrativeAction.Swap;
        var edit = new NarrativeEdit(action, item.WordId, target ? target.WordId : null);
        string error = Validate(edit);
        flight = StartCoroutine(Resolve(edit, error));
    }

    string Validate(NarrativeEdit edit)
    {
        var puzzle = game.Puzzle;
        var from = puzzle?.Find(edit.Source);
        var to = puzzle?.Find(edit.Target);
        if (from == null) return Rejected;
        if (puzzle.Locked(from.Id)) return "The word trembles, but does not yield.";

        bool allowed = edit.Action switch
        {
            NarrativeAction.Swap => !puzzle.Solved && from.Action == WordAction.Swap &&
                to?.Action == WordAction.Swap && from != to,
            NarrativeAction.Insert => !puzzle.Solved && to != null && puzzle.CanInsert(from, to),
            NarrativeAction.Delete => !puzzle.Solved && from.Action == WordAction.Delete && !puzzle.Removed(from.Id),
            NarrativeAction.Restore => from.Action == WordAction.Delete && puzzle.Removed(from.Id),
            _ => false
        };
        return allowed ? ValidateAction?.Invoke(edit) : Rejected;
    }

    IEnumerator Resolve(NarrativeEdit edit, string error)
    {
        var origin = source;
        var destination = target;
        SetTarget(null);
        SetWarning(false);

        Vector2 start = card.anchoredPosition;
        bool practice = game.CanPracticeDragging;
        bool accepted = !practice && error == null;
        Vector2 end = accepted && destination ? At(destination) : At(origin);
        float duration = accepted ? (destination ? .14f : .10f) : .25f;

        for (float elapsed = 0; elapsed < duration; elapsed += Time.unscaledDeltaTime)
        {
            float t = Mathf.SmoothStep(0, 1, elapsed / duration);
            if (accepted && edit.Action == NarrativeAction.Delete)
                card.localScale = Vector3.one * Mathf.Lerp(1.15f, .8f, t);
            else
                card.anchoredPosition = Vector2.Lerp(start, end, t);
            yield return null;
        }

        flight = null;
        ResetDrag();
        if (practice) yield break;
        if (!accepted)
        {
            ShowNotice(error);
            origin.Reject();
            yield break;
        }

        Commit(edit);
    }

    void ShowNotice(string message)
    {
        notice.text = message;
        noticeEnd = Time.unscaledTime + 3.4f;
        notice.transform.parent.gameObject.SetActive(true);
    }

    void HideNotice() => notice.transform.parent.gameObject.SetActive(false);

    void ResetDrag()
    {
        SetTarget(null);
        if (source)
            foreach (var word in words)
                if (SameSource(word, source)) word.ShowLifted(false);
        source = null;
        if (card) card.gameObject.SetActive(false);
        if (warned) SetWarning(false);
    }

    internal void RestoreWord(string id)
    {
        if (!IsRunning || IsDragging) return;
        var edit = new NarrativeEdit(NarrativeAction.Restore, id);
        string error = Validate(edit);
        if (error == null) Commit(edit);
        else ShowNotice(error);
    }

    internal void InspectWord(string id)
    {
        if (IsRunning && id == "wren-never" && game.Puzzle?.Locked(id) == true)
        {
            ShowNotice("The word trembles, but does not yield.");
            words.Find(item => item.WordId == id)?.Reject();
        }
    }

    void Commit(NarrativeEdit edit)
    {
        var puzzle = game.Puzzle;
        undo.Push(puzzle.Capture());
        switch (edit.Action)
        {
            case NarrativeAction.Swap: puzzle.Swap(edit.Source, edit.Target); break;
            case NarrativeAction.Insert: puzzle.Move(edit.Source, edit.Target); break;
            case NarrativeAction.Delete:
            case NarrativeAction.Restore: puzzle.Toggle(edit.Source); break;
        }

        audioSource.PlayOneShot(tap);
        game.ApplyEdit(edit.Target ?? edit.Source);
        Show(false);
        string id = edit.Target ?? edit.Source;
        foreach (var item in words)
            if (item.WordId == id) item.Bounce();
    }

    public bool Undo()
    {
        if (!IsRunning || IsDragging || game.Ending || undo.Count == 0) return false;
        game.Puzzle.Restore(undo.Pop());
        game.ApplyEdit("");
        Show(false);
        if (string.IsNullOrEmpty(status.text)) status.text = "The last edit returns to the page.";
        return true;
    }

    Vector2 InDragLayer(Vector2 point)
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle(dragLayer, point, null, out var local);
        return local;
    }

    Vector2 At(WordItemView item) =>
        InDragLayer(RectTransformUtility.WorldToScreenPoint(null, item.Rect.TransformPoint(item.Rect.rect.center)));

    static AudioClip CreateTap()
    {
        const int rate = 22050;
        float[] samples = new float[2310];
        uint random = 0x9E3779B9;
        for (int i = 0; i < samples.Length; i++)
        {
            random = 1664525 * random + 1013904223;
            float t = (float)i / rate;
            float noise = ((random >> 16) / 32768f - 1);
            samples[i] = noise * .26f * Mathf.Exp(-185 * t) +
                Mathf.Sin(2 * Mathf.PI * 770 * t) * .19f * Mathf.Exp(-64 * t);
        }
        var result = AudioClip.Create("Word card landing", samples.Length, 1, rate, false);
        result.SetData(samples, 0);
        return result;
    }
}
