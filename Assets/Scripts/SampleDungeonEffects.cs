using System.Collections.Generic;
using UnityEngine;

internal sealed class SampleDungeonEffects
{
    readonly Transform dungeon, skeleton, bed, gate, cage, cageOccupant, looseFloor, archiveShelf, quill, ledger;
    readonly Transform[] archiveDoor, ceilingChains;
    readonly Vector3[] doorStarts, chainStarts;
    readonly Vector3 skeletonStart, gateStart, cageFallOffset, shelfStart;
    readonly List<Mesh> ownedMeshes = new();
    readonly Quaternion skeletonRotation;
    readonly Vector3 cageCenter;
    readonly GameObject pageStain;
    readonly Renderer ink;
    readonly Light torch, deskCandle;
    readonly Transform candleFlame, torchFlame;
    readonly Queue<Vector3> skeletonRoute = new();
    readonly MaterialPropertyBlock colors = new();
    bool aisleClear, cageDown, archiveOpen, writingReady;

    public SampleDungeonEffects(Transform dungeon, Transform owner, Material propMaterial)
    {
        this.dungeon = dungeon;
        skeleton = Part("Skeleton");
        bed = Part("Bed");
        gate = Part("Gate");
        skeletonStart = skeleton.localPosition;
        skeletonRotation = skeleton.localRotation;
        gateStart = gate.localPosition;
        archiveDoor = new[] { Part("Door_Part_1"), Part("Door_Part_2"), Part("Door_Part_3"), Part("Door_Part_4") };
        ceilingChains = new[] { Part("Chain 2"), Part("Chain 2.001") };
        doorStarts = System.Array.ConvertAll(archiveDoor, item => item.localPosition);
        chainStarts = System.Array.ConvertAll(ceilingChains, item => item.localPosition);

        var root = Group(dungeon, "Puzzle props", Vector3.zero);
        Transform fixture = Part("Wooden beam.004");
        cage = ExtractHangingCage(fixture, out Bounds cageBounds);
        cageCenter = cageBounds.center;
        cageFallOffset = new Vector3(0, .38f - fixture.localPosition.y - cageBounds.min.y, 5.2f);
        cageOccupant = CopyMesh(skeleton, cage, "Cage occupant",
            new Vector3(cageBounds.center.x, cageBounds.min.y + .43f, cageBounds.center.z),
            new Vector3(.38f, .73f, .20f), Quaternion.Euler(0, 130, 0));
        looseFloor = CopyMesh(Part("Crooked_Rock_1"), root, "Unstable crossing",
            new Vector3(fixture.localPosition.x - 13.05f, .48f, 0), new Vector3(1.7f, .65f, 3.7f), Quaternion.identity);

        shelfStart = new Vector3(doorStarts[0].x - 1.2f, 2.24f, 0);
        archiveShelf = CopyMesh(Part("Bookshelf"), root, "Archive bookshelf", shelfStart,
            new Vector3(2.1f, 4.2f, 3.2f), Quaternion.Euler(0, 90, 0));
        var shield = Part("Shield").localPosition;
        var torchPoint = new Vector3(shield.x + 1.6f, 3.1f, 2.7f);
        torch = MakeLight(root, "Shield torch light", new Color(1f, .53f, .20f), 12f, 14f);
        torch.transform.localPosition = torchPoint;
        torchFlame = SmallProp(root, "Shield torch flame", PrimitiveType.Sphere, torchPoint,
            new Vector3(.13f, .43f, .13f), propMaterial, new Color(1, .53f, .19f));

        var desk = Part("Small table");
        var top = desk.GetComponent<MeshFilter>().sharedMesh.bounds.max.y + desk.localPosition.y;
        Vector3 deskCenter = new(desk.localPosition.x, top, desk.localPosition.z);
        Vector3 paperPoint = deskCenter + new Vector3(.1f, .035f, -.55f);
        SmallProp(root, "Manuscript", PrimitiveType.Cube, paperPoint, new Vector3(.85f, .04f, .60f),
            propMaterial, new Color(.83f, .72f, .50f));
        pageStain = SmallProp(root, "Ink stain", PrimitiveType.Sphere, paperPoint + Vector3.up * .03f,
            new Vector3(.29f, .027f, .21f), propMaterial, new Color(.13f, .11f, .17f)).gameObject;
        ink = SmallProp(root, "Ink pot", PrimitiveType.Cylinder, deskCenter + new Vector3(.83f, .12f, -.44f),
            new Vector3(.23f, .095f, .23f), propMaterial, new Color(.15f, .14f, .22f)).GetComponent<Renderer>();
        quill = Group(root, "Quill", deskCenter + new Vector3(.64f, .17f, -.48f));
        SmallProp(quill, "Quill feather", PrimitiveType.Sphere, new Vector3(0, .34f, 0),
            new Vector3(.13f, .56f, .042f), propMaterial, new Color(.86f, .81f, .69f));
        quill.localRotation = Quaternion.Euler(0, 0, 74);

        Vector3 ledgerPoint = deskCenter + new Vector3(-.72f, .06f, .28f);
        SmallProp(root, "Ledger binding", PrimitiveType.Cube, ledgerPoint, new Vector3(.74f, .12f, .61f),
            propMaterial, new Color(.35f, .20f, .12f));
        SmallProp(root, "Ledger paper", PrimitiveType.Cube, ledgerPoint + Vector3.up * .078f,
            new Vector3(.65f, .05f, .54f), propMaterial, new Color(.78f, .66f, .49f));
        ledger = Group(root, "Ledger hinge", ledgerPoint + new Vector3(.35f, .11f, 0));
        SmallProp(ledger, "Ledger cover", PrimitiveType.Cube, new Vector3(-.35f, 0, 0),
            new Vector3(.74f, .065f, .61f), propMaterial, new Color(.43f, .25f, .12f));

        Vector3 candlePoint = deskCenter + new Vector3(-.84f, .2f, -.65f);
        SmallProp(root, "Archive candle", PrimitiveType.Cylinder, candlePoint,
            new Vector3(.16f, .20f, .16f), propMaterial, new Color(.87f, .76f, .56f));
        candleFlame = SmallProp(root, "Archive candle flame", PrimitiveType.Sphere, candlePoint + Vector3.up * .27f,
            new Vector3(.095f, .20f, .095f), propMaterial, new Color(1, .61f, .23f));
        deskCandle = MakeLight(root, "Archive candle light", new Color(1f, .62f, .32f), 8, 8);
        deskCandle.transform.localPosition = candleFlame.localPosition + Vector3.up * .18f;
    }

