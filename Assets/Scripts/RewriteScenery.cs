using UnityEngine;

internal sealed class RewriteScenery
{
    [System.Serializable]
    public sealed class Art
    {
        public GameObject ghost, sarcophagus, prologueShelf, bed, skeleton, cage, shieldWall;
        public GameObject ironGate, slidingBookshelf, archiveDesk, quill, ledger;
        public GameObject environment, stairs;
    }

    static readonly Color Slate = new(.22f, .27f, .32f);
    static readonly Color Stone = new(.38f, .42f, .44f);
    static readonly Color Wood = new(.29f, .17f, .13f);
    static readonly Color Iron = new(.30f, .33f, .37f);
    static readonly Color Bone = new(.83f, .80f, .64f);
    static readonly Color Brass = new(.61f, .39f, .18f);
    static readonly Color Paper = new(.71f, .64f, .46f);
    static readonly Color Flame = new(1f, .59f, .22f);

    readonly Transform root, skeleton, cage, gate, shelf, quill, ledgerCover;
    readonly GameObject cageOccupant, chain, riskTiles, stain, candleFlame, torchFlame;
    readonly Light candleLight, torchLight, ambient;
    readonly Renderer ink;
    readonly Camera camera;
    readonly Material sceneryMaterial;
    readonly float bedSurface;
    Vector3 skeletonTarget, cageTarget, gateTarget, shelfTarget;
    Quaternion quillTarget, ledgerTarget;

    public Collider Ground { get; }
    public GameObject Player { get; }

    internal const int StairCount = 7;
    internal static float StairX(int step) => 30.75f + .72f * step;
    internal static float StairHeight(int step) => .21f * (step + 1);

