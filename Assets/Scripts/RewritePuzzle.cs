using System.Collections.Generic;
using System.Text.RegularExpressions;

internal enum WordAction { Text, Swap, Delete, Move, Slot }

internal sealed class RewritePuzzle
{
    internal sealed class Part
    {
        public WordAction Action;
        public string Id;
        public string Text;
    }

    public readonly string Title;
    public readonly string Instruction;
    public readonly List<Part> Parts = new();
    readonly Dictionary<string, Part> words = new();
    readonly Dictionary<string, string> positions = new();
    readonly HashSet<string> deleted = new();
    readonly (string slot, string word)[] solution;
    readonly string[] removals;

    bool IsQuill => Title == "The Quill";
    bool InkIsWet => Has("ink", "ink") ? Has("dry", "wet") : Has("wet", "wet");

    // Tags bind a stable identifier to a visible word or phrase.
    static readonly Regex Markup = new(@"\[(swap|delete|move|slot):([^\]|]+)(?:\|([^\]]+))?\]");

    public RewritePuzzle(string title, string instruction, string narration,
        string[] removals, params (string slot, string word)[] solution)
    {
        Title = title;
        Instruction = instruction;
        this.removals = removals;
        this.solution = solution;
        int offset = 0;
        foreach (Match match in Markup.Matches(narration))
        {
            if (match.Index > offset)
                Parts.Add(new Part { Text = narration.Substring(offset, match.Index - offset) });

            var part = new Part
            {
                Action = System.Enum.Parse<WordAction>(match.Groups[1].Value, true),
                Id = match.Groups[2].Value,
                Text = match.Groups[3].Success ? match.Groups[3].Value : "_____"
            };
            Parts.Add(part);
            words.Add(part.Id, part);
            if (part.Action == WordAction.Swap)
                positions.Add(part.Id, part.Id);
            offset = match.Index + match.Length;
        }

        if (offset < narration.Length)
            Parts.Add(new Part { Text = narration.Substring(offset) });
    }

    public bool Solved
    {
        get
        {
            if (!deleted.SetEquals(removals)) return false;
            if (IsQuill) return InkIsWet;
            foreach (var (slot, word) in solution)
                if (!Has(slot, word)) return false;
            return true;
        }
    }

    internal sealed class Snapshot
    {
        public readonly Dictionary<string, string> Positions;
        public readonly HashSet<string> Deleted;

        public Snapshot(Dictionary<string, string> positions, HashSet<string> deleted)
        {
            Positions = new Dictionary<string, string>(positions);
            Deleted = new HashSet<string>(deleted);
        }
    }

    public Snapshot Capture() => new(positions, deleted);

    public void Restore(Snapshot snapshot)
    {
        positions.Clear();
        foreach (var pair in snapshot.Positions) positions.Add(pair.Key, pair.Value);
        deleted.Clear();
        deleted.UnionWith(snapshot.Deleted);
    }

    public Part Find(string id) => id != null && words.TryGetValue(id, out var part) ? part : null;
    public string Occupant(Part part) => positions.TryGetValue(part.Id, out var word) ? word : null;

    public bool Removed(string id) => deleted.Contains(id);
    public bool Has(string slot, string word) => positions.TryGetValue(slot, out var occupant) && occupant == word;
    public bool InSlot(string word) => positions.ContainsValue(word);

    public string Visible(Part part)
    {
        return positions.TryGetValue(part.Id, out var occupant) ? words[occupant].Text : part.Text;
    }

    public bool CanSwap(Part first, Part second) =>
        first?.Action == WordAction.Swap && second?.Action == WordAction.Swap && first != second &&
        (!IsQuill || IsQuillObject(first.Id) == IsQuillObject(second.Id));

    static bool IsQuillObject(string id) => id is "ink" or "quill";

    public void Swap(string first, string second)
    {
        if (Solved || !CanSwap(Find(first), Find(second))) return;
        (positions[first], positions[second]) = (positions[second], positions[first]);
    }

    public void Toggle(string id)
    {
        if (words[id].Action != WordAction.Delete || (Solved && !Removed(id))) return;
        if (!deleted.Add(id)) deleted.Remove(id);
    }

