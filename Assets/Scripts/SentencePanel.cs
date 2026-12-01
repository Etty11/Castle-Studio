using System;
using UnityEngine;

public sealed class SentencePanel : MonoBehaviour
{
    public event Action<bool, bool> Changed;
    public bool Swapped { get; private set; }
    public bool HasSpikes { get; private set; } = true;
    const int MoveSlot = 3;

    static SentencePanel visiblePanel;
    [SerializeField] Font chineseFont;
    Font runtimeFont;
    GUIStyle plain, token;
    readonly Rect[] slots = new Rect[4];
    public bool BellSilenced { get; private set; }
    public event Action BellSilencedChanged;
    readonly Rect[] seams = new Rect[3];
    readonly float[] gapWidths = { 8, 8, CardWidth };
    float lift;
    Vector2 grabOffset;
    const float CardWidth = 75, RowY = 100;
    float returnAt = -1;
    Vector2 returnFrom;
    int pressed = -1;
    Vector2 start;

    const float Width = 1000, Height = 154;
    static float Scale => Mathf.Min(Screen.width / Width, 1.5f);
    static Rect Area => new Rect((Screen.width - Width * Scale) / 2,
        Screen.height - Height * Scale, Width * Scale, Height * Scale);
    static Vector2 GuiPointer => new Vector2(GroundMover.Pointer.x, Screen.height - GroundMover.Pointer.y);
    static Vector2 LocalPointer => (GuiPointer - Area.position) / Scale;
    public static bool CoversPointer() => visiblePanel && Area.Contains(GuiPointer);

    public void Show() => visiblePanel = this;

    void OnDisable()
    {
        if (visiblePanel == this) visiblePanel = null;
        pressed = -1;
    }

