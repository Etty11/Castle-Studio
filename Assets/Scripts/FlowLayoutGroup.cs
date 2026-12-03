using UnityEngine;
using UnityEngine.UI;

[AddComponentMenu("Layout/Narrative Flow Layout")]
public sealed class FlowLayoutGroup : LayoutGroup
{
    [SerializeField, Min(0)] float lineSpacing = 6;
    float contentHeight;

    public override void CalculateLayoutInputHorizontal()
    {
        base.CalculateLayoutInputHorizontal();
        SetLayoutInputForAxis(padding.horizontal, -1, padding.horizontal, 1, 0);
    }

    public override void CalculateLayoutInputVertical()
    {
        Arrange(false);
        SetLayoutInputForAxis(contentHeight, -1, contentHeight, -1, 1);
    }

    public override void SetLayoutHorizontal() => Arrange(true);
    public override void SetLayoutVertical() => Arrange(true);

    void Arrange(bool place)
    {
        float available = Mathf.Max(0, rectTransform.rect.width - padding.horizontal);
        float x = 0, y = padding.top, height = 0;
        for (int i = 0; i < rectChildren.Count;)
        {
            int end = i + 1;
            var first = rectChildren[i].GetComponent<WordItemView>();
            if (first)
                while (end < rectChildren.Count &&
                       rectChildren[end].TryGetComponent<WordItemView>(out var word) &&
                       (word.LeadingSpace == 0 || (first.LineGroup != null && word.LineGroup == first.LineGroup))) end++;

            float leading = first ? first.LeadingSpace : 0;
            float width = LayoutUtility.GetPreferredWidth(rectChildren[i]);
            for (int j = i + 1; j < end; j++)
                width += rectChildren[j].GetComponent<WordItemView>().LeadingSpace +
                         LayoutUtility.GetPreferredWidth(rectChildren[j]);
            if (x > 0 && x + leading + width > available)
            {
                y += height + lineSpacing;
                x = height = 0;
            }

            for (int j = i; j < end; j++)
            {
                var child = rectChildren[j];
                if (x > 0 && child.TryGetComponent<WordItemView>(out var word)) x += word.LeadingSpace;
                float w = LayoutUtility.GetPreferredWidth(child);
                float h = LayoutUtility.GetPreferredHeight(child);
                if (place)
                {
                    SetChildAlongAxis(child, 0, x + padding.left, w);
                    SetChildAlongAxis(child, 1, y, h);
                }
                x += w;
                height = Mathf.Max(height, h);
            }
            i = end;
        }
        contentHeight = y + height + padding.bottom;
    }
}
