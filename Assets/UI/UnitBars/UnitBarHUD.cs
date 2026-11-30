using System.Collections.Generic;
using Unity.Collections;
using Unity.Entities;
using Unity.Transforms;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Each player's bars over their head, the "ink slab", in screen space so the numbers stay sharp. One group per player
/// entity, so any number of players:
/// - a row of shields, only while there are any: the barrier as a silver bar its share of max health long, and a
///   diamond per Refraction charge (NetUnitBars, so every machine sees them);
/// - the health bar with "current / max" on it and marks every BarMarks step (thick ones and small ones between);
/// - the resource bar, coloured by its type (NetUnitBars.ResourceType), with its current value.
/// Anchored where the player's world health bar stick is (HealthBarUI), which HealthUISystem and ResourceUISystem hide
/// for players. Enemies' and companions' bars are a simpler version drawn in the world (UnitBar.shader). Layout and
/// colours are in UnitBars.uss.
/// </summary>
[RequireComponent(typeof(PanelRenderer))]
public class UnitBarHUD : MonoBehaviour
{
    const string GroupClass = "unit-bars", HiddenClass = "unit-bars--hidden", ShieldsEmptyClass = "unit-bars__shields--empty";
    const float FallbackHeight = 1.3f;  // Meters over a player's root (its capsule's centre) when it has no world health bar

    class Bar
    {
        public VisualElement Root, Fill;
        public Marks Marks;                 // Health bar only
        public bool ShowMax;                // "current / max" (health); else only the current value (resource)
        public Label Value;
        public int ShownCurrent = int.MinValue, ShownMax = int.MinValue;   // The numbers on it, so the text only changes when they do
    }

    class Group
    {
        public VisualElement Root, Shields, Barrier, Refractions;
        public Bar Health, Resource;
        public string ResourceClass;    // Colours the resource bar by its type, e.g. "unit-bar--mana"
        public bool Seen;
    }

    PanelRenderer _panelRenderer;
    VisualElement _layer;
    int _boundVersion = -1;
    readonly Dictionary<Entity, Group> _groups = new Dictionary<Entity, Group>();
    readonly List<Entity> _stale = new List<Entity>();
    World _queryWorld;
    EntityQuery _players;

    void OnEnable()
    {
        _panelRenderer = GetComponent<PanelRenderer>();
        _panelRenderer.RegisterUIReloadCallback(OnUIReload);
    }

    void OnDisable()
    {
        _panelRenderer.UnregisterUIReloadCallback(OnUIReload);
        _groups.Clear();
        _layer = null;
        _boundVersion = -1;
    }

    void OnUIReload(PanelRenderer panelRenderer, VisualElement root, int version)
    {
        if (_layer != null && version == _boundVersion) return;

        // The Panel Renderer's own container isn't part of the UXML; make it fill the screen
        root.style.position = Position.Absolute;
        root.style.left = 0;
        root.style.top = 0;
        root.style.right = 0;
        root.style.bottom = 0;

        // New tree: the old groups are gone with it
        _groups.Clear();
        _layer = root.Q<VisualElement>("unitBarsLayer");
        if (_layer == null)
            Debug.LogError("UnitBarHUD: no element named unitBarsLayer. Is UnitBars.uxml assigned as the Panel Renderer's Source Asset?", this);
        _boundVersion = version;
    }

