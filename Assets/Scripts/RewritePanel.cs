using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

internal sealed class RewritePanel
{
    const float Width = 1000, Height = 214, Margin = 29;
    const float FlightTime = .22f, GapReserve = 60f, CardPadding = 12f;
    static readonly Color Ink = new(.94f, .90f, .81f);
    static readonly Color Muted = new(.69f, .68f, .64f);
    static readonly Color Red = new(1f, .49f, .44f);
    static readonly Color Gold = new(.87f, .73f, .45f);
    static readonly Regex TextWords = new(@"\s+|\S+");
    readonly List<(Rect rect, RewritePuzzle.Part part)> targets = new();
    readonly Dictionary<RewritePuzzle.Part, float> gapWidths = new();
    readonly CastleRewrite game;

    GUIStyle body, inline, label, title, cardText;
    RewritePuzzle.Part pressed, lifted, insertion, landing;
    bool settling;
    Vector2 grabOffset, flightStart;
    float lift, flightStarted;
    string liftedWord;
    string selected, shaking;
    Vector2 pressPoint;
    float shakeUntil;
    Rect button;

    public RewritePanel(CastleRewrite game) => this.game = game;
    static float Scale => Mathf.Min(Screen.width / Width, Screen.height / 490f, 1.65f);
    static Rect Area => new((Screen.width - Width * Scale) / 2, Screen.height - Height * Scale - 10 * Scale,
        Width * Scale, Height * Scale);
    static Vector2 ScreenPointer => new(GroundMover.Pointer.x, Screen.height - GroundMover.Pointer.y);
    Vector2 Window => game.Ended
        ? new Vector2((Screen.width - Width * Scale) / 2, (Screen.height - Height * Scale) / 2)
        : Area.position;
    Vector2 Pointer => (ScreenPointer - Window) / Scale;
    public bool CoversPointer => game.Ended || Area.Contains(ScreenPointer) || pressed != null || settling;

    public void Reset()
    {
        selected = shaking = null;
        pressed = null;
        ResetCard();
        gapWidths.Clear();
        targets.Clear();
        button = default;
    }

    RewritePuzzle.Part Hit(Vector2 point)
    {
        foreach (var target in targets)
            if (target.rect.Contains(point)) return target.part;
        return null;
    }

    Rect Bounds(RewritePuzzle.Part part)
    {
        foreach (var target in targets)
            if (target.part == part) return target.rect;
        return default;
    }

    RewritePuzzle.Part PickInsertion(Vector2 pointer)
    {
        var puzzle = game.Puzzle;
        var exact = Hit(pointer);
        if (exact != null && puzzle.CanInsert(lifted, exact)) return exact;

        RewritePuzzle.Part closest = null;
        float distance = float.PositiveInfinity;
        foreach (var (rect, part) in targets)
        {
            if (!puzzle.CanInsert(lifted, part)) continue;
            var reach = Rect.MinMaxRect(rect.xMin - 12, rect.yMin - 5, rect.xMax + 12, rect.yMax + 5);
            if (!reach.Contains(pointer)) continue;
            float offset = (rect.center - pointer).sqrMagnitude;
            if (offset >= distance) continue;
            (closest, distance) = (part, offset);
        }
        return closest;
    }

    Vector2 HeldCenter => Pointer + grabOffset - Vector2.up * (8 * lift);

    void UpdateCard()
    {
        var puzzle = game.Puzzle;
        float blend = 1 - Mathf.Exp(-20 * Time.unscaledDeltaTime);
        if (settling)
        {
            if (Time.unscaledTime - flightStarted >= FlightTime)
            {
                var source = lifted;
                var destination = landing;
                ResetCard();
                if (destination != null)
                {
                    puzzle.Move(source.Id, destination.Id);
                    game.ApplyEdit(destination.Id);
                }
            }
        }
        else
        {
            if (lifted == null && pressed != null && puzzle.CanLift(pressed) &&
                Vector2.Distance(pressPoint, Pointer) > 5)
            {
                lifted = pressed;
                liftedWord = puzzle.Visible(pressed);
                grabOffset = Bounds(pressed).center - pressPoint;
            }
            if (lifted != null)
            {
                lift = Mathf.Lerp(lift, 1, blend);
                insertion = PickInsertion(Pointer);
                if (GroundMover.Released)
                {
                    flightStart = HeldCenter;
                    flightStarted = Time.unscaledTime;
                    landing = insertion;
                    settling = true;
                    pressed = null;
                }
            }
        }

        if (puzzle == null || !puzzle.HasMoves) return;
        foreach (var part in puzzle.Parts)
        {
            if (part.Action != WordAction.Slot) continue;
            gapWidths.TryGetValue(part, out float extra);
            float target = part == insertion ? 30 : 0;
            gapWidths[part] = Mathf.Lerp(extra, target, blend);
        }
    }

