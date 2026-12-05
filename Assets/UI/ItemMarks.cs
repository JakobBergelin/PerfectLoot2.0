using System;
using Equipment;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// An item copy's marks (Item.Favorite and Item.Tags) as UI: a star and the element icons (GameIcons.DamageType). Shown
/// read-only next to items, or as toggles that change the copy in the account's item database. Styled by the panel's
/// own USS through the item-mark classes.
/// </summary>
public static class ItemMarks
{
    public const string MarkClass = "item-mark";
    public const string MarkOffClass = "item-mark--off";
    public const string StarClass = "item-mark--star";

    static readonly Color StarColor = new Color32(255, 211, 74, 255);
    static readonly Color StarOffColor = new Color32(120, 125, 138, 255);

    /// <summary>The tag's element icon.</summary>
    public static Sprite Icon(ItemTag tag) => Enum.TryParse(tag.ToString(), out DamageType type) ? GameIcons.DamageType(type) : null;

    /// <summary>Adds the star (when favorite) and the copy's tag icons to the container, read-only.</summary>
    public static void AddShown(VisualElement container, Item item)
    {
        if (item == null) return;
        if (item.Favorite) container.Add(Star(true));
        foreach (var tag in ItemTags.All)
            if ((item.Tags & tag) != 0) container.Add(TagIcon(tag, true));
    }

    /// <summary>
    /// Adds a star toggle and a toggle per tag for the copy; clicking one changes it in the database (which raises
    /// ItemChanged, so the panel redraws).
    /// </summary>
    public static void AddToggles(VisualElement container, Item item)
    {
        var database = AccountManager.Instance != null ? AccountManager.Instance.Items : null;
        if (item == null || database == null) return;

        var star = Star(item.Favorite);
        Clickable(star, () => database.SetFavorite(item.Guid, !item.Favorite));
        container.Add(star);
        foreach (var tag in ItemTags.All)
        {
            var icon = TagIcon(tag, (item.Tags & tag) != 0);
            var value = tag;
            Clickable(icon, () => database.SetTags(item.Guid, item.Tags ^ value));
            container.Add(icon);
        }
    }

    /// <summary>A star, filled gold when on, a grey outline when off.</summary>
    public static VisualElement Star(bool on)
    {
        var star = new VisualElement { pickingMode = PickingMode.Ignore };
        star.AddToClassList(MarkClass);
        star.AddToClassList(StarClass);
        star.EnableInClassList(MarkOffClass, !on);
        star.generateVisualContent += context => DrawStar(context, on);
        return star;
    }

    public static VisualElement TagIcon(ItemTag tag, bool on)
    {
        var icon = new VisualElement { pickingMode = PickingMode.Ignore };
        icon.AddToClassList(MarkClass);
        icon.EnableInClassList(MarkOffClass, !on);
        var sprite = Icon(tag);
        if (sprite != null) icon.style.backgroundImage = new StyleBackground(sprite);
        icon.tooltip = tag.ToString();
        return icon;
    }

    // ---------- Drawn icons (buttons and tokens) ----------

    static readonly Color Ink = new Color32(18, 12, 22, 255);           // The comic outline color (#120C16)
    static readonly Color CoinFace = new Color32(28, 24, 36, 255);

