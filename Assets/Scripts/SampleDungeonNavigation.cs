using System.Collections.Generic;
using UnityEngine;

internal sealed class SampleDungeonNavigation
{
    readonly Rect[] rooms;
    readonly float[] portals;
    readonly List<Rect> furniture;

    public SampleDungeonNavigation(Rect[] rooms, float[] portals, List<Rect> furniture)
    {
        this.rooms = rooms;
        this.portals = portals;
        this.furniture = furniture;
    }

    public int Room(float x)
    {
        for (int i = 0; i < portals.Length; i++)
            if (x >= portals[i]) return i;
        return portals.Length;
    }

    public Vector2 Restrict(Vector2 point, int farthestRoom, float minimumX)
    {
        Rect bounds = rooms[Mathf.Min(Room(point.x), farthestRoom)];
        float x = Mathf.Clamp(point.x, Mathf.Max(bounds.xMin + .12f, minimumX), bounds.xMax - .12f);
        return new Vector2(x, Mathf.Clamp(point.y, bounds.yMin, bounds.yMax));
    }

    public IEnumerable<Vector2> Route(Vector2 start, Vector2 target, int farthestRoom, float minimumX)
    {
        start = Restrict(start, farthestRoom, minimumX);
        target = Restrict(target, farthestRoom, minimumX);
        int current = Room(start.x);
        int goal = Room(target.x);
        var points = new List<Vector2>();
        while (current != goal)
        {
            int direction = goal > current ? 1 : -1;
            float edge = portals[Mathf.Min(current, current + direction)];
            Vector2 near = new(edge + direction * 1.05f, 0);
            Vector2 far = new(edge - direction * 1.05f, 0);
            if (!RouteRoom(current, start, near, minimumX, points)) return points;
            points.Add(far);
            start = far;
            current += direction;
        }

        RouteRoom(goal, start, target, minimumX, points);
        return points;
    }

    bool RouteRoom(int room, Vector2 start, Vector2 target, float minimumX, List<Vector2> output)
    {
        Rect area = rooms[room];
        area.xMin = Mathf.Max(area.xMin, minimumX);
        var obstacles = furniture.FindAll(rect => area.Overlaps(rect));
        foreach (var rect in obstacles)
        {
            if (!rect.Contains(target)) continue;
            var sides = new[]
            {
                new Vector2(rect.xMin - .18f, target.y), new Vector2(rect.xMax + .18f, target.y),
                new Vector2(target.x, rect.yMin - .18f), new Vector2(target.x, rect.yMax + .18f)
            };
            float closest = float.PositiveInfinity;
            Vector2 resolved = start;
            foreach (var side in sides)
            {
                if (!area.Contains(side) || obstacles.Exists(box => box.Contains(side))) continue;
                float distance = (side - target).sqrMagnitude;
                if (distance >= closest) continue;
                resolved = side;
                closest = distance;
            }
            target = resolved;
        }

        var nodes = new List<Vector2> { start, target };
        foreach (var rect in obstacles)
        {
            AddCorner(rect.xMin - .14f, rect.yMin - .14f);
            AddCorner(rect.xMin - .14f, rect.yMax + .14f);
            AddCorner(rect.xMax + .14f, rect.yMin - .14f);
            AddCorner(rect.xMax + .14f, rect.yMax + .14f);
        }

        void AddCorner(float x, float y)
        {
            var point = new Vector2(x, y);
            if (area.Contains(point) && !obstacles.Exists(box => box.Contains(point))) nodes.Add(point);
        }

        var distanceTo = new float[nodes.Count];
        var previous = new int[nodes.Count];
        var visited = new bool[nodes.Count];
        for (int i = 0; i < nodes.Count; i++)
        {
            distanceTo[i] = float.PositiveInfinity;
            previous[i] = -1;
        }
        distanceTo[0] = 0;

        for (int i = 0; i < nodes.Count; i++)
        {
            int near = -1;
            float best = float.PositiveInfinity;
            for (int j = 0; j < nodes.Count; j++)
            {
                if (visited[j] || distanceTo[j] >= best) continue;
                near = j;
                best = distanceTo[j];
            }
            if (near < 0 || near == 1) break;
            visited[near] = true;
            for (int j = 1; j < nodes.Count; j++)
            {
                if (visited[j]) continue;
                Vector2 a = nodes[near], b = nodes[j];
                if (obstacles.Exists(box => CutsAcross(box, a, b))) continue;
                float distance = best + Vector2.Distance(a, b);
                if (distance >= distanceTo[j]) continue;
                distanceTo[j] = distance;
                previous[j] = near;
            }
        }

        if (previous[1] < 0) return false;
        int insertion = output.Count;
        for (int i = 1; i > 0; i = previous[i]) output.Insert(insertion, nodes[i]);
        return true;
    }

    static bool CutsAcross(Rect rectangle, Vector2 a, Vector2 b)
    {
        // Several effects move props while the old player position is interpolating.
        // A path may leave a collider it already touches.
        if (rectangle.Contains(a)) return false;
        Vector2 delta = b - a;
        float start = 0, end = 1;
        return OverlapsAxis(rectangle.xMin, rectangle.xMax, a.x, delta.x, ref start, ref end) &&
            OverlapsAxis(rectangle.yMin, rectangle.yMax, a.y, delta.y, ref start, ref end);
    }

    static bool OverlapsAxis(float min, float max, float origin, float delta, ref float start, ref float end)
    {
        if (Mathf.Abs(delta) < .0001f) return origin > min && origin < max;
        float first = (min - origin) / delta, second = (max - origin) / delta;
        start = Mathf.Max(start, Mathf.Min(first, second));
        end = Mathf.Min(end, Mathf.Max(first, second));
        return end > start;
    }
}