    void Awake()
    {
        if (!chineseFont)
            runtimeFont = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "PingFang SC", "Noto Sans CJK SC" }, 22);
    }

    void OnDestroy() { if (runtimeFont) Destroy(runtimeFont); }

    int Hit(Vector2 p) => Array.FindIndex(slots, r => r.Contains(p));

    void Update()
    {
        if (visiblePanel != this) return;
        Vector2 p = LocalPointer;
        if (GroundMover.Pressed)
        {
            pressed = Hit(p);
            start = p;
            if (pressed == MoveSlot)
            {
                grabOffset = slots[MoveSlot].center - p;
                returnAt = -1;
            }
        }
        bool held = pressed == MoveSlot;
        int targetGap = held ? FindSeam(p) : (BellSilenced ? 0 : 2);
        float blend = 1 - Mathf.Exp(-18 * Time.unscaledDeltaTime);
        lift = Mathf.Lerp(lift, held ? 1 : 0, blend);
        for (int i = 0; i < gapWidths.Length; i++)
            gapWidths[i] = Mathf.Lerp(gapWidths[i], i == targetGap ? CardWidth : 8, blend);
        if (!GroundMover.Released || pressed < 0) return;
        if (pressed == MoveSlot)
        {
            pressed = -1;
            if (FindSeam(p) == 0)
            {
                BellSilenced = true;
                slots[MoveSlot] = default;
                BellSilencedChanged?.Invoke();
            }
            else
            {
                returnFrom = p + grabOffset + Vector2.up * -5 * lift;
                returnAt = Time.unscaledTime;
            }
            return;
        }
        int target = Hit(p);
        if (pressed < 2 && target == 1 - pressed) Swapped = !Swapped;
        else if (pressed == 2 && target == 2) HasSpikes = false;

        else { pressed = -1; return; }
        pressed = -1;
        Changed?.Invoke(Swapped, HasSpikes);
    }

    int FindSeam(Vector2 pointer)
    {
        if (Mathf.Abs(pointer.y - (RowY + 22)) > 27) return -1;
        return Array.FindIndex(seams, r => r.Contains(pointer));
    }

    void DrawMoveLine()
    {
        string[] subjects = { "The bell", "the torch", "the bolt" };
        string[] actions = { "rings;", "flickers;", "lifts." };
        int home = BellSilenced ? 0 : 2;
        float x = 14;
        for (int i = 0; i < subjects.Length; i++)
        {
            float subjectWidth = plain.CalcSize(new GUIContent(subjects[i])).x;
            GUI.Label(new Rect(x, RowY, subjectWidth, 44), subjects[i], plain);
            x += subjectWidth;
            // Include both edges of an opening gap so a stationary pointer stays inside.
            seams[i] = new Rect(x - 14, RowY - 5, gapWidths[i] + 28, 54);
            if (i == home)
            {
                Rect seat = new Rect(x + (gapWidths[i] - CardWidth) / 2, RowY + 3, CardWidth, 38);
                if (!BellSilenced) slots[MoveSlot] = seat;
                if (pressed != MoveSlot && (returnAt < 0 || Time.unscaledTime - returnAt >= 0.24f))
                    DrawCard(seat.center, 0);
            }
            x += gapWidths[i];
            float verbWidth = plain.CalcSize(new GUIContent(actions[i])).x;
            GUI.Label(new Rect(x, RowY, verbWidth, 44), actions[i], plain);
            x += verbWidth + 18;
        }
        if (pressed == MoveSlot) DrawCard(LocalPointer + grabOffset + Vector2.down * 5 * lift, -7 * lift, 1 + 0.12f * lift);
        else if (!BellSilenced && returnAt >= 0 && Time.unscaledTime - returnAt < 0.24f)
        {
            float t = Mathf.SmoothStep(0, 1, (Time.unscaledTime - returnAt) / 0.24f);
            DrawCard(Vector2.Lerp(returnFrom, slots[MoveSlot].center, t), -7 * lift, 1 + 0.12f * lift);
        }
    }

    void DrawCard(Vector2 center, float tilt, float size = 1)
    {
        Matrix4x4 matrix = GUI.matrix;
        GUIUtility.RotateAroundPivot(tilt, center);
        GUIUtility.ScaleAroundPivot(Vector2.one * size, center);
        Rect card = new Rect(center.x - CardWidth / 2 + 2, center.y - 19, CardWidth - 4, 38);
        Color color = GUI.color;
        GUI.color = new Color(0.13f, 0.37f, 0.44f);
        GUI.DrawTexture(card, Texture2D.whiteTexture);
        GUI.color = color;
        GUI.Label(card, "never", token);
        GUI.matrix = matrix;
    }

    void OnGUI()
    {
        if (visiblePanel != this || Event.current.type != EventType.Repaint) return;
        if (plain == null)
        {
            plain = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 21,
                font = chineseFont ? chineseFont : runtimeFont };
            plain.normal.textColor = Color.white;
            token = new GUIStyle(plain) { fontStyle = FontStyle.Bold };
            token.normal.textColor = new Color(1f, 0.84f, 0.35f);
        }
        Matrix4x4 old = GUI.matrix;
        GUI.matrix = Matrix4x4.TRS(Area.position, Quaternion.identity, new Vector3(Scale, Scale, 1));
        GUI.Box(new Rect(0, 0, Width, Height), GUIContent.none);
        float x = 14, y = 2;
        void Word(string value, int id = -1)
        {
            GUIStyle style = id < 0 ? plain : token;
            float w = style.CalcSize(new GUIContent(value)).x + (id < 0 ? 0 : 10);
            Rect r = new Rect(x, y, w, 44);
            if (id >= 0) { slots[id] = r; GUI.Box(r, GUIContent.none); }
            GUI.Label(r, value, style);
            x += w;
        }
        Word("There is a "); Word(Swapped ? "rusty" : "locked", 0);
        Word(" door, a "); Word(Swapped ? "locked" : "rusty", 1);
        Word(" key on the ground. ");
        if (HasSpikes) { Word("In front of the door are "); Word("deadly", 2); Word(" spikes."); }
        else { slots[2] = default; Word("In front of the door are no spikes."); }
        x = 14; y = 45; Word("It requires 10 strength to push open.");
        if (pressed >= 0 && pressed < 2 && Vector2.Distance(start, LocalPointer) > 5)
            GUI.Label(new Rect(LocalPointer.x - 45, LocalPointer.y - 35, 90, 32),
                (pressed == 0) != Swapped ? "locked" : "rusty", token);
        GUI.Label(new Rect(545, 45, 445, 44), "Inscription: Only silence frees the bolt.", plain);
        DrawMoveLine();
        GUI.matrix = old;
    }
}