    public RewriteScenery(Transform root, Art art, Material sceneryMaterial)
    {
        this.root = root;
        this.sceneryMaterial = sceneryMaterial;
        Ground = Shape("Walkable floor", PrimitiveType.Cube, new Vector3(17, -.22f, 0),
            new Vector3(37, .42f, 6), Slate, collider: true).GetComponent<Collider>();

        if (art.environment)
        {
            Ground.GetComponent<Renderer>().enabled = false;
            Prop("Dungeon environment", Vector3.zero, art.environment);
        }
        else
        {
            for (int i = 0; i < 36; i++)
            {
                for (int row = 0; row < 3; row++)
                {
                    var shade = Color.Lerp(Slate, Stone, .10f + ((i * 3 + row * 7) % 7) * .045f);
                    Cube("Flagstone", new Vector3(i - .48f, -.045f, row * 2 - 2), new Vector3(.97f, .1f, 1.96f), shade);
                }
                Cube("Back wall stone", new Vector3(i - .48f, .66f, 3.13f), new Vector3(.98f, 1.34f, .45f), Stone);
            }
        }

        Player = Group("Wren", new Vector3(.6f, .65f, .35f)).gameObject;
        var ghost = Prop("Ghost model", Vector3.zero, art.ghost, Player.transform);
        if (!art.ghost)
        {
            Shape("Ghost", PrimitiveType.Capsule, new Vector3(0, .03f, 0), new Vector3(.58f, .64f, .55f), new Color(.56f, .84f, .83f), ghost);
            for (int side = -1; side <= 1; side += 2)
                Shape("Eye", PrimitiveType.Sphere, new Vector3(side * .102f, .17f, -.247f), Vector3.one * .073f, Slate, ghost);
        }
        var capsule = Player.AddComponent<CapsuleCollider>();
        capsule.height = 1.2f;
        capsule.radius = .31f;

        var sarcophagus = Prop("Sarcophagus", new Vector3(.6f, 0, 1.75f), art.sarcophagus);
        if (!art.sarcophagus)
        {
            Cube("Stone box", new Vector3(0, .25f, 0), new Vector3(1.95f, .48f, .96f), Stone, sarcophagus);
            Cube("Stone lid", new Vector3(.12f, .55f, .18f), new Vector3(1.87f, .15f, .78f), Slate, sarcophagus);
        }

        var openingShelf = Prop("Prologue bookshelf", new Vector3(4.7f, 0, 2.45f), art.prologueShelf);
        if (!art.prologueShelf) AddBookshelf(openingShelf);
        Cube("Open book", new Vector3(4.7f, .83f, 1.95f), new Vector3(.61f, .07f, .37f), Paper);

        var bed = Prop("Bed", new Vector3(11.25f, 0, 1.85f), art.bed);
        if (!art.bed)
        {
            Cube("Bed frame", new Vector3(0, .21f, 0), new Vector3(2.2f, .39f, 1), Wood, bed);
            Cube("Mattress", new Vector3(0, .45f, 0), new Vector3(2f, .14f, .89f), Paper, bed);
            Cube("Pillow", new Vector3(-.72f, .55f, 0), new Vector3(.42f, .15f, .7f), Bone, bed);
        }

        bedSurface = .57f;
        if (art.bed)
            foreach (var renderer in bed.GetComponentsInChildren<Renderer>())
                bedSurface = Mathf.Max(bedSurface, renderer.bounds.max.y + .025f);

        skeleton = Prop("Skeleton", new Vector3(12.75f, 0, 0), art.skeleton);
        if (!art.skeleton)
        {
            Shape("Skull", PrimitiveType.Sphere, new Vector3(0, 1.2f, 0), Vector3.one * .41f, Bone, skeleton);
            Cube("Spine", new Vector3(0, .72f, 0), new Vector3(.14f, .62f, .18f), Bone, skeleton);
            for (int i = 0; i < 3; i++)
                Cube("Ribs", new Vector3(0, .63f + i * .12f, 0), new Vector3(.45f, .06f, .21f), Bone, skeleton);
            for (int side = -1; side <= 1; side += 2)
                Cube("Leg", new Vector3(side * .15f, .23f, 0), new Vector3(.09f, .47f, .12f), Bone, skeleton);
        }

        cage = Prop("Hanging cage", new Vector3(17.5f, 1.65f, 1.15f), art.cage);
        if (!art.cage) AddBars(cage, 1.28f, 1.19f, .78f, true);
        cageOccupant = Shape("Cage occupant", PrimitiveType.Sphere, new Vector3(0, .38f, 0),
            Vector3.one * .52f, new Color(.45f, .20f, .28f), cage).gameObject;
        chain = Cube("Chain", new Vector3(17.5f, 3.09f, 1.15f), new Vector3(.09f, .7f, .09f), Iron).gameObject;
        riskTiles = Cube("Cracked floor", new Vector3(17.53f, .015f, 0), new Vector3(.55f, .045f, 5.85f),
            new Color(.43f, .21f, .23f)).gameObject;

        var shieldWall = Prop("Shield wall", new Vector3(20.8f, 0, 2.58f), art.shieldWall);
        if (!art.shieldWall)
        {
            Cube("Shield wall base", new Vector3(0, .66f, 0), new Vector3(2.4f, 1.32f, .46f), Stone, shieldWall);
            for (int i = -1; i <= 1; i++)
                Shape("Shield", PrimitiveType.Sphere, new Vector3(i * .68f, .84f, -.28f),
                    new Vector3(.52f, .65f, .19f), Brass, shieldWall);
        }
        Cube("Torch handle", new Vector3(21.75f, .96f, 1.98f), new Vector3(.09f, .6f, .09f), Wood);
        (torchFlame, torchLight) = MakeFlame("Wall torch", new Vector3(21.75f, 1.34f, 1.98f));
        gate = Prop("Iron gate", new Vector3(22.8f, 0, 0), art.ironGate);
        if (!art.ironGate) AddBars(gate, 5.9f, 2.35f, .14f, false);

        shelf = Prop("Sliding bookshelf", new Vector3(23.23f, 0, .35f), art.slidingBookshelf);
        if (!art.slidingBookshelf) AddBookshelf(shelf);
        var desk = Prop("Archive desk", new Vector3(26.65f, 0, 1.8f), art.archiveDesk);
        if (!art.archiveDesk)
        {
            Cube("Desk surface", new Vector3(0, .83f, 0), new Vector3(2.48f, .17f, 1.15f), Wood, desk);
            foreach (float x in new[] { -.94f, .94f })
                Cube("Desk leg", new Vector3(x, .4f, 0), new Vector3(.22f, .8f, .86f), Wood, desk);
        }

        Cube("Manuscript", new Vector3(26.4f, .945f, 1.58f), new Vector3(.63f, .021f, .49f), Paper);
        stain = Shape("Stain", PrimitiveType.Sphere, new Vector3(26.4f, .96f, 1.58f),
            new Vector3(.27f, .032f, .19f), Slate).gameObject;
        ink = Shape("Ink pot", PrimitiveType.Cylinder, new Vector3(25.89f, 1.01f, 1.95f),
            new Vector3(.22f, .083f, .22f), Slate).GetComponent<Renderer>();
        quill = Prop("Quill", new Vector3(25.93f, 1.02f, 1.66f), art.quill);
        if (!art.quill)
            Shape("Feather", PrimitiveType.Sphere, new Vector3(0, .24f, 0), new Vector3(.11f, .52f, .046f), Bone, quill);
        quill.localRotation = Quaternion.Euler(0, 0, 76);

        var ledger = Prop("Ledger", new Vector3(27.27f, .93f, 1.71f), art.ledger);
        if (!art.ledger) Cube("Ledger binding", new Vector3(0, .067f, 0), new Vector3(.72f, .13f, .5f), Wood, ledger);
        ledgerCover = Group("Ledger cover hinge", new Vector3(.35f, .137f, 0), ledger);
        Cube("Ledger cover", new Vector3(-.35f, .024f, 0), new Vector3(.7f, .055f, .51f), Brass, ledgerCover);
        Cube("Ledger page", new Vector3(0, .146f, 0), new Vector3(.62f, .022f, .44f), Paper, ledger);

        Cube("Archive candle", new Vector3(27.48f, 1.1f, 2.15f), new Vector3(.11f, .37f, .11f), Paper);
        (candleFlame, candleLight) = MakeFlame("Archive candle flame", new Vector3(27.48f, 1.36f, 2.15f));

        if (art.stairs)
        {
            float middle = (StairX(0) + StairX(StairCount - 1)) / 2;
            Prop("Exit stairs", new Vector3(middle, 0, .8f), art.stairs);
        }
        else
        {
            for (int i = 0; i < StairCount; i++)
            {
                float height = StairHeight(i);
                Cube("Exit step", new Vector3(StairX(i), height / 2, .8f), new Vector3(.73f, height, 2.1f), Stone);
            }
        }

        camera = Group("Main Camera", Vector3.zero).gameObject.AddComponent<Camera>();
        camera.tag = "MainCamera";
        camera.gameObject.AddComponent<AudioListener>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(.065f, .075f, .10f);
        camera.orthographic = true;
        camera.farClipPlane = 70;
        camera.transform.rotation = Quaternion.LookRotation(new Vector3(0, -9, 8));
        camera.transform.position = CameraPosition(Player.transform.position);

        ambient = Group("Dungeon light", new Vector3(0, 5, 0)).gameObject.AddComponent<Light>();
        ambient.type = LightType.Directional;
        ambient.color = new Color(.82f, .87f, 1f);
        ambient.intensity = 1.15f;
        ambient.transform.rotation = Quaternion.Euler(48, -34, 0);
    }

