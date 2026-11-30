using UnityEngine;
using UnityEngine.VFX;

/// <summary>An effect that spans two points and is moved by its ends (VfxManager.SetEnds), every frame it's shown.</summary>
public interface IVfxEnds
{
    void SetEnds(Vector3 from, Vector3 to);
}

/// <summary>
/// Root of a pooled effect prefab. On release its particles stop emitting (particle systems and VFX graphs) and the
/// HideOnRelease renderers (a fireball's core, a tornado's funnel) disappear at once; after Linger seconds, when the last
/// particles have faded, it goes back to the pool. Its lights (a fireball's glow) flare up as it starts and fade out
/// over LightFade once it's released or its flash is over; VfxManager turns them off when too many are lit.
/// </summary>
public class VfxInstance : MonoBehaviour
{
    [Min(0f)] public float Linger = 1f;
    public Renderer[] HideOnRelease = new Renderer[0];
    [Tooltip("Lights that light up what's around the effect (flat comic pools in PerfectLoot/Comic)")]
    public Light[] Lights = new Light[0];
    [Tooltip("Seconds the lights take to fade out once the effect is released")]
    [Min(0.01f)] public float LightFade = 0.25f;
    [Tooltip("Above 0: the lights only flash for this many seconds (an impact), then fade")]
    [Min(0f)] public float LightFlash;
    [Tooltip("A mark it leaves on the ground as it starts (scorch, frost): a decal material (GroundDecals)")]
    public Material GroundMark;
    [Min(0f)] public float GroundMarkSize = 3f;
    [Tooltip("Seconds the mark stays, then the seconds it takes to fade")]
    public Vector2 GroundMarkLife = new Vector2(6f, 3f);
    [Header("Skill graphs (SkillGraphBuilder)")]
    [Tooltip("The radius in meters its graphs draw (Size) until VfxManager sizes it")]
    [Min(0f)] public float DefaultSize = 1f;
    [Tooltip("The element its graphs draw (Element) until VfxManager sets the one its hits really deal")]
    public DamageType DefaultElement = DamageType.Physical;
    [Tooltip("VfxManager.Scale and ScaleUniform only set Size (its graphs and Sized Parts follow it), never this transform")]
    public bool SizeOnly;
    [Tooltip("Meshes recolored to its element: their material for each DamageType (Cold, Fire, Physical, Poison, Lightning)")]
    public ElementPart[] ElementParts = new ElementPart[0];
    [Tooltip("Parts sized to Size: sideways by Size / DefaultSize, upward by its square root (a tornado's funnel)")]
    public Transform[] SizedParts = new Transform[0];

    /// <summary>A mesh recolored to the effect's element (VfxInstance.ElementParts).</summary>
    [System.Serializable]
    public class ElementPart
    {
        public Renderer Renderer;
        [Tooltip("Indexed by DamageType")]
        public Material[] Materials = new Material[5];
    }

    /// <summary>The radius in meters its graphs draw (their Size input); VfxManager.Scale and ScaleUniform set it.</summary>
    [System.NonSerialized] public float Size;
    /// <summary>The element its graphs draw (their Element input); VfxManager.SetElement sets it.</summary>
    [System.NonSerialized] public DamageType Element;

    ParticleSystem[] _systems;
    VisualEffect[] _graphs;
    float[] _intensities;
    Vector3[] _sizedScales;
    float _startedAt, _fadeFrom = -1f;
    bool _lightsAllowed = true;
    int _shownElement = -1;
    float _shownSize = -1f;

    public bool HasLights => Lights.Length > 0;

    void Find()
    {
        _systems ??= GetComponentsInChildren<ParticleSystem>(true);
        _graphs ??= GetComponentsInChildren<VisualEffect>(true);
        if (_intensities == null)
        {
            _intensities = new float[Lights.Length];
            for (int i = 0; i < Lights.Length; i++) _intensities[i] = Lights[i].intensity;
        }
        if (_sizedScales == null)
        {
            _sizedScales = new Vector3[SizedParts.Length];
            for (int i = 0; i < SizedParts.Length; i++) _sizedScales[i] = SizedParts[i] != null ? SizedParts[i].localScale : Vector3.one;
        }
    }