    /// <summary>A trash bin in the given color: the salvage button's icon.</summary>
    public static VisualElement Trash(Color color) => Drawn("icon-trash", (painter, rect) =>
    {
        float w = rect.width, h = rect.height, line = Mathf.Max(1.5f, w * 0.09f);
        painter.strokeColor = color;
        painter.fillColor = color;
        painter.lineWidth = line;
        painter.lineCap = LineCap.Round;
        painter.lineJoin = LineJoin.Round;
        // Lid with its handle
        Line(painter, rect.x + w * 0.12f, rect.y + h * 0.24f, rect.x + w * 0.88f, rect.y + h * 0.24f);
        painter.BeginPath();
        painter.MoveTo(new Vector2(rect.x + w * 0.38f, rect.y + h * 0.22f));
        painter.LineTo(new Vector2(rect.x + w * 0.38f, rect.y + h * 0.1f));
        painter.LineTo(new Vector2(rect.x + w * 0.62f, rect.y + h * 0.1f));
        painter.LineTo(new Vector2(rect.x + w * 0.62f, rect.y + h * 0.22f));
        painter.Stroke();
        // Bin, narrower at the bottom, with two ribs
        painter.BeginPath();
        painter.MoveTo(new Vector2(rect.x + w * 0.2f, rect.y + h * 0.34f));
        painter.LineTo(new Vector2(rect.x + w * 0.27f, rect.y + h * 0.9f));
        painter.LineTo(new Vector2(rect.x + w * 0.73f, rect.y + h * 0.9f));
        painter.LineTo(new Vector2(rect.x + w * 0.8f, rect.y + h * 0.34f));
        painter.Stroke();
        Line(painter, rect.x + w * 0.42f, rect.y + h * 0.44f, rect.x + w * 0.43f, rect.y + h * 0.78f);
        Line(painter, rect.x + w * 0.58f, rect.y + h * 0.44f, rect.x + w * 0.57f, rect.y + h * 0.78f);
    });

    /// <summary>A padlock in the given color: a slot not bought yet.</summary>
    public static VisualElement Lock(Color color) => Drawn("icon-lock", (painter, rect) =>
    {
        float w = rect.width, h = rect.height;
        painter.strokeColor = color;
        painter.lineWidth = Mathf.Max(2f, w * 0.11f);
        painter.lineCap = LineCap.Round;
        // Shackle
        painter.BeginPath();
        painter.MoveTo(new Vector2(rect.x + w * 0.3f, rect.y + h * 0.48f));
        painter.LineTo(new Vector2(rect.x + w * 0.3f, rect.y + h * 0.32f));
        painter.Arc(new Vector2(rect.x + w * 0.5f, rect.y + h * 0.32f), w * 0.2f, 180f, 360f);
        painter.LineTo(new Vector2(rect.x + w * 0.7f, rect.y + h * 0.48f));
        painter.Stroke();
        // Body and keyhole
        painter.fillColor = color;
        painter.BeginPath();
        RoundedRect(painter, new Rect(rect.x + w * 0.16f, rect.y + h * 0.46f, w * 0.68f, h * 0.46f), w * 0.08f);
        painter.Fill();
        painter.fillColor = Ink;
        painter.BeginPath();
        painter.Arc(new Vector2(rect.x + w * 0.5f, rect.y + h * 0.64f), w * 0.07f, 0f, 360f);
        painter.Fill();
        painter.BeginPath();
        painter.MoveTo(new Vector2(rect.x + w * 0.47f, rect.y + h * 0.66f));
        painter.LineTo(new Vector2(rect.x + w * 0.53f, rect.y + h * 0.66f));
        painter.LineTo(new Vector2(rect.x + w * 0.55f, rect.y + h * 0.8f));
        painter.LineTo(new Vector2(rect.x + w * 0.45f, rect.y + h * 0.8f));
        painter.ClosePath();
        painter.Fill();
    });

