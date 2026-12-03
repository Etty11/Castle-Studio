using UnityEngine;
using UnityEngine.UI;

public sealed class NarrativeFrameGraphic : MaskableGraphic
{
    [SerializeField] bool dashed;
    [SerializeField] bool grain;
    [SerializeField] Color fill;
    [SerializeField] float thickness = 1;
    bool restoreMark;

    public void Configure(Color surface, Color edge, bool drawDashes = false, bool drawGrain = false, float edgeWidth = 1)
    {
        fill = surface;
        color = edge;
        dashed = drawDashes;
        grain = drawGrain;
        thickness = edgeWidth;
        raycastTarget = false;
        SetVerticesDirty();
    }

    public void ShowRestoreMark(bool visible)
    {
        if (restoreMark == visible) return;
        restoreMark = visible;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Rect r = GetPixelAdjustedRect();
        Add(mesh, r, fill);
        if (restoreMark)
        {
            Vector2 center = new(r.xMin + 12, r.center.y);
            Vector2 previous = center;
            for (int i = 0; i <= 16; i++)
            {
                float angle = (214 + 298f * i / 16) * Mathf.Deg2Rad;
                Vector2 radial = new(Mathf.Cos(angle), Mathf.Sin(angle));
                Vector2 next = center + radial * 5.2f;
                if (i > 0) Stroke(mesh, previous, next, NarrativeUiFactory.MutedInk);
                previous = next;
                if (i != 16) continue;
                Vector2 tangent = new(-radial.y, radial.x);
                Stroke(mesh, next, next - tangent * 4 + radial * 2.8f, NarrativeUiFactory.MutedInk);
                Stroke(mesh, next, next - tangent * 4 - radial * 2.8f, NarrativeUiFactory.MutedInk);
            }
        }
        if (grain)
        {
            float opacity = fill.a > 0 ? 1 : .28f;
            for (int i = 0; i < 32; i++)
            {
                float y = Mathf.Repeat(i * .618034f, 1) * r.height;
                float x = Mathf.Repeat(i * .41349f, 1) * r.width * .35f;
                float width = (r.width - x) * (.42f + .56f * Mathf.Repeat(i * .32137f, 1));
                var tint = i % 2 == 0 ? new Color(.93f, .66f, .36f, .045f * opacity) : new Color(0, 0, 0, .13f * opacity);
                Add(mesh, new Rect(r.x + x, r.y + y, width, i % 4 == 0 ? 2 : 1), tint);
            }
        }
        Edge(mesh, r.xMin, r.yMin, r.width, false);
        Edge(mesh, r.xMin, r.yMax - thickness, r.width, false);
        Edge(mesh, r.xMin, r.yMin, r.height, true);
        Edge(mesh, r.xMax - thickness, r.yMin, r.height, true);
    }

    void Edge(VertexHelper mesh, float x, float y, float length, bool vertical)
    {
        float step = dashed ? 9 : Mathf.Max(1, length);
        for (float offset = 0; offset < length; offset += step)
        {
            float size = Mathf.Min(length - offset, dashed ? 5 : length);
            Add(mesh, vertical ? new Rect(x, y + offset, thickness, size) :
                new Rect(x + offset, y, size, thickness), color);
        }
    }

    static void Stroke(VertexHelper mesh, Vector2 start, Vector2 end, Color tint)
    {
        Vector2 direction = (end - start).normalized;
        Vector2 normal = new Vector2(-direction.y, direction.x) * .75f;
        int i = mesh.currentVertCount;
        mesh.AddVert(start - normal, tint, Vector2.zero);
        mesh.AddVert(start + normal, tint, Vector2.zero);
        mesh.AddVert(end + normal, tint, Vector2.zero);
        mesh.AddVert(end - normal, tint, Vector2.zero);
        mesh.AddTriangle(i, i + 1, i + 2);
        mesh.AddTriangle(i + 2, i + 3, i);
    }

    static void Add(VertexHelper mesh, Rect rect, Color tint)
    {
        if (tint.a <= 0) return;
        int i = mesh.currentVertCount;
        mesh.AddVert(new Vector2(rect.xMin, rect.yMin), tint, Vector2.zero);
        mesh.AddVert(new Vector2(rect.xMin, rect.yMax), tint, Vector2.zero);
        mesh.AddVert(new Vector2(rect.xMax, rect.yMax), tint, Vector2.zero);
        mesh.AddVert(new Vector2(rect.xMax, rect.yMin), tint, Vector2.zero);
        mesh.AddTriangle(i, i + 1, i + 2);
        mesh.AddTriangle(i + 2, i + 3, i);
    }
}