    public void Apply(RewritePuzzle[] puzzles)
    {
        skeletonTarget = puzzles[0].Solved ? new Vector3(11.90f, bedSurface, 1.85f) : new Vector3(12.75f, 0, 0);
        bool broken = puzzles[1].Removed("chain");
        chain.SetActive(!broken);
        cageTarget = broken ? new Vector3(17.5f, .02f, 0) : new Vector3(17.5f, 1.65f, 1.15f);
        cageOccupant.SetActive(!puzzles[1].Removed("occupied"));
        riskTiles.SetActive(!puzzles[1].Removed("unsafe"));
        torchFlame.SetActive(puzzles[2].Has("torch-slot", "wall-torch"));
        torchLight.enabled = torchFlame.activeSelf;
        gateTarget = new Vector3(22.8f, puzzles[2].Solved ? -3.1f : 0, 0);
        shelfTarget = new Vector3(23.23f, 0, puzzles[2].Solved ? 2.65f : .35f);

        var quillPuzzle = puzzles[3];
        stain.SetActive(!quillPuzzle.Removed("stain"));
        quillTarget = Quaternion.Euler(0, 0, quillPuzzle.Solved ? 13 : 76);
        Tint(ink, quillPuzzle.Solved ? new Color(.29f, .69f, .85f) : Slate);
        ledgerTarget = Quaternion.Euler(0, 0, quillPuzzle.Solved ? -105 : 0);
        bool lit = !quillPuzzle.Removed("desk-candle");
        candleFlame.SetActive(lit);
        candleLight.enabled = lit;
        candleLight.intensity = quillPuzzle.Solved ? 4.5f : 1.65f;
        ambient.intensity = lit ? 1.15f : .29f;
    }