    void LateUpdate()
    {
        var camera = Camera.main;
        var world = World.DefaultGameObjectInjectionWorld;
        if (_layer == null || _layer.panel == null || camera == null || world == null || !world.IsCreated) return;

        var entityManager = world.EntityManager;
        if (_queryWorld != world)
        {
            _players = entityManager.CreateEntityQuery(ComponentType.ReadOnly<Player>(), ComponentType.ReadOnly<Health>(), ComponentType.ReadOnly<LocalToWorld>());
            _queryWorld = world;
            foreach (var group in _groups.Values) group.Root.RemoveFromHierarchy();
            _groups.Clear();
        }

        foreach (var group in _groups.Values) group.Seen = false;
        using (var players = _players.ToEntityArray(Allocator.Temp))
        {
            foreach (var player in players)
            {
                if (!_groups.TryGetValue(player, out var group)) _groups[player] = group = CreateGroup();
                group.Seen = true;

                var bars = entityManager.HasComponent<NetUnitBars>(player) ? entityManager.GetComponentData<NetUnitBars>(player) : default;
                var health = entityManager.GetComponentData<Health>(player);
                SetBar(group.Health, health.CurrentValue, health.MaxValue);
                group.Health.Marks.SetMax(health.MaxValue);
                SetShields(group, bars.Barrier, health.MaxValue, bars.Refraction);

                bool hasResource = entityManager.HasComponent<Resource>(player);
                group.Resource.Root.style.display = hasResource ? DisplayStyle.Flex : DisplayStyle.None;
                if (hasResource)
                {
                    var resource = entityManager.GetComponentData<Resource>(player);
                    SetBar(group.Resource, resource.CurrentValue, resource.MaxValue);
                    SetResourceClass(group, bars.ResourceType);
                }

                // Where its world health bar would be, over its head (FallbackHeight over its root without one)
                var stick = entityManager.HasComponent<HealthBarUI>(player) ? entityManager.GetComponentData<HealthBarUI>(player).StickEntity : Entity.Null;
                Vector3 anchor = stick != Entity.Null && entityManager.HasComponent<LocalToWorld>(stick)
                    ? entityManager.GetComponentData<LocalToWorld>(stick).Position
                    : (Vector3)entityManager.GetComponentData<LocalToWorld>(player).Position + Vector3.up * FallbackHeight;
                // Hidden behind the camera, and during a Phantom Edge flurry (the player is unseen)
                bool unseen = entityManager.HasComponent<PhantomEdgeFlurry>(player) && entityManager.GetComponentData<PhantomEdgeFlurry>(player).Active;
                bool behindCamera = unseen || camera.WorldToViewportPoint(anchor).z < 0f;
                group.Root.EnableInClassList(HiddenClass, behindCamera);
                if (behindCamera) continue;
                Vector2 panelPosition = RuntimePanelUtils.CameraTransformWorldToPanel(_layer.panel, anchor, camera);
                group.Root.style.translate = new Translate(panelPosition.x, panelPosition.y);
            }
        }

        // Players that are gone (died, left)
        _stale.Clear();
        foreach (var (player, group) in _groups)
            if (!group.Seen) { group.Root.RemoveFromHierarchy(); _stale.Add(player); }
        foreach (var player in _stale) _groups.Remove(player);
    }

    Group CreateGroup()
    {
        var root = Element(_layer, GroupClass);
        var shields = Element(root, "unit-bars__shields");
        shields.AddToClassList(ShieldsEmptyClass);
        var group = new Group
        {
            Root = root,
            Shields = shields,
            Barrier = Element(shields, "unit-bars__barrier"),
            Refractions = Element(shields, "unit-bars__refractions"),
            Health = CreateBar(root, "unit-bar--health", marks: true),
            Resource = CreateBar(root, "unit-bar--resource", marks: false),
        };
        return group;
    }

    static VisualElement Element(VisualElement parent, string className)
    {
        var element = new VisualElement { pickingMode = PickingMode.Ignore };
        element.AddToClassList(className);
        parent.Add(element);
        return element;
    }

    // The frame, the fill with its band and hatching, the marks (health only) and the numbers
    static Bar CreateBar(VisualElement parent, string kindClass, bool marks)
    {
        var bar = new Bar { Root = Element(parent, "unit-bar"), ShowMax = marks };
        bar.Root.AddToClassList(kindClass);
        bar.Fill = Element(bar.Root, "unit-bar__fill");
        Element(bar.Fill, "unit-bar__band");
        var hatching = new Hatching { pickingMode = PickingMode.Ignore };
        hatching.AddToClassList("unit-bar__hatching");
        bar.Fill.Add(hatching);
        if (marks)
        {
            bar.Marks = new Marks { pickingMode = PickingMode.Ignore };
            bar.Marks.AddToClassList("unit-bar__marks");
            bar.Root.Add(bar.Marks);
        }
        bar.Value = new Label { pickingMode = PickingMode.Ignore };
        bar.Value.AddToClassList("unit-bar__value");
        bar.Root.Add(bar.Value);
        return bar;
    }

    // One class per resource type, swapped when the type changes (switching character)
    static void SetResourceClass(Group group, ResourceType type)
    {
        string resourceClass = "unit-bar--" + type.ToString().ToLowerInvariant();
        if (resourceClass == group.ResourceClass) return;
        if (group.ResourceClass != null) group.Resource.Root.RemoveFromClassList(group.ResourceClass);
        group.Resource.Root.AddToClassList(resourceClass);
        group.ResourceClass = resourceClass;
    }