    void ResetCard()
    {
        lifted = insertion = landing = null;
        settling = false;
        lift = 0;
    }

    public void Update()
    {
        if (settling)
        {
            UpdateCard();
            return;
        }

        if (GroundMover.Pressed)
        {
            pressPoint = Pointer;
            pressed = Hit(pressPoint);
            if (pressed != null && game.Puzzle.Locked(pressed.Id))
            {
                shaking = pressed.Id;
                shakeUntil = Time.unscaledTime + .42f;
                game.Feedback = game.Puzzle.LockedFeedback(pressed.Id);
                pressed = null;
            }
        }

        UpdateCard();
        if (lifted != null || !GroundMover.Released) return;
        var source = pressed;
        pressed = null;
        if (button.Contains(pressPoint) && button.Contains(Pointer))
        {
            game.Continue();
            return;
        }
        var puzzle = game.Puzzle;
        var target = Hit(Pointer);
        if (source == null || target == null || puzzle == null || puzzle.Solved) return;

        if (source.Action == WordAction.Delete && source == target)
            puzzle.Toggle(source.Id);
        else if (source.Action == WordAction.Swap && target.Action == WordAction.Swap)
        {
            if (source != target || (selected != null && selected != target.Id))
            {
                puzzle.Swap(source != target ? source.Id : selected, target.Id);
                selected = null;
            }
            else selected = selected == target.Id ? null : target.Id;
        }
        else return;

        game.ApplyEdit(target.Id);
    }

    public void Draw()
    {
        if (Event.current.type != EventType.Repaint || Scale <= 0) return;
        if (body == null)
        {
            body = Style(22, FontStyle.Normal);
            inline = new GUIStyle(body) { wordWrap = false };
            title = Style(29, FontStyle.Bold);
            cardText = new GUIStyle(inline) { alignment = TextAnchor.MiddleCenter };
            label = Style(16, FontStyle.Normal);
        }

        Matrix4x4 old = GUI.matrix;
        GUI.matrix = Matrix4x4.TRS(Window, Quaternion.identity, new Vector3(Scale, Scale, 1));
        targets.Clear();
        button = default;

        Fill(new Rect(0, 0, Width, Height), new Color(.055f, .065f, .078f, .98f));
        Fill(new Rect(0, 0, Width, 2), Gold);
        Text(new Rect(Margin, 13, 720, 36), game.Title, title, Ink);

        if (game.Puzzle is { Solved: false } puzzle && !game.Ending)
        {
            float x = Margin, baseX = Margin, y = 61;
            foreach (var part in puzzle.Parts)
            {
                if (part.Action == WordAction.Text)
                {
                    foreach (Match match in TextWords.Matches(part.Text))
                        DrawPiece(match.Value, null, ref x, ref baseX, ref y);
                }
                else DrawPiece(puzzle.Visible(part), part, ref x, ref baseX, ref y);
            }
        }
        else
        {
            Text(new Rect(Margin, 53, Width - Margin * 2, 77), (game.Ending ? game.Narration : game.Puzzle?.ResolvedNarration ?? game.Narration), body, Ink);
        }

        if (!game.Ending)
        {
            Text(new Rect(Margin, 145, Width - Margin * 2, 42), game.Feedback, label, Gold);
            Text(new Rect(Margin, 185, 767, 24), game.Instruction, label, Muted);
            if (game.CanContinue)
            {
                button = new Rect(835, 167, 136, 34);
                Fill(button, new Color(.24f, .20f, .14f));
                Text(new Rect(860, 169, 105, 30), "Continue  →", label, Ink);
            }
        }
        if (game.Ended)
        {
            button = new Rect(835, 167, 136, 34);
            Fill(button, new Color(.24f, .20f, .14f));
            Text(new Rect(856, 169, 105, 30), "Play again", label, Ink);
        }
        if (lifted != null) DrawMovingCard();
        else if (pressed?.Action == WordAction.Swap && Vector2.Distance(pressPoint, Pointer) > 5)
        {
            string word = game.Puzzle.Visible(pressed);
            var preview = new Rect(Pointer.x + 10, Pointer.y - 32, Measure(word) + CardPadding, 29);
            DrawCard(preview, word, false);
        }
        GUI.matrix = old;
    }