    public void Begin()
    {
        Find();
        Size = DefaultSize;
        Element = DefaultElement;
        _shownElement = -1;
        _shownSize = -1f;
        foreach (var r in HideOnRelease) if (r != null) r.enabled = true;
        foreach (var ps in _systems)
        {
            ps.Clear(true);
            ps.Play(true);
        }
        LateUpdate();
        foreach (var graph in _graphs)
        {
            graph.Reinit();
            graph.Play();
        }
        _startedAt = Time.time;
        _fadeFrom = -1f;
        SetLights(1f);
        if (GroundMark != null)
            GroundDecals.Place(GroundMark, transform.position, GroundMarkSize * transform.localScale.x, Random.Range(0f, 360f),
                               GroundMarkLife.x, GroundMarkLife.y);
    }

    public void End()
    {
        Find();
        foreach (var r in HideOnRelease) if (r != null) r.enabled = false;
        foreach (var ps in _systems) ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        foreach (var graph in _graphs) graph.Stop();
        if (_fadeFrom < 0f) _fadeFrom = Time.time;
    }

    /// <summary>Turns the lights off for good (VfxManager: too many lit), or lets them shine again.</summary>
    public void AllowLights(bool allowed) => _lightsAllowed = allowed;

    static readonly int OriginId = Shader.PropertyToID("Origin"), GroundYId = Shader.PropertyToID("GroundY"),
                        LevelGroundId = Shader.PropertyToID("_PL_GroundY"), SizeId = Shader.PropertyToID("Size"),
                        ForwardId = Shader.PropertyToID("Forward"), ElementId = Shader.PropertyToID("Element");

    // Graphs simulate in world space: they're told where the effect is (Origin), where the level's ground is (GroundY),
    // and the skill graphs how big it is (Size), the way it faces (Forward) and its element (Element)
    void LateUpdate()
    {
        if (_graphs == null) return;
        ShowElementAndSize();
        foreach (var graph in _graphs)
        {
            if (graph.HasVector3(OriginId)) graph.SetVector3(OriginId, graph.transform.position);
            if (graph.HasFloat(GroundYId)) graph.SetFloat(GroundYId, Shader.GetGlobalFloat(LevelGroundId));
            if (graph.HasFloat(SizeId)) graph.SetFloat(SizeId, Size);
            if (graph.HasVector3(ForwardId)) graph.SetVector3(ForwardId, graph.transform.forward);
            if (graph.HasFloat(ElementId)) graph.SetFloat(ElementId, (int)Element);
        }
    }

    // Its meshes in its element's material and its sized parts at its size, when either changed
    void ShowElementAndSize()
    {
        if ((int)Element != _shownElement)
        {
            _shownElement = (int)Element;
            foreach (var part in ElementParts)
                if (part.Renderer != null && _shownElement < part.Materials.Length && part.Materials[_shownElement] != null)
                    part.Renderer.sharedMaterial = part.Materials[_shownElement];
        }
        if (!Mathf.Approximately(Size, _shownSize) && DefaultSize > 0f)
        {
            _shownSize = Size;
            float sideways = Size / DefaultSize, up = Mathf.Sqrt(sideways);
            for (int i = 0; i < SizedParts.Length; i++)
                if (SizedParts[i] != null) SizedParts[i].localScale = Vector3.Scale(_sizedScales[i], new Vector3(sideways, up, sideways));
        }
    }

    void Update()
    {
        if (Lights.Length == 0) return;
        if (LightFlash > 0f && _fadeFrom < 0f && Time.time >= _startedAt + LightFlash) _fadeFrom = Time.time;
        // A quick flare as it starts, then steady until it fades out
        float on = Mathf.Clamp01((Time.time - _startedAt) / 0.06f);
        float fade = _fadeFrom < 0f ? 1f : 1f - Mathf.Clamp01((Time.time - _fadeFrom) / LightFade);
        SetLights(on * fade);
    }

    void SetLights(float amount)
    {
        for (int i = 0; i < Lights.Length; i++)
        {
            Lights[i].intensity = _intensities[i] * amount;
            Lights[i].enabled = _lightsAllowed && amount > 0f;
        }
    }
}