    public Vector3 CageFocus => cage.TransformPoint(cageCenter);

    public void Apply(RewritePuzzle[] puzzles)
    {
        if (aisleClear != puzzles[0].Solved)
        {
            aisleClear = puzzles[0].Solved;
            skeletonRoute.Clear();
            if (aisleClear)
            {
                float y = skeletonStart.y;
                skeletonRoute.Enqueue(new Vector3(bed.localPosition.x - 3f, y, 2.1f));
                skeletonRoute.Enqueue(new Vector3(bed.localPosition.x, y, 2.1f));
                skeletonRoute.Enqueue(bed.localPosition + new Vector3(0, 1.25f, .35f));
            }
            else skeletonRoute.Enqueue(skeletonStart);
        }

        cageDown = puzzles[1].Removed("chain");
        cageOccupant.gameObject.SetActive(!puzzles[1].Removed("occupied"));
        looseFloor.gameObject.SetActive(!puzzles[1].Removed("unsafe"));
        torch.enabled = puzzles[2].Has("torch-slot", "wall-torch");
        torchFlame.gameObject.SetActive(torch.enabled);
        archiveOpen = puzzles[2].Solved;
        writingReady = puzzles[3].Solved;
        pageStain.SetActive(!puzzles[3].Removed("stain"));
        deskCandle.enabled = !puzzles[3].Removed("desk-candle");
        candleFlame.gameObject.SetActive(deskCandle.enabled);
        deskCandle.intensity = writingReady ? 13 : 8;
        Tint(ink, writingReady ? new Color(.27f, .61f, .78f) : new Color(.15f, .14f, .22f));
    }

    public void Animate(float delta)
    {
        float blend = 1 - Mathf.Exp(-4.3f * delta);
        gate.localPosition = Vector3.Lerp(gate.localPosition, gateStart + Vector3.down * (aisleClear ? 6.35f : 0), blend);
        for (int i = 0; i < archiveDoor.Length; i++)
            archiveDoor[i].localPosition = Vector3.Lerp(archiveDoor[i].localPosition,
                doorStarts[i] + Vector3.down * (archiveOpen ? 5.7f : 0), blend);
        archiveShelf.localPosition = Vector3.Lerp(archiveShelf.localPosition,
            shelfStart + Vector3.forward * (archiveOpen ? 4.8f : 0), blend);
        for (int i = 0; i < ceilingChains.Length; i++)
            ceilingChains[i].localPosition = Vector3.Lerp(ceilingChains[i].localPosition,
                chainStarts[i] - Vector3.up * (cageDown ? .85f : 0), blend);
        cage.localPosition = Vector3.Lerp(cage.localPosition,
            cageDown ? cageFallOffset : Vector3.zero, blend);
        quill.localRotation = Quaternion.Slerp(quill.localRotation, Quaternion.Euler(0, 0, writingReady ? 12 : 74), blend);
        ledger.localRotation = Quaternion.Slerp(ledger.localRotation, Quaternion.Euler(0, 0, writingReady ? -105 : 0), blend);

        if (skeletonRoute.Count == 0) return;
        Vector3 next = skeletonRoute.Peek();
        Vector3 heading = Vector3.ProjectOnPlane(next - skeleton.localPosition, Vector3.up);
        bool settling = aisleClear && skeletonRoute.Count == 1;
        Quaternion pose = heading.sqrMagnitude < .01f || !aisleClear ? skeletonRotation :
            Quaternion.LookRotation(heading.normalized);
        if (settling) pose = bed.localRotation * Quaternion.Euler(90, 0, 0);
        skeleton.localRotation = Quaternion.Slerp(skeleton.localRotation, pose, blend);
        skeleton.localPosition = Vector3.MoveTowards(skeleton.localPosition, next, (settling ? 6f : 15f) * delta);
        if ((skeleton.localPosition - next).sqrMagnitude < .0025f) skeletonRoute.Dequeue();
    }

