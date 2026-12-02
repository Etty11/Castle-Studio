using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class CastleRewrite : MonoBehaviour
{
    static readonly string[] Prologue =
    {
        "You wake inside a stone box. Your hands pass through the lid like smoke.",
        "A book lies open. “The adventurer entered the dungeon. The adventurer never left.”",
        "Your hands cannot grab a key. But a word? A word, they can hold."
    };

    static readonly string[] PrologueDirections =
    {
        "Click the floor to move. Follow the corridor to the bookshelf.",
        "Continue past the bookshelf.",
        "Continue to the bed. The red words can be changed."
    };

    static readonly float[] EnterAt = { 0, 3.8f, 7.1f, 10.1f, 14.8f, 19.7f, 24.7f };
    static readonly float[] Obstructions = { 12.35f, 17.15f, 22.35f };
    const string EndingLine = "Here lies Wren, who left the dungeon. The ink dries. The record says he left. So he did.";

    [SerializeField] Material sceneryMaterial;
    [SerializeField] RewriteScenery.Art art = new();
    RewritePuzzle[] puzzles;
    RewriteScenery world;
    RewritePanel panel;
    GroundMover mover;
    int stage;

    internal RewritePuzzle Puzzle => stage < 3 ? null : puzzles[stage - 3];
    internal bool Ending { get; private set; }
    internal bool Ended { get; private set; }
    internal string Title => Ended ? "One Last Rewrite" : Ending ? "Epitaph" : Puzzle?.Title ?? "Prologue";
    internal string Narration => Ending ? EndingLine : Prologue[stage];
    internal string Feedback { get; set; }
    internal bool CanContinue => stage is 6 or 7 && Puzzle.Solved;

    internal string Instruction => stage < 3 ? PrologueDirections[stage] :
        !Puzzle.Solved ? Puzzle.Instruction : stage switch
        {
            3 => "Continue through the cleared aisle.",
            4 => "Cross the floor to the shield wall.",
            5 => "Follow the open passage to the archive desk.",
            _ => ""
        };

    void Awake()
    {
        puzzles = RewritePuzzle.CreateAll();
        panel = new RewritePanel(this);
        world = new RewriteScenery(transform, art, sceneryMaterial);
        mover = world.Player.AddComponent<GroundMover>();
        mover.Configure(world.Ground, () => panel.CoversPointer);
        RefreshWorld();
    }

    void Update()
    {
        panel.Update();
        if (stage + 1 < EnterAt.Length && mover.transform.position.x >= EnterAt[stage + 1])
            Enter(stage + 1);
    }

    void LateUpdate() => world.Animate(Time.deltaTime, mover.transform.position);
    void OnGUI() => panel.Draw();

    void Enter(int next)
    {
        stage = next;
        if (stage < 3) mover.StopWalking();
        Feedback = stage switch
        {
            3 => "The skeleton blocks the aisle. Old bones are heavy with old promises.",
            4 => Puzzle.Feedback(""),
            _ => ""
        };
        panel.Reset();
        RefreshWorld();
    }

    internal void ApplyEdit(string edited)
    {
        Feedback = Puzzle.Feedback(edited);
        RefreshWorld();
        if (stage == 8 && Puzzle.Solved && !Ending)
        {
            Ending = true;
            panel.Reset();
            StartCoroutine(Finish());
        }
    }

    internal void Continue()
    {
        if (Ended) SceneManager.LoadScene(gameObject.scene.name);
        else if (CanContinue) Enter(stage + 1);
    }

    void RefreshWorld()
    {
        float limit = 29.8f;
        for (int i = 0; i < Obstructions.Length; i++)
        {
            if (puzzles[i].Solved) continue;
            limit = Obstructions[i];
            break;
        }
        mover.SetWalkLimit(limit);
        world.Apply(puzzles);
    }

    IEnumerator Finish()
    {
        var position = mover.transform.position;
        mover.MoveForEnding(position);
        yield return new WaitForSeconds(1.25f);

        yield return WalkTo(new Vector3(30.3f, .65f, .8f));
        for (int step = 0; step < RewriteScenery.StairCount; step++)
            yield return WalkTo(new Vector3(RewriteScenery.StairX(step), .65f + RewriteScenery.StairHeight(step), .8f));
        yield return new WaitForSeconds(.45f);
        Ended = true;
    }

    IEnumerator WalkTo(Vector3 point)
    {
        mover.MoveForEnding(point);
        while ((mover.transform.position - point).sqrMagnitude > .025f) yield return null;
    }
}