    // The barrier as a share of max health, a diamond per Refraction charge; the row is gone while there are neither
    static void SetShields(Group group, float barrier, float maxHealth, int refraction)
    {
        bool hasBarrier = barrier > 0f && maxHealth > 0f;
        group.Shields.EnableInClassList(ShieldsEmptyClass, !hasBarrier && refraction <= 0);
        group.Barrier.style.display = hasBarrier ? DisplayStyle.Flex : DisplayStyle.None;
        if (hasBarrier) group.Barrier.style.width = Length.Percent(Mathf.Clamp01(barrier / maxHealth) * 100f);

        var diamonds = group.Refractions;
        while (diamonds.childCount < refraction) Element(diamonds, "unit-bars__refraction");
        while (diamonds.childCount > Mathf.Max(0, refraction)) diamonds.RemoveAt(diamonds.childCount - 1);
    }

    // "current / max" on the bar (only the current value without ShowMax). Rounded up, so a sliver left never reads 0.
    static void SetBar(Bar bar, float current, float max)
    {
        float fraction = max > 0f ? Mathf.Clamp01(current / max) : 0f;
        bar.Fill.style.width = Length.Percent(fraction * 100f);

        int shownCurrent = Mathf.CeilToInt(Mathf.Max(0f, current) - 0.001f);
        int shownMax = Mathf.CeilToInt(Mathf.Max(0f, max) - 0.001f);
        if (shownCurrent == bar.ShownCurrent && shownMax == bar.ShownMax) return;
        bar.ShownCurrent = shownCurrent;
        bar.ShownMax = shownMax;
        bar.Value.text = bar.ShowMax ? $"{shownCurrent} / {shownMax}" : shownCurrent.ToString();
    }

    /// <summary>
    /// The health marks over the whole bar, in the element's colour: thick ones every BarMarks.ThickStep across the
    /// full height, small ones between them over the lower part. Small ones closer than MinSmallSpacing are left out.
    /// </summary>
    class Marks : VisualElement
    {
        const float ThickWidth = 2.5f, SmallWidth = 1.5f, SmallHeight = 0.6f, SmallAlpha = 0.9f, MinSmallSpacing = 3f;
        float _max;

        public Marks() => generateVisualContent += Draw;

        public void SetMax(float max)
        {
            if (Mathf.Approximately(max, _max)) return;
            _max = max;
            MarkDirtyRepaint();
        }

        void Draw(MeshGenerationContext context)
        {
            float width = contentRect.width, height = contentRect.height;
            if (_max <= 0f || width <= 0f) return;
            float thick = BarMarks.ThickStep(_max), small = thick / BarMarks.SmallPerThick;
            var color = resolvedStyle.color;
            var painter = context.painter2D;

            if (width * small / _max >= MinSmallSpacing)
            {
                painter.strokeColor = new Color(color.r, color.g, color.b, color.a * SmallAlpha);
                painter.lineWidth = SmallWidth;
                painter.BeginPath();
                for (int i = 1; i * small < _max; i++)
                {
                    if (i % BarMarks.SmallPerThick == 0) continue;
                    float x = width * i * small / _max;
                    painter.MoveTo(new Vector2(x, height * (1f - SmallHeight)));
                    painter.LineTo(new Vector2(x, height));
                }
                painter.Stroke();
            }

            painter.strokeColor = color;
            painter.lineWidth = ThickWidth;
            painter.BeginPath();
            for (int i = 1; i * thick < _max; i++)
            {
                float x = width * i * thick / _max;
                painter.MoveTo(new Vector2(x, 0f));
                painter.LineTo(new Vector2(x, height));
            }
            painter.Stroke();
        }
    }

    /// <summary>Ink hatching: diagonal lines across the element in its colour, like the shadows in the world.</summary>
    class Hatching : VisualElement
    {
        const float Spacing = 6f, LineWidth = 1.2f;

        public Hatching() => generateVisualContent += Draw;

        void Draw(MeshGenerationContext context)
        {
            float width = contentRect.width, height = contentRect.height;
            if (width <= 0f || height <= 0f) return;
            var painter = context.painter2D;
            painter.strokeColor = resolvedStyle.color;
            painter.lineWidth = LineWidth;
            painter.BeginPath();
            for (float x = 0f; x < width + height; x += Spacing)
            {
                painter.MoveTo(new Vector2(x, height));
                painter.LineTo(new Vector2(x - height, 0f));
            }
            painter.Stroke();
        }
    }
}