    // The cage, chain and wall bracket are one mesh in the FBX. Separate the
    // hanging basket at runtime so only the basket falls and the bracket stays put.
    Transform ExtractHangingCage(Transform fixture, out Bounds movingBounds)
    {
        const float basketCut = -1.39f;
        var filter = fixture.GetComponent<MeshFilter>();
        var source = filter.sharedMesh;
        var vertices = source.vertices;
        var fixedPart = Object.Instantiate(source);
        var movingPart = Object.Instantiate(source);
        ownedMeshes.Add(fixedPart);
        ownedMeshes.Add(movingPart);
        movingBounds = default;
        bool first = true;
        for (int submesh = 0; submesh < source.subMeshCount; submesh++)
        {
            var stationary = new List<int>();
            var dropping = new List<int>();
            int[] indices = source.GetTriangles(submesh);
            for (int i = 0; i < indices.Length; i += 3)
            {
                Vector3 a = vertices[indices[i]], b = vertices[indices[i + 1]], c = vertices[indices[i + 2]];
                bool moves = a.y + b.y + c.y < 3 * basketCut;
                var selection = moves ? dropping : stationary;
                selection.Add(indices[i]);
                selection.Add(indices[i + 1]);
                selection.Add(indices[i + 2]);
                if (!moves) continue;
                if (first) movingBounds = new Bounds(a, Vector3.zero);
                first = false;
                movingBounds.Encapsulate(a);
                movingBounds.Encapsulate(b);
                movingBounds.Encapsulate(c);
            }
            fixedPart.SetTriangles(stationary, submesh, false);
            movingPart.SetTriangles(dropping, submesh, false);
        }
        movingPart.bounds = movingBounds;
        filter.sharedMesh = fixedPart;
        Transform basket = Group(fixture, "Hanging cage", Vector3.zero);
        basket.gameObject.AddComponent<MeshFilter>().sharedMesh = movingPart;
        basket.gameObject.AddComponent<MeshRenderer>().sharedMaterials = fixture.GetComponent<MeshRenderer>().sharedMaterials;
        return basket;
    }

    public void Dispose()
    {
        foreach (var mesh in ownedMeshes) Object.Destroy(mesh);
    }

    Transform Part(string name) => dungeon.Find(name);

    static Transform Group(Transform parent, string name, Vector3 position)
    {
        var item = new GameObject(name).transform;
        item.SetParent(parent, false);
        item.localPosition = position;
        return item;
    }

    static Transform CopyMesh(Transform original, Transform parent, string name, Vector3 center, Vector3 size, Quaternion rotation)
    {
        var mesh = original.GetComponent<MeshFilter>().sharedMesh;
        Transform pivot = Group(parent, name, center);
        Vector3 rotatedSize = rotation * mesh.bounds.size;
        pivot.localScale = new Vector3(size.x / Mathf.Abs(rotatedSize.x), size.y / Mathf.Abs(rotatedSize.y),
            size.z / Mathf.Abs(rotatedSize.z));
        var visual = Group(pivot, original.name, -(rotation * mesh.bounds.center));
        visual.localRotation = rotation;
        visual.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        visual.gameObject.AddComponent<MeshRenderer>().sharedMaterials = original.GetComponent<MeshRenderer>().sharedMaterials;
        return pivot;
    }

    Transform SmallProp(Transform parent, string name, PrimitiveType type, Vector3 position, Vector3 scale,
        Material material, Color tint)
    {
        GameObject item = GameObject.CreatePrimitive(type);
        item.name = name;
        item.transform.SetParent(parent, false);
        item.transform.localPosition = position;
        item.transform.localScale = scale;
        var renderer = item.GetComponent<MeshRenderer>();
        if (material) renderer.sharedMaterial = material;
        Tint(renderer, tint);
        Object.Destroy(item.GetComponent<Collider>());
        return item.transform;
    }

    void Tint(Renderer renderer, Color tint)
    {
        colors.Clear();
        colors.SetColor("_BaseColor", tint);
        colors.SetColor("_Color", tint);
        renderer.SetPropertyBlock(colors);
    }

    internal static Light MakeLight(Transform parent, string name, Color color, float range, float intensity)
    {
        var light = Group(parent, name, Vector3.zero).gameObject.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = color;
        light.range = range;
        light.intensity = intensity;
        return light;
    }
}