    void DrawMovingCard()
    {
        Vector2 center = HeldCenter;
        float held = lift;
        if (settling)
        {
            Vector2 seat = Bounds(landing ?? lifted).center;
            float t = Mathf.Clamp01((Time.unscaledTime - flightStarted) / FlightTime);
            float eased = 1 - (1 - t) * (1 - t) * (1 - t);
            center = Vector2.Lerp(flightStart, seat, eased) - Vector2.up * (Mathf.Sin(t * Mathf.PI) * 10);
            held *= 1 - eased;
        }
        float width = Measure(liftedWord) + CardPadding + 8;
        var rect = new Rect(center.x - width / 2, center.y - 16, width, 32);
        var old = GUI.matrix;
        GUIUtility.RotateAroundPivot(-9 * held, center);
        GUIUtility.ScaleAroundPivot(Vector2.one * (1 + .13f * held), center);
        Fill(new Rect(rect.x + 2, rect.y + 4, rect.width, rect.height), new Color(0, 0, 0, .48f * held));
        DrawCard(rect, liftedWord, true);
        GUI.matrix = old;
    }

    void DrawCard(Rect rect, string word, bool raised)
    {
        Fill(rect, raised ? Gold : new Color(.52f, .29f, .23f));
        Fill(new Rect(rect.x + 1, rect.y + 1, rect.width - 2, rect.height - 2),
            raised ? new Color(.33f, .14f, .17f) : new Color(.18f, .10f, .12f));
        Text(rect, word, cardText, raised ? Ink : Red);
    }

    void DrawPiece(string value, RewritePuzzle.Part part, ref float x, ref float baseX, ref float y)
    {
        bool whitespace = string.IsNullOrWhiteSpace(value);
        if (whitespace && baseX == Margin) return;
        var puzzle = game.Puzzle;
        bool erased = part?.Action == WordAction.Delete && puzzle.Removed(part.Id);
        bool vacated = part?.Action == WordAction.Move && puzzle.InSlot(part.Id);
        bool blank = part?.Action == WordAction.Slot && value == "_____";
        bool locked = part != null && puzzle.Locked(part.Id);
        bool card = part != null && puzzle.CanLift(part);
        if (vacated) value = "_____";
        if (locked) value = "[" + value + "]";

        float width = Measure(value) + (card && !locked ? CardPadding : 0);
        float wrapLimit = Width - Margin - (puzzle.HasMoves ? GapReserve : 0);
        // Keep the original line breaks while the live space opens inside a line.
        if (baseX + width > wrapLimit && !whitespace)
        {
            x = baseX = Margin;
            y += 26;
        }

        float extra = 0;
        if (part != null) gapWidths.TryGetValue(part, out extra);
        var rect = new Rect(x, y, width + extra, 27);
        if (part != null)
        {
            targets.Add((rect, part));
            if (part == insertion)
            {
                Fill(rect, new Color(.34f, .24f, .15f));
                Fill(new Rect(rect.x, rect.yMax - 2, rect.width, 2), Gold);
            }
            else if (selected == part.Id || rect.Contains(Pointer))
                Fill(rect, new Color(.22f, .14f, .16f));
            if (shaking == part.Id && Time.unscaledTime < shakeUntil)
                rect.x += Mathf.Sin(Time.unscaledTime * 70) * 4;
        }

        if (part != null && part == lifted)
        {
            Fill(new Rect(rect.x + 2, rect.yMax - 3, rect.width - 4, 1), Muted);
        }
        else if (card && !locked)
        {
            DrawCard(new Rect(rect.x + 1, rect.y + 1, rect.width - 2, rect.height - 2), value, false);
        }
        else
        {
            Color color = part == null ? Ink : erased || vacated || blank || locked ? Muted : Red;
            Text(rect, value, inline, color);
            if (erased) Fill(new Rect(rect.x, rect.y + 14, width, 1), Muted);
        }
        x += width + extra;
        baseX += width;
    }

    float Measure(string value) => inline.CalcSize(new GUIContent(value)).x;

    static GUIStyle Style(int size, FontStyle weight) => new(GUI.skin.label)
    {
        padding = new RectOffset(), fontSize = size, fontStyle = weight,
        alignment = TextAnchor.MiddleLeft, wordWrap = true, clipping = TextClipping.Overflow
    };

    static void Fill(Rect rect, Color color)
    {
        var old = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = old;
    }

    static void Text(Rect rect, string value, GUIStyle style, Color color)
    {
        style.normal.textColor = color;
        GUI.Label(rect, value, style);
    }
}
