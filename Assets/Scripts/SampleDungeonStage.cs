using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public sealed class SampleDungeonStage : MonoBehaviour
{
    [SerializeField] Transform dungeon;
    [SerializeField] Camera sceneCamera;
    [SerializeField] GroundMover scenePlayer;
    [SerializeField] GameObject[] prototypeObjects;
    [SerializeField] Material propMaterial;

    readonly Queue<Vector3> playerPath = new();
    readonly List<Wall> walls = new();
    MeshFilter dividedWall;
    Mesh originalWallMesh, frontWallMesh, backWallMesh;
    GameObject rearWallObject;
    MeshCollider[] floors;
    MeshCollider stairs;
    Rigidbody body;
    SampleDungeonNavigation navigation;
    SampleDungeonEffects effects;
    Func<bool> pointerOverNarration;
    Vector3 cameraOffset, framingOffset, stageCameraFocus;
    Vector2[] landmarks;
    float floorHeight, playerHeight, stairsEntrance, minimumX, cageLimit;
    int farthestRoom, stage;
    Light guide;
    [NonSerialized] bool initialized;
    bool finishing;

    bool IsRunning => initialized && effects != null && pointerOverNarration != null &&
        sceneCamera && scenePlayer && body && guide && dungeon;

    sealed class Wall
    {
        public readonly MeshCollider Collider;
        public readonly Renderer Renderer;
        readonly bool acrossRooms;
        readonly float coordinate;

        public Wall(MeshCollider collider, Renderer renderer, Bounds bounds)
        {
            Collider = collider;
            Renderer = renderer;
            acrossRooms = bounds.size.x < bounds.size.z;
            coordinate = acrossRooms ? bounds.center.x : bounds.center.z;
        }

        public bool IsOnCameraSide(Vector3 player, Vector3 towardCamera)
        {
            float playerCoordinate = acrossRooms ? player.x : player.z;
            float direction = acrossRooms ? towardCamera.x : towardCamera.z;
            return (coordinate - playerCoordinate) * direction > .15f;
        }
    }

    public void SetScene(Transform level, Camera camera, GroundMover player, GameObject[] oldObjects, Material material)
    {
        dungeon = level;
        sceneCamera = camera;
        scenePlayer = player;
        prototypeObjects = oldObjects;
        propMaterial = material;
    }

    internal void Initialize(Func<bool> overNarration)
    {
        pointerOverNarration = overNarration;
        foreach (var item in prototypeObjects)
            if (item) item.SetActive(false);

        scenePlayer.enabled = false;
        body = scenePlayer.GetComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        var capsule = scenePlayer.GetComponent<CapsuleCollider>();
        playerHeight = (capsule.height * .5f - capsule.center.y) * scenePlayer.transform.lossyScale.y;
        UseLitPlayerMaterial();

        floors = new[]
        {
            AttachCollider("Floor_Room_1"), AttachCollider("Floor_Room_1.001"), AttachCollider("Floor_Room_1.002")
        };
        stairs = AttachCollider("Staris");
        foreach (var renderer in dungeon.GetComponentsInChildren<MeshRenderer>())
        {
            if (!renderer.name.StartsWith("NurbsPath", StringComparison.Ordinal)) continue;
            if (renderer.name == "NurbsPath.004")
                DivideOpposingWalls(renderer);
            AddWall(renderer);
        }

        var firstFloor = BoundsOf(floors[0].GetComponent<MeshFilter>());
        var lastFloor = BoundsOf(floors[2].GetComponent<MeshFilter>());
        var gate = Part("Gate").localPosition;
        float firstGate = gate.x;
        float nextDoor = Part("Door_Part_1").localPosition.x;
        stairsEntrance = BoundsOf(stairs.GetComponent<MeshFilter>()).max.x;
        float cageBeamX = Part("Wooden beam.004").localPosition.x;
        cageLimit = cageBeamX - 13.55f;
        floorHeight = firstFloor.max.y;
        Rect[] rooms =
        {
            Rect.MinMaxRect(firstGate, -8.7f, firstFloor.max.x - 2.2f, 9.3f),
            Rect.MinMaxRect(nextDoor, -8.6f, firstGate, 9.2f),
            Rect.MinMaxRect(Mathf.Max(lastFloor.min.x + .7f, stairsEntrance + .5f), -8.6f, nextDoor, 10.8f)
        };

        var solid = new List<Rect>();
        foreach (string name in new[] { "Bed", "Bookshelf", "Box", "Barrel", "Bench", "Throne", "Small table", "Old box" })
        {
            var bounds = BoundsOf(Part(name).GetComponent<MeshFilter>());
            solid.Add(Rect.MinMaxRect(bounds.min.x - .55f, bounds.min.z - .48f, bounds.max.x + .55f, bounds.max.z + .48f));
        }

        navigation = new SampleDungeonNavigation(rooms, new[] { firstGate, nextDoor }, solid);
        var box = Part("Box").localPosition;
        var shelf = Part("Bookshelf").localPosition;
        float shelfAisle = shelf.z + 4.2f;
        var table = Part("Small table").localPosition;
        landmarks = new[]
        {
            new Vector2(box.x, box.z + 3.2f),
            new Vector2(shelf.x + .8f, shelfAisle),
            new Vector2(shelf.x - 3.7f, Mathf.Lerp(shelfAisle, gate.z, .65f)),
            new Vector2(firstGate + 4.2f, gate.z),
            new Vector2(cageBeamX - 5.45f, -.8f),
            new Vector2(nextDoor + 4.7f, 0),
            new Vector2(table.x, table.z - 3.3f)
        };

        effects = new SampleDungeonEffects(dungeon, transform, propMaterial);
        guide = SampleDungeonEffects.MakeLight(transform, "Next passage glow", Color.Lerp(Color.yellow, new Color(1f, .29f, .07f), .55f), 5, 6);
        body.position = OnFloor(landmarks[0]);
        scenePlayer.transform.position = body.position;
        // Keep the authored camera rotation and follow with its original diagonal offset.
        Transform rig = sceneCamera.transform;
        var focus = rig.position + rig.forward * ((dungeon.position.y - rig.position.y) / rig.forward.y);
        cameraOffset = rig.position - focus;
        framingOffset = Vector3.ProjectOnPlane(cameraOffset, Vector3.up) * .19f - Vector3.up * (.65f * playerHeight);
        stageCameraFocus = body.position + framingOffset;
        rig.position = stageCameraFocus + cameraOffset;
        if (sceneCamera.orthographic) sceneCamera.orthographicSize = Mathf.Max(9.4f, sceneCamera.orthographicSize);
        Physics.SyncTransforms();
        initialized = true;
    }

    void AddWall(MeshRenderer renderer)
    {
        var filter = renderer.GetComponent<MeshFilter>();
        walls.Add(new Wall(AttachCollider(filter), renderer, BoundsOf(filter)));
    }

    // The middle room's two long walls share one renderer in the FBX.
    // Separate their triangles at runtime so hiding either side never hides both.
    void DivideOpposingWalls(MeshRenderer renderer)
    {
        dividedWall = renderer.GetComponent<MeshFilter>();
        originalWallMesh = dividedWall.sharedMesh;
        frontWallMesh = Instantiate(originalWallMesh);
        backWallMesh = Instantiate(originalWallMesh);
        var vertices = originalWallMesh.vertices;
        var toRoom = dungeon.worldToLocalMatrix * dividedWall.transform.localToWorldMatrix;
        var bounds = new Bounds[2];
        var hasVertices = new bool[2];

        for (int submesh = 0; submesh < originalWallMesh.subMeshCount; submesh++)
        {
            var triangles = new[] { new List<int>(), new List<int>() };
            int[] indices = originalWallMesh.GetTriangles(submesh);
            for (int i = 0; i < indices.Length; i += 3)
            {
                Vector3 a = vertices[indices[i]];
                Vector3 b = vertices[indices[i + 1]];
                Vector3 c = vertices[indices[i + 2]];
                int side = toRoom.MultiplyPoint3x4((a + b + c) / 3).z >= 0 ? 0 : 1;
                triangles[side].Add(indices[i]);
                triangles[side].Add(indices[i + 1]);
                triangles[side].Add(indices[i + 2]);

                if (!hasVertices[side]) bounds[side] = new Bounds(a, Vector3.zero);
                hasVertices[side] = true;
                bounds[side].Encapsulate(a);
                bounds[side].Encapsulate(b);
                bounds[side].Encapsulate(c);
            }
            frontWallMesh.SetTriangles(triangles[0], submesh, false);
            backWallMesh.SetTriangles(triangles[1], submesh, false);
        }

        frontWallMesh.bounds = bounds[0];
        backWallMesh.bounds = bounds[1];
        rearWallObject = Instantiate(renderer.gameObject, renderer.transform.parent, false);
        rearWallObject.name = "NurbsPath.004 (opposite side)";
        rearWallObject.GetComponent<MeshFilter>().sharedMesh = backWallMesh;
        dividedWall.sharedMesh = frontWallMesh;
        AddWall(rearWallObject.GetComponent<MeshRenderer>());
    }

    void UseLitPlayerMaterial()
    {
        if (!propMaterial || !scenePlayer.TryGetComponent<Renderer>(out var renderer)) return;
        var source = renderer.sharedMaterial;
        if (!source || !source.HasProperty("_BaseColor") || source.shader == propMaterial.shader) return;

        var tint = source.GetColor("_BaseColor");
        tint.a = 1;
        renderer.sharedMaterial = propMaterial;
        var properties = new MaterialPropertyBlock();
        properties.SetColor("_BaseColor", tint);
        renderer.SetPropertyBlock(properties);
    }

    internal string Instruction(int current, RewritePuzzle puzzle) => current switch
    {
        0 => "Click the floor to walk toward the light by the bookshelf.",
        1 => "Continue past the bookshelf toward the iron gate.",
        2 => "Hold and drag any word. Then follow the light to the iron gate.",
        3 when puzzle.Solved => "Go through the iron gate toward the hanging cage.",
        4 when puzzle.Solved => "Follow the corridor to the doorway marked with a shield.",
        5 when puzzle.Solved => "Enter the archive and approach the writing table.",
        _ => puzzle?.Instruction ?? ""
    };

    internal bool ReadyFor(int next)
    {
        if (!IsRunning || next >= landmarks.Length) return false;
        int requiredRoom = next >= 6 ? 2 : next >= 4 ? 1 : 0;
        if (farthestRoom < requiredRoom || (next == 5 && minimumX > landmarks[next].x)) return false;
        Vector3 p = dungeon.InverseTransformPoint(body.position);
        // The opening lines follow progress toward the gate, whichever side of the aisle the player takes.
        if (next <= 3) return p.x <= landmarks[next].x + .1f;
        return (new Vector2(p.x, p.z) - landmarks[next]).sqrMagnitude <= 2.8f * 2.8f;
    }

    internal void Apply(RewritePuzzle[] puzzles, int current)
    {
        if (!IsRunning) return;
        stage = current;
        int allowed = puzzles[2].Solved ? 2 : puzzles[0].Solved ? 1 : 0;
        float minimum = puzzles[1].Solved || allowed == 0 ? float.NegativeInfinity : cageLimit;
        if (allowed != farthestRoom || minimum != minimumX) StopWalking();
        farthestRoom = allowed;
        minimumX = minimum;
        effects.Apply(puzzles);

        Vector3 local = dungeon.InverseTransformPoint(body.position);
        if (navigation.Room(local.x) > farthestRoom || local.x < minimumX)
            body.position = OnFloor(navigation.Restrict(new Vector2(local.x, local.z), farthestRoom, minimumX));

        bool showNext = stage + 1 < landmarks.Length && (stage < 3 || puzzles[stage - 3].Solved);
        bool blockedGate = stage == 3 && !puzzles[0].Solved;
        guide.enabled = showNext || blockedGate;
        if (showNext) guide.transform.position = OnFloor(landmarks[stage + 1]) + Vector3.up * .32f;
        else if (blockedGate) guide.transform.position = Part("Skeleton").position + dungeon.TransformVector(new Vector3(2f, .8f, 1.1f));
    }

    void Update()
    {
        if (!IsRunning || finishing || !GroundMover.Pressed || pointerOverNarration()) return;
        Ray ray = sceneCamera.ScreenPointToRay(GroundMover.Pointer);
        RaycastHit chosen = default;
        float nearest = float.PositiveInfinity;
        foreach (var floor in floors)
        {
            if (!floor || !floor.Raycast(ray, out var hit, nearest)) continue;
            chosen = hit;
            nearest = hit.distance;
        }
        if (float.IsPositiveInfinity(nearest)) return;
        Plan(chosen.point);
    }

    void FixedUpdate()
    {
        if (!IsRunning || playerPath.Count == 0) return;
        Vector3 next = playerPath.Peek();
        Vector3 position = Vector3.MoveTowards(body.position, next, (finishing ? 6.4f : 10f) * Time.fixedDeltaTime);
        body.MovePosition(position);
        if ((position - next).sqrMagnitude < .0004f) playerPath.Dequeue();
    }

    void Plan(Vector3 point)
    {
        Vector3 local = dungeon.InverseTransformPoint(body.position);
        Vector3 target = dungeon.InverseTransformPoint(point);
        playerPath.Clear();
        foreach (var node in navigation.Route(new Vector2(local.x, local.z), new Vector2(target.x, target.z),
                     farthestRoom, minimumX))
            playerPath.Enqueue(OnFloor(node));
    }

    internal void StopWalking() => playerPath.Clear();

    internal void Animate(float delta)
    {
        if (!IsRunning) return;
        effects.Animate(delta);
        Vector3 avatar = scenePlayer.transform.position;
        bool frameCage = stage == 4 && !guide.enabled;
        Vector3 focus = frameCage ? Vector3.Lerp(avatar, effects.CageFocus, .24f) : avatar;
        stageCameraFocus = Vector3.Lerp(stageCameraFocus, focus + framingOffset,
            1 - Mathf.Exp(-5 * delta));
        sceneCamera.transform.position = stageCameraFocus + cameraOffset;

        Vector3 localAvatar = dungeon.InverseTransformPoint(avatar);
        Vector3 towardCamera = dungeon.InverseTransformDirection(-sceneCamera.transform.forward);
        Vector3 shoulder = sceneCamera.transform.right * .32f;
        foreach (var wall in walls)
        {
            if (!wall.Renderer || !wall.Collider) continue;
            wall.Renderer.forceRenderingOff = wall.IsOnCameraSide(localAvatar, towardCamera) &&
                (Obscures(wall.Collider, avatar) ||
                    (Obscures(wall.Collider, avatar + shoulder) &&
                     Obscures(wall.Collider, avatar - shoulder)));
        }
    }

    bool Obscures(Collider wall, Vector3 point)
    {
        Vector3 screen = sceneCamera.WorldToScreenPoint(point);
        if (screen.z <= 0) return false;
        Ray ray = sceneCamera.ScreenPointToRay(screen);
        float depth = Vector3.Dot(point - ray.origin, ray.direction) - .20f;
        return wall.Raycast(ray, out _, depth);
    }

    void OnDisable()
    {
        foreach (var wall in walls)
            if (wall.Renderer) wall.Renderer.forceRenderingOff = false;
    }

    void OnDestroy()
    {
        effects?.Dispose();
        if (dividedWall)
        {
            dividedWall.sharedMesh = originalWallMesh;
            if (dividedWall.TryGetComponent<MeshCollider>(out var collider))
                collider.sharedMesh = originalWallMesh;
        }
        if (rearWallObject) Destroy(rearWallObject);
        if (frontWallMesh) Destroy(frontWallMesh);
        if (backWallMesh) Destroy(backWallMesh);
    }

    internal IEnumerator Finish()
    {
        finishing = true;
        guide.enabled = false;
        StopWalking();
        yield return new WaitForSeconds(1.05f);
        var basePoint = dungeon.TransformPoint(new Vector3(stairsEntrance + .65f, floorHeight, 0));
        Plan(basePoint);
        while (playerPath.Count > 0) yield return null;

        var bounds = BoundsOf(stairs.GetComponent<MeshFilter>());
        var treads = new List<Vector3>();
        int landing = -1;
        float high = float.NegativeInfinity;
        for (float x = stairsEntrance - .28f; x >= bounds.min.x + .18f; x -= .24f)
        {
            Vector3 above = dungeon.TransformPoint(new Vector3(x, bounds.max.y + 2, bounds.center.z));
            if (!stairs.Raycast(new Ray(above, -dungeon.up), out var hit, bounds.size.y + 4)) continue;
            float elevation = dungeon.InverseTransformPoint(hit.point).y;
            if (elevation >= high - .04f) landing = treads.Count;
            high = Mathf.Max(high, elevation);
            treads.Add(hit.point + dungeon.up * playerHeight);
        }
        for (int i = 0; i <= landing; i++) playerPath.Enqueue(treads[i]);
        while (playerPath.Count > 0) yield return null;
        yield return new WaitForSeconds(.45f);
    }

    Vector3 OnFloor(Vector2 point) => dungeon.TransformPoint(new Vector3(point.x, floorHeight, point.y)) +
        dungeon.up * playerHeight;

    Transform Part(string name) => dungeon.Find(name);

    MeshCollider AttachCollider(string name) => AttachCollider(Part(name).GetComponent<MeshFilter>());

    static MeshCollider AttachCollider(MeshFilter mesh)
    {
        var shape = mesh.GetComponent<MeshCollider>();
        if (!shape) shape = mesh.gameObject.AddComponent<MeshCollider>();
        shape.sharedMesh = mesh.sharedMesh;
        return shape;
    }

    Bounds BoundsOf(MeshFilter filter)
    {
        Bounds source = filter.sharedMesh.bounds;
        var matrix = dungeon.worldToLocalMatrix * filter.transform.localToWorldMatrix;
        var result = new Bounds(matrix.MultiplyPoint3x4(source.center), Vector3.zero);
        for (int i = 0; i < 8; i++)
            result.Encapsulate(matrix.MultiplyPoint3x4(new Vector3((i & 1) == 0 ? source.min.x : source.max.x,
                (i & 2) == 0 ? source.min.y : source.max.y, (i & 4) == 0 ? source.min.z : source.max.z)));
        return result;
    }
}