    /// <summary>
    /// A token of one item kind and rarity: a coin with the item's icon on its face and a rim in the rarity's color, so
    /// each kind and rarity's tokens look like their own currency.
    /// </summary>
    public static VisualElement Token(ItemKey key)
    {
        var rim = RarityColors.Get(key.Rarity) ?? Color.white;
        var coin = Drawn("icon-token", (painter, rect) =>
        {
            float radius = Mathf.Min(rect.width, rect.height) * 0.5f;
            var center = rect.center;
            painter.fillColor = Ink;
            painter.BeginPath();
            painter.Arc(center, radius, 0f, 360f);
            painter.Fill();
            painter.fillColor = rim;
            painter.BeginPath();
            painter.Arc(center, radius * 0.86f, 0f, 360f);
            painter.Fill();
            painter.fillColor = CoinFace;
            painter.BeginPath();
            painter.Arc(center, radius * 0.66f, 0f, 360f);
            painter.Fill();
            // Notches around the rim, like a minted edge
            painter.strokeColor = Ink;
            painter.lineWidth = Mathf.Max(1f, radius * 0.07f);
            for (int i = 0; i < 12; i++)
            {
                var direction = new Vector2(Mathf.Cos(i * Mathf.PI / 6f), Mathf.Sin(i * Mathf.PI / 6f));
                Line(painter, center + direction * radius * 0.72f, center + direction * radius * 0.84f);
            }
        });
        coin.tooltip = $"{key.BaseItem.Name} {key.Rarity} tokens";
        var face = new VisualElement { pickingMode = PickingMode.Ignore };
        face.AddToClassList("icon-token__face");
        if (key.BaseItem.Icon != null) face.style.backgroundImage = new StyleBackground(key.BaseItem.Icon);
        coin.Add(face);
        return coin;
    }

    static VisualElement Drawn(string className, Action<Painter2D, Rect> draw)
    {
        var element = new VisualElement { pickingMode = PickingMode.Ignore };
        element.AddToClassList("icon");
        element.AddToClassList(className);
        element.generateVisualContent += context =>
        {
            var rect = context.visualElement.contentRect;
            if (rect.width > 0f && rect.height > 0f) draw(context.painter2D, rect);
        };
        return element;
    }

    static void Line(Painter2D painter, float x1, float y1, float x2, float y2) => Line(painter, new Vector2(x1, y1), new Vector2(x2, y2));

    static void Line(Painter2D painter, Vector2 from, Vector2 to)
    {
        painter.BeginPath();
        painter.MoveTo(from);
        painter.LineTo(to);
        painter.Stroke();
    }

    static void RoundedRect(Painter2D painter, Rect rect, float radius)
    {
        painter.MoveTo(new Vector2(rect.xMin + radius, rect.yMin));
        painter.ArcTo(new Vector2(rect.xMax, rect.yMin), new Vector2(rect.xMax, rect.yMax), radius);
        painter.ArcTo(new Vector2(rect.xMax, rect.yMax), new Vector2(rect.xMin, rect.yMax), radius);
        painter.ArcTo(new Vector2(rect.xMin, rect.yMax), new Vector2(rect.xMin, rect.yMin), radius);
        painter.ArcTo(new Vector2(rect.xMin, rect.yMin), new Vector2(rect.xMax, rect.yMin), radius);
        painter.ClosePath();
    }

    static void Clickable(VisualElement element, Action onClick)
    {
        element.pickingMode = PickingMode.Position;
        element.RegisterCallback<ClickEvent>(evt =>
        {
            onClick();
            evt.StopPropagation();     // Not the row or card it sits on
        });
        UiNav.Clickable(element, onClick);
    }

    // Five points, inner radius 0.45 of the outer, point up
    static void DrawStar(MeshGenerationContext context, bool on)
    {
        var rect = context.visualElement.contentRect;
        float outer = Mathf.Min(rect.width, rect.height) * 0.5f;
        if (outer <= 0f) return;
        var center = rect.center;
        var painter = context.painter2D;
        painter.BeginPath();
        for (int i = 0; i < 10; i++)
        {
            float radius = i % 2 == 0 ? outer : outer * 0.45f;
            float angle = Mathf.PI * (i / 5f) - Mathf.PI / 2f;
            var point = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
            if (i == 0) painter.MoveTo(point);
            else painter.LineTo(point);
        }
        painter.ClosePath();
        if (on)
        {
            painter.fillColor = StarColor;
            painter.Fill();
        }
        else
        {
            painter.strokeColor = StarOffColor;
            painter.lineWidth = 1.5f;
            painter.Stroke();
        }
    }
}