    public bool CanLift(Part part) => part.Action switch
    {
        WordAction.Move => !InSlot(part.Id),
        WordAction.Slot => positions.ContainsKey(part.Id),
        _ => false
    };

    public bool CanInsert(Part source, Part destination)
    {
        if (source == destination || !CanLift(source)) return false;
        if (destination.Action == WordAction.Slot)
        {
            string word = source.Action == WordAction.Move ? source.Id : positions[source.Id];
            foreach (var (slot, expected) in solution)
                if (slot == destination.Id) return word == expected;
            return false;
        }
        return source.Action == WordAction.Slot && positions[source.Id] == destination.Id;
    }

    public void Move(string source, string destination)
    {
        var sourcePart = words[source];
        if (Solved || !CanInsert(sourcePart, words[destination])) return;

        string word = sourcePart.Action == WordAction.Move ? source : positions[source];
        if (destination == word)
        {
            if (sourcePart.Action == WordAction.Slot) positions.Remove(source);
            return;
        }
        if (words[destination].Action != WordAction.Slot) return;

        if (sourcePart.Action == WordAction.Slot)
        {
            if (positions.TryGetValue(destination, out var displaced)) positions[source] = displaced;
            else positions.Remove(source);
        }
        positions[destination] = word;
    }

    public string Feedback(string edited)
    {
        if (Solved) return Title switch
        {
            "The Aisle" => "The skeleton leaves the aisle and settles on the bed.",
            "The Cage" => "The cage is empty. The floor holds.",
            "The Wall" => "The torch lights. The iron gate sinks into the floor, and the bookshelf slides aside.",
            "The Quill" => "The ink shines. The quill rises over the clean page.",
            _ => ""
        };

        switch (Title)
        {
            case "The Cage":
                if (Removed("chain")) return "The chain is broken. The cage falls across the path.";
                if (!Removed("occupied")) return "Something in the cage watches you. It will not let you pass.";
                if (!Removed("unsafe")) return "The floor is not safe. Even ghosts sink.";
                break;
            case "The Quill":
                if (Removed("desk-candle")) return "The archive goes dark. Use Undo to bring back the candle.";
                if (InkIsWet) return "The ink is wet. The page is stained. Nothing can be written on a stain.";
                if (Removed("stain")) return "The page is clean. The ink is dry. The quill is wet and writes nothing.";
                break;
        }
        return "";
    }

    public static RewritePuzzle[] CreateAll() => new RewritePuzzle[]
    {
        new("The Aisle", "Drag one word onto another to rewrite the aisle.",
            "A skeleton stands in the [swap:aisle|aisle]. The [swap:bed|bed] is empty.",
            System.Array.Empty<string>(), ("aisle", "bed"), ("bed", "aisle")),
        new("The Cage", "Drag words outside to erase them. Use Undo to reverse the last edit.",
            "The cage is [delete:occupied|not] empty. The floor is [delete:unsafe|not] safe. The chain is [delete:chain|not] broken.",
            new[] { "occupied", "unsafe" }),
        new("The Wall", "Drag a phrase into each blank.",
            "The wall holds [move:wall-torch|a torch] and [move:wall-key|a key]. The hall is dark. You lit [slot:torch-slot] and the shadows ran. The gate is locked. The knight opened it with [slot:key-slot].",
            System.Array.Empty<string>(), ("torch-slot", "wall-torch"), ("key-slot", "wall-key")),
        new("The Quill", "Swap words within the passage or drag them outside to erase them.",
            "The [swap:ink|ink] is [swap:dry|dry]. The [swap:quill|quill] is [swap:wet|wet]. A [delete:stain|stain] covers the page. A [delete:desk-candle|candle] burns on the desk.",
            new[] { "stain" }),
        new("Epitaph", "Swap, drag and erase to rewrite the ending.",
            "In the margin, a name is written: [move:wren|Wren]. Here lies [slot:name], who [delete:wren-never|never] left the dungeon. The [swap:chronicle|Chronicle] writes the ghost. The [swap:ghost|ghost] reads the Chronicle.",
            new[] { "wren-never" }, ("chronicle", "ghost"), ("ghost", "chronicle"), ("name", "wren"))
    };
}
