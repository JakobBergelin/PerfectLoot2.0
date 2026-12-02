using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Pools the effect GameObjects in VfxLibrary (particle systems, VFX graphs and lights). ECS systems (VfxSystem) spawn an effect, move it with the entity it
/// belongs to and release it when the entity goes away; one-shots (impacts, hits) are spawned and released at once.
/// Lives in the main scene, outside the Entities subscene.
/// </summary>
public class VfxManager : MonoBehaviour
{
    public static VfxManager Instance;
    public VfxLibrary Library;

    class Active
    {
        public VfxType Type;
        public VfxInstance Instance;
        public float ReturnAt = -1f;  // < 0: still following its entity
        public bool Lit;              // Its lights may shine (counted against MaxLights)
        public bool OneShot;          // A burst (stirs the mist only as it starts)
        public float StartedAt;
        public int Sound;             // Its looping sound (AudioManager), stopped on Release
    }

    /// <summary>Effects whose lights may shine at once (fireballs light up what they pass); the rest go without.</summary>
    public const int MaxLights = 16;
    int _lit;

    readonly Dictionary<VfxType, GameObject> _prefabs = new Dictionary<VfxType, GameObject>();
    readonly Dictionary<VfxType, float> _shakes = new Dictionary<VfxType, float>();
    float _shake;   // The strongest on-screen impact shake since VfxSystem last took it
    readonly Dictionary<VfxType, Stack<VfxInstance>> _pools = new Dictionary<VfxType, Stack<VfxInstance>>();
    readonly Dictionary<int, Active> _active = new Dictionary<int, Active>();
    readonly List<int> _returning = new List<int>();
    int _nextHandle = 1;

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        if (Library == null) return;
        foreach (var entry in Library.Entries)
        {
            if (entry.Prefab == null) continue;
            _prefabs[entry.Type] = entry.Prefab;
            if (entry.Shake > 0f) _shakes[entry.Type] = entry.Shake;
            var pool = _pools[entry.Type] = new Stack<VfxInstance>();
            for (int i = 0; i < entry.Prewarm; i++) pool.Push(Create(entry.Type));
        }
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    VfxInstance Create(VfxType type)
    {
        var go = Instantiate(_prefabs[type], transform);
        go.SetActive(false);
        var instance = go.GetComponent<VfxInstance>();
        return instance != null ? instance : go.AddComponent<VfxInstance>();
    }

    /// <summary>Starts an effect that follows something, with its sound looping along; returns its handle (0 when the type has no prefab).</summary>
    public int Spawn(VfxType type, Vector3 position, Quaternion rotation)
    {
        int handle = Place(type, position, rotation);
        if (handle != 0 && AudioManager.Instance != null)
        {
            var active = _active[handle];
            active.Sound = AudioManager.Instance.StartEffectLoop(type, active.Instance.transform);
        }
        return handle;
    }

    int Place(VfxType type, Vector3 position, Quaternion rotation)
    {
        if (!_prefabs.ContainsKey(type)) return 0;
        var pool = _pools[type];
        var instance = pool.Count > 0 ? pool.Pop() : Create(type);
        instance.transform.SetPositionAndRotation(position, rotation);
        instance.transform.localScale = Vector3.one;
        bool lit = instance.HasLights && _lit < MaxLights;
        if (lit) _lit++;
        instance.AllowLights(lit);
        instance.gameObject.SetActive(true);
        instance.Begin();
        int handle = _nextHandle++;
        _active[handle] = new Active { Type = type, Instance = instance, Lit = lit, StartedAt = Time.time };
        return handle;
    }

    /// <summary>
    /// A one-shot: plays out and returns to the pool after its Linger. Not stopped like Release does: a burst only emits
    /// on the particle system's first update, so stopping it in the frame it starts would cancel it. Returns its handle
    /// for Scale.
    /// </summary>
    public int Burst(VfxType type, Vector3 position, Quaternion rotation)
    {
        int handle = Place(type, position, rotation);
        if (AudioManager.Instance != null) AudioManager.Instance.PlayEffect(type, position);
        if (_active.TryGetValue(handle, out var active))
        {
            active.ReturnAt = Time.time + active.Instance.Linger;
            active.OneShot = true;
        }
        if (_shakes.TryGetValue(type, out float shake) && OnScreen(position)) _shake = Mathf.Max(_shake, shake);
        return handle;
    }

    /// <summary>The strongest impact shake (VfxLibrary's Shake) of the one-shots played on screen since the last call; VfxSystem hands it to the camera.</summary>
    public float TakeShake()
    {
        float shake = _shake;
        _shake = 0f;
        return shake;
    }

