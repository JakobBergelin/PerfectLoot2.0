using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Keeps a floating tooltip on the screen. Each window places its tooltip next to what it describes; whenever the
/// tooltip moves or changes size, this slides it back inside when an edge sticks out. It uses style.translate, so the
/// window's own left, top, right and bottom stay as the window set them.
/// </summary>
public static class TooltipBounds
{
    public const float DefaultMargin = 8f;
    const string BoundClass = "tooltip-bounds";

    /// <summary>Once per tooltip element; calling it again for the same element does nothing.</summary>
    public static void KeepOnScreen(VisualElement tooltip, float margin = DefaultMargin)
    {
        if (tooltip == null || tooltip.ClassListContains(BoundClass)) return;
        tooltip.AddToClassList(BoundClass);
        tooltip.RegisterCallback<GeometryChangedEvent>(_ => Clamp(tooltip, margin));
    }

    static void Clamp(VisualElement tooltip, float margin)
    {
        if (tooltip.parent == null || tooltip.panel == null) return;
        var screen = tooltip.panel.visualTree.layout;
        var layout = tooltip.layout;
        // Where it sits on the screen without the slide (translate isn't part of layout)
        var origin = tooltip.parent.worldBound.position + layout.position;
        float x = Offset(origin.x, layout.width, screen.width, margin);
        float y = Offset(origin.y, layout.height, screen.height, margin);

        var current = tooltip.resolvedStyle.translate;
        if (Mathf.Abs(current.x - x) > 0.5f || Mathf.Abs(current.y - y) > 0.5f)
            tooltip.style.translate = new Translate(x, y);
    }

    // How far to move so start..start+size fits in margin..space-margin; the start edge wins when it can't fit
    static float Offset(float start, float size, float space, float margin) =>
        Mathf.Max(margin, Mathf.Min(start, space - margin - size)) - start;
}