    public void Animate(float deltaTime, Vector3 position)
    {
        float blend = 1 - Mathf.Exp(-5 * deltaTime);
        skeleton.localPosition = Vector3.Lerp(skeleton.localPosition, skeletonTarget, blend);
        var skeletonPose = skeletonTarget.y > 0 ? Quaternion.Euler(0, 0, 90) : Quaternion.identity;
        skeleton.localRotation = Quaternion.Slerp(skeleton.localRotation, skeletonPose, blend);
        cage.localPosition = Vector3.Lerp(cage.localPosition, cageTarget, blend);
        gate.localPosition = Vector3.Lerp(gate.localPosition, gateTarget, blend);
        shelf.localPosition = Vector3.Lerp(shelf.localPosition, shelfTarget, blend);
        quill.localRotation = Quaternion.Slerp(quill.localRotation, quillTarget, blend);
        ledgerCover.localRotation = Quaternion.Slerp(ledgerCover.localRotation, ledgerTarget, blend);
        camera.orthographicSize = Mathf.Clamp(9.4f / camera.aspect, 5f, 9.5f);
        camera.transform.position = Vector3.Lerp(camera.transform.position, CameraPosition(position), blend);
    }

    Vector3 CameraPosition(Vector3 position) => new(Mathf.Clamp(position.x + 2.8f, 6.4f, 30f),
        8.5f + position.y, -9);

    Transform Group(string name, Vector3 position, Transform parent = null)
    {
        var item = new GameObject(name).transform;
        item.SetParent(parent ? parent : root, false);
        item.localPosition = position;
        return item;
    }

    Transform Prop(string name, Vector3 position, GameObject prefab, Transform parent = null)
    {
        var anchor = Group(name, position, parent);
        if (prefab) Object.Instantiate(prefab, anchor, false);
        return anchor;
    }

    Transform Cube(string name, Vector3 position, Vector3 scale, Color color, Transform parent = null) =>
        Shape(name, PrimitiveType.Cube, position, scale, color, parent);

    Transform Shape(string name, PrimitiveType type, Vector3 position, Vector3 scale, Color color,
        Transform parent = null, bool collider = false)
    {
        var item = GameObject.CreatePrimitive(type);
        item.name = name;
        item.transform.SetParent(parent ? parent : root, false);
        item.transform.localPosition = position;
        item.transform.localScale = scale;
        if (!collider) Object.Destroy(item.GetComponent<Collider>());
        var renderer = item.GetComponent<Renderer>();
        if (sceneryMaterial) renderer.sharedMaterial = sceneryMaterial;
        Tint(renderer, color);
        return item.transform;
    }

    static void Tint(Renderer renderer, Color color)
    {
        var properties = new MaterialPropertyBlock();
        properties.SetColor("_BaseColor", color);
        properties.SetColor("_Color", color);
        renderer.SetPropertyBlock(properties);
    }

    (GameObject, Light) MakeFlame(string name, Vector3 position)
    {
        var visual = Shape(name, PrimitiveType.Sphere, position, new Vector3(.12f, .29f, .12f), Flame);
        var light = Group(name + " light", position + Vector3.up * .22f).gameObject.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = Flame;
        light.range = 5.5f;
        light.intensity = 3.5f;
        return (visual.gameObject, light);
    }

    void AddBookshelf(Transform anchor)
    {
        Cube("Backboard", new Vector3(0, .93f, .17f), new Vector3(1.63f, 1.86f, .15f), Wood, anchor);
        for (int row = 0; row < 4; row++)
        {
            float y = .19f + row * .45f;
            Cube("Shelf", new Vector3(0, y, 0), new Vector3(1.65f, .075f, .55f), Wood, anchor);
            for (int i = 0; i < 7; i++)
            {
                float height = .20f + (i * 3 + row) % 5 * .024f;
                Cube("Book spine", new Vector3(-.64f + i * .205f, y + .04f + height / 2, -.09f),
                    new Vector3(.15f, height, .23f), i % 3 == 0 ? Brass : (i % 3 == 1 ? Stone : Slate), anchor);
            }
        }
    }

    void AddBars(Transform anchor, float width, float height, float depth, bool enclosed)
    {
        int count = Mathf.RoundToInt(width / .32f);
        for (int i = 0; i <= count; i++)
        {
            float x = Mathf.Lerp(-width / 2, width / 2, (float)i / count);
            Vector3 dimensions = new(.073f, height, .075f);
            Cube("Iron bar", new Vector3(enclosed ? x : 0, height / 2, enclosed ? -depth / 2 : x),
                dimensions, Iron, anchor);
            if (enclosed) Cube("Rear iron bar", new Vector3(x, height / 2, depth / 2), dimensions, Iron, anchor);
        }
        for (int i = 0; i <= 1; i++)
            Cube("Iron crosspiece", new Vector3(0, i * height, 0),
                enclosed ? new Vector3(width, .085f, depth) : new Vector3(depth, .085f, width), Iron, anchor);
    }
}