    static bool OnScreen(Vector3 position)
    {
        var camera = Camera.main;
        if (camera == null) return false;
        var view = camera.WorldToViewportPoint(position);
        return view.z > 0f && view.x >= 0f && view.x <= 1f && view.y >= 0f && view.y <= 1f;
    }

    public void Move(int handle, Vector3 position, Quaternion rotation)
    {
        if (_active.TryGetValue(handle, out var active) && active.ReturnAt < 0f)
            active.Instance.transform.SetPositionAndRotation(position, rotation);
    }

    /// <summary>Sizes an effect sideways only, such as a ground ring to its field's radius, so its heights stay in meters.</summary>
    public void Scale(int handle, float scale)
    {
        if (!_active.TryGetValue(handle, out var active)) return;
        if (!active.Instance.SizeOnly) active.Instance.transform.localScale = new Vector3(scale, 1f, scale);
        active.Instance.Size = scale;
    }

    /// <summary>Sizes an effect evenly in all directions, such as an ice block to the unit inside it.</summary>
    public void ScaleUniform(int handle, float scale)
    {
        if (!_active.TryGetValue(handle, out var active)) return;
        if (!active.Instance.SizeOnly) active.Instance.transform.localScale = Vector3.one * scale;
        active.Instance.Size = scale;
    }

    /// <summary>
    /// Sizes a skill graph to a radius in meters (its Size input) and leaves its transform alone: the graph draws the
    /// whole effect at that radius, particle sizes and all.
    /// </summary>
    public void SetSize(int handle, float radius)
    {
        if (_active.TryGetValue(handle, out var active)) active.Instance.Size = radius;
    }

    /// <summary>The element a skill graph draws (its Element input): the damage type its hits really deal.</summary>
    public void SetElement(int handle, DamageType element)
    {
        if (_active.TryGetValue(handle, out var active)) active.Instance.Element = element;
    }

    /// <summary>A lightning bolt from one point to the other (VfxType.LightningArc), gone after its Linger.</summary>
    public void Arc(Vector3 from, Vector3 to)
    {
        int handle = Burst(VfxType.LightningArc, from, Quaternion.identity);
        if (_active.TryGetValue(handle, out var active) && active.Instance.TryGetComponent<LightningArcVfx>(out var arc))
            arc.SetEnds(from, to);
    }

    /// <summary>Points an effect that spans two points (an IVfxEnds on its root, such as a hook's chain) from one to the other.</summary>
    public void SetEnds(int handle, Vector3 from, Vector3 to)
    {
        if (_active.TryGetValue(handle, out var active) && active.Instance.TryGetComponent<IVfxEnds>(out var ends))
            ends.SetEnds(from, to);
    }

    /// <summary>
    /// Colors an effect's particles, such as a loot beam in its item's rarity color. Call it right after Spawn or Burst,
    /// before the first particles come out. Stays on the pooled instance, so only use it for types that are always tinted.
    /// </summary>
    public void Tint(int handle, Color color)
    {
        if (!_active.TryGetValue(handle, out var active)) return;
        foreach (var particles in active.Instance.GetComponentsInChildren<ParticleSystem>(true))
        {
            var main = particles.main;
            main.startColor = color;
        }
    }

    /// <summary>Stops emitting; the effect returns to the pool once its particles have faded.</summary>
    public void Release(int handle)
    {
        if (!_active.TryGetValue(handle, out var active) || active.ReturnAt >= 0f) return;
        active.Instance.End();
        if (active.Sound != 0 && AudioManager.Instance != null) AudioManager.Instance.Stop(active.Sound);
        active.Sound = 0;
        active.ReturnAt = Time.time + active.Instance.Linger;
    }

    void Update()
    {
        _returning.Clear();
        foreach (var (handle, active) in _active)
            if (active.ReturnAt >= 0f && Time.time >= active.ReturnAt) _returning.Add(handle);
        foreach (var handle in _returning)
        {
            var active = _active[handle];
            _active.Remove(handle);
            if (active.Lit) _lit--;
            active.Instance.gameObject.SetActive(false);
            _pools[active.Type].Push(active.Instance);
        }
    }

    // Shown effects stir the mist (VfxMist): followers while they follow, one-shots as they start; then the wake moves on
    void LateUpdate()
    {
        foreach (var active in _active.Values)
        {
            if (!VfxMist.Rules.TryGetValue(active.Type, out var rule)) continue;
            bool stirring = active.OneShot ? Time.time < active.StartedAt + rule.Burst : active.ReturnAt < 0f;
            if (stirring) MistWake.Stir(active.Instance.transform.position, rule.Radius, rule.Push, rule.Swirl, rule.Clear);
        }
        MistWake.Tick(Time.deltaTime);
    }
}
