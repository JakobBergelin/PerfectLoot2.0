using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Builds the skill effects as pooled prefabs for VfxManager: procedural meshes (fireball core, barrage bolt, tornado
/// funnel, whirlwind arc) on PerfectLoot/Comic or additive materials, URP particle systems for embers, sparks, smoke and
/// dust, and a VfxLibrary with every prefab, which GameRig's VfxManager uses. Colours follow the style
/// guide: fire and poison use their trait colours, barrage bolts teal and lightning sapphire (free accent hues).
/// Safe to run again; prefabs and assets keep their GUIDs.
/// </summary>
public static partial class VfxBuilder
{
    const string Root = "Assets/Data/Vfx";
    const string GlowSource = "Assets/ArtStyleTest/Materials/ComicCathedral/TR_Shield.mat";   // A glowing comic material to copy

    static Material _additive, _alpha, _arc;
    /// <summary>Pool sizes the effect builders set for their own types (the rest get the defaults in Build).</summary>
    static readonly Dictionary<VfxType, int> Prewarms = new Dictionary<VfxType, int>();
    static Texture2D _dot;

    /// <summary>
    /// The first camera shake of impacts (VfxLibrary's Shake, 0 to 1, squared like trauma): the big ones that should be felt
    /// even when they hit nothing, for players, enemies and bosses alike. Below a crit's shake for everyday hits.
    /// </summary>
    public static readonly (VfxType Type, float Shake)[] ImpactShakes =
    {
        (VfxType.MeteorImpact, 0.45f),
        (VfxType.UpheavalSlam, 0.35f),
        (VfxType.UpheavalQuake, 0.3f),  // Also Trample's stomps
        (VfxType.EarthWall, 0.25f),
        (VfxType.ColdNova, 0.25f),
        (VfxType.StrikeShock, 0.2f),    // Round attacks of 2 m or more (enemy slams)
        (VfxType.FireballImpact, 0.15f),
    };

    [MenuItem("Tools/VFX/Build Skill Effects")]
    public static void Build()
    {
        foreach (var folder in new[] { Root, $"{Root}/Textures", $"{Root}/Materials", $"{Root}/Meshes", $"{Root}/Prefabs" }) EnsureFolder(folder);

        _dot = SoftDot();
        _additive = ParticleMaterial("VFX_Additive", true, _dot, CullMode.Back);
        _alpha = ParticleMaterial("VFX_Alpha", false, _dot, CullMode.Back);
        _arc = ParticleMaterial("VFX_Arc", true, null, CullMode.Off);
        _arc.SetColor("_BaseColor", Hex("#E2E8F0", 0.55f));     // A steel blur, not a solid ring

        var prefabs = new Dictionary<VfxType, GameObject>
        {
            [VfxType.FireballOrb] = FireballOrb(),
            [VfxType.FireballImpact] = FireballImpact(),
            [VfxType.BarrageBolt] = BarrageBolt(),
            [VfxType.BarrageImpact] = BarrageImpact(),
            [VfxType.Tornado] = TornadoFunnel(),
            [VfxType.TornadoEnd] = TornadoEnd(),
            [VfxType.LightningHit] = LightningHit(),
            [VfxType.WhirlwindArc] = WhirlwindArc(),
            [VfxType.DashTrail] = DashTrail(),
            [VfxType.DashBurst] = DashBurst(),
        };
        foreach (var (type, prefab) in UnitEffects()) prefabs[type] = prefab;
        foreach (var (type, prefab) in SkillFlair()) prefabs[type] = prefab;
        foreach (var (type, prefab) in StatusEffects()) prefabs[type] = prefab;
        foreach (var (type, prefab) in JuiceEffects()) prefabs[type] = prefab;
        foreach (var (type, prefab) in CombatEffects()) prefabs[type] = prefab;
        foreach (var (type, prefab) in ChargeAndFreezeEffects()) prefabs[type] = prefab;
        foreach (var (type, prefab) in ClassPassiveEffects()) prefabs[type] = prefab;
        foreach (var (type, prefab) in ClericSkillEffects()) prefabs[type] = prefab;
        foreach (var (type, prefab) in StrikeEffects()) prefabs[type] = prefab;
        Prewarms.Clear();
        foreach (var (type, prefab) in SpellEffects()) prefabs[type] = prefab;      // VfxBuilder.Spells.cs
        foreach (var (type, prefab) in MeleeEffects()) prefabs[type] = prefab;      // VfxBuilder.Melee.cs
        foreach (var (type, prefab) in DeathEffects()) prefabs[type] = prefab;      // VfxBuilder.Deaths.cs
        prefabs[VfxType.MeteorImpact] = prefabs[VfxType.FireballImpact];           // Same look, its own pool and shake

        string libraryPath = $"{Root}/VfxLibrary.asset";
        var library = AssetDatabase.LoadAssetAtPath<VfxLibrary>(libraryPath);
        if (library == null)
        {
            library = ScriptableObject.CreateInstance<VfxLibrary>();
            AssetDatabase.CreateAsset(library, libraryPath);
        }
        // Shakes are tuned in the library's inspector: kept as they are, or ImpactShakes for an entry that has none yet
        var shakes = library.Entries.Where(e => e.Shake > 0f).ToDictionary(e => e.Type, e => e.Shake);
        foreach (var (type, value) in ImpactShakes) shakes.TryAdd(type, value);
        library.Entries = prefabs.Select(p => new VfxLibrary.Entry { Type = p.Key, Prefab = p.Value, Shake = shakes.TryGetValue(p.Key, out float shake) ? shake : 0f, Prewarm = Prewarms.TryGetValue(p.Key, out int count) ? count : p.Key is VfxType.LightningHit or VfxType.BarrageBolt or VfxType.UnitHit or VfxType.IceShard or VfxType.LightningArc ? 12
            : p.Key is VfxType.SoulOrb or VfxType.LootBeam or VfxType.IceShardImpact or VfxType.CritPop or VfxType.FootstepDust or VfxType.StatusBurn or VfxType.StatusPoison or VfxType.StatusChill or VfxType.StatusBleed or VfxType.StatusCharged ? 8 : 4 }).ToList();
        EditorUtility.SetDirty(library);
        DecalBuilder.AttachToEffects();     // Scorch and frost marks on the rebuilt prefabs
        AssetDatabase.SaveAssets();
        Debug.Log($"Skill effects built: {prefabs.Count} prefabs in {libraryPath}.");
    }

    // ---------- skill effects ----------

    // The fireball (VFX graphs from FireGraphBuilder): its comic core, the graph's ribbon, fire blobs and embers, and a
    // light that lights up what it passes (flat comic pools in PerfectLoot/Comic). Its impact: a burst of fire blobs,
    // bouncing sparks and smoke, with a flash of light.
    static GameObject FireballOrb()
    {
        var root = Root_("VFX_FireballOrb", 0.7f, out var instance);
        var core = MeshPart(root, "Core", Ico("VFX_Ico"), ComicGlow("VFX_FireCore", "#FF8A2A", "#FF7A1A", 2.2f, 0.3f), Vector3.zero, Vector3.one * 0.55f);
        instance.HideOnRelease = new Renderer[] { core };
        Graph(root, "Fire", "Assets/Data/Vfx/Graphs/Fireball.vfx");
        instance.Lights = new[] { PointLight(root, "#FF8A2A", 2.2f, 9f) };
        instance.LightFade = 0.3f;
        return Save(root);
    }

    static GameObject FireballImpact()
    {
        var root = Root_("VFX_FireballImpact", 1.4f, out var instance);
        Graph(root, "Burst", "Assets/Data/Vfx/Graphs/FireballImpact.vfx");
        instance.Lights = new[] { PointLight(root, "#FFB040", 4f, 11f) };
        instance.LightFlash = 0.1f;
        instance.LightFade = 0.35f;
        return Save(root);
    }

    static UnityEngine.VFX.VisualEffect Graph(GameObject parent, string name, string path)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent.transform, false);
        var effect = go.AddComponent<UnityEngine.VFX.VisualEffect>();
        effect.visualEffectAsset = AssetDatabase.LoadAssetAtPath<UnityEngine.VFX.VisualEffectAsset>(path);
        return effect;
    }

    // No shadows: many may be lit at once (VfxManager.MaxLights)
    static Light PointLight(GameObject parent, string color, float intensity, float range)
    {
        var go = new GameObject("Light");
        go.transform.SetParent(parent.transform, false);
        var light = go.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = Hex(color);
        light.intensity = intensity;
        light.range = range;
        light.shadows = LightShadows.None;
        light.renderMode = LightRenderMode.ForcePixel;
        return light;
    }

    static GameObject BarrageBolt()
    {
        var root = Root_("VFX_BarrageBolt", 0.4f, out var instance);
        var core = MeshPart(root, "Core", Bolt("VFX_Bolt"), ComicGlow("VFX_BoltCore", "#4FD6C8", "#4FD6C8", 2.2f, 0f), Vector3.zero, Vector3.one);
        instance.HideOnRelease = new Renderer[] { core };
        Ps(root, "Trail", _additive, ps =>
        {
            Main(ps, 0.3f, 0f, 0.2f, Hex("#4FD6C8", 0.8f), rate: 0f);
            var e = ps.emission; e.rateOverDistance = 20f;
            Shrink(ps);
            Fade(ps, Hex("#BFFFF6"), Hex("#4FD6C8"), Hex("#1C4A54", 0f));
        });
        return Save(root);
    }

    static GameObject BarrageImpact()
    {
        var root = Root_("VFX_BarrageImpact", 0.6f, out _);
        Ps(root, "Flash", _additive, ps => { Main(ps, 0.12f, 0f, 1.2f, Hex("#4FD6C8", 0.8f), burst: 1); });
        Ps(root, "Sparks", _additive, ps =>
        {
            Main(ps, new ParticleSystem.MinMaxCurve(0.2f, 0.35f), new ParticleSystem.MinMaxCurve(3f, 6f), new ParticleSystem.MinMaxCurve(0.06f, 0.12f), Color.white, burst: 12);
            Shape(ps, ParticleSystemShapeType.Sphere, 0.1f);
            Fade(ps, Hex("#BFFFF6"), Hex("#4FD6C8"), Hex("#1C4A54", 0f));
            Stretch(ps, 2f);
        });
        return Save(root);
    }

    // The spinning funnel mesh at its old size for the default radius, growing with the area of effect (SizedParts), in its
    // element's glow, with the ElementFunnel graph (SkillGraphBuilder) swirling round it and a ring of dots at its foot at
    // the real hit radius. In the element it deals: lightning, or a conversion.
    static GameObject TornadoFunnel()
    {
        const float radius = 2f;
        var root = Root_("VFX_Tornado", 1.2f, out var instance);
        var funnel = MeshPart(root, "Funnel", Funnel("VFX_Funnel"), null, new Vector3(0f, -0.9f, 0f), Vector3.one);
        funnel.gameObject.AddComponent<VfxSpin>().DegreesPerSecond = 540f;
        instance.HideOnRelease = new Renderer[] { funnel };
        instance.ElementParts = new[] { ElementPart(funnel, ElementGlows("VFX_StormFunnel", 1.4f, 0.5f), DamageType.Lightning) };
        instance.SizedParts = new[] { funnel.transform };
        Graph(root, "Swirl", "Assets/Data/Vfx/Graphs/ElementFunnel.vfx");
        instance.DefaultSize = radius;
        instance.DefaultElement = DamageType.Lightning;
        instance.SizeOnly = true;
        return Save(root);
    }

    static GameObject TornadoEnd()
    {
        var root = Root_("VFX_TornadoEnd", 1.2f, out _);
        Ps(root, "Puff", _alpha, ps =>
        {
            Main(ps, new ParticleSystem.MinMaxCurve(0.6f, 1f), new ParticleSystem.MinMaxCurve(0.5f, 2f), new ParticleSystem.MinMaxCurve(0.5f, 1f), Color.white, burst: 14);
            Shape(ps, ParticleSystemShapeType.Sphere, 0.6f, offset: new Vector3(0f, -0.4f, 0f));
            Fade(ps, Hex("#5A6688", 0.5f), Hex("#3E4866", 0.3f), Hex("#2C3348", 0f));
            Grow(ps, 1.6f);
        });
        return Save(root);
    }

    static GameObject LightningHit()
    {
        var root = Root_("VFX_LightningHit", 0.4f, out _);
        Ps(root, "Flash", _additive, ps => { Main(ps, 0.1f, 0f, 1.6f, Hex("#E6EEFF", 0.9f), burst: 1); });
        Ps(root, "Bolts", _additive, ps =>
        {
            Main(ps, new ParticleSystem.MinMaxCurve(0.12f, 0.2f), new ParticleSystem.MinMaxCurve(6f, 10f), new ParticleSystem.MinMaxCurve(0.06f, 0.1f), Color.white, burst: 8);
            Shape(ps, ParticleSystemShapeType.Sphere, 0.15f);
            Fade(ps, Hex("#FFFFFF"), Hex("#4A7CFF"), Hex("#2A4A9E", 0f));
            Stretch(ps, 4f);
        });
        Ps(root, "Crackle", _additive, ps =>
        {
            Main(ps, new ParticleSystem.MinMaxCurve(0.08f, 0.16f), new ParticleSystem.MinMaxCurve(1f, 3f), new ParticleSystem.MinMaxCurve(0.1f, 0.2f), Hex("#9EB8FF"), burst: 10);
            Shape(ps, ParticleSystemShapeType.Sphere, 0.5f);
        });
        return Save(root);
    }

    static GameObject WhirlwindArc()
    {
        var root = Root_("VFX_WhirlwindArc", 0.4f, out var instance);
        var arc = MeshPart(root, "Arc", Arc("VFX_ArcMesh"), _arc, new Vector3(0f, -0.1f, 0f), Vector3.one);
        arc.gameObject.AddComponent<VfxSpin>().DegreesPerSecond = 900f;
        instance.HideOnRelease = new Renderer[] { arc };
        Ps(root, "Sparks", _additive, ps =>
        {
            Main(ps, new ParticleSystem.MinMaxCurve(0.2f, 0.35f), new ParticleSystem.MinMaxCurve(1f, 3f), new ParticleSystem.MinMaxCurve(0.05f, 0.1f), Color.white, rate: 40f);
            Shape(ps, ParticleSystemShapeType.Circle, 1.25f, new Vector3(-90f, 0f, 0f), new Vector3(0f, -0.1f, 0f));
            Fade(ps, Hex("#FFFFFF"), Hex("#E2E8F0"), Hex("#8A8F99", 0f));
            Stretch(ps, 2f);
        });
        return Save(root);
    }

    static GameObject DashTrail()
    {
        var root = Root_("VFX_DashTrail", 0.6f, out _);
        Ps(root, "Afterimage", _additive, ps =>
        {
            Main(ps, 0.3f, 0f, 1.6f, Hex("#BFD6FF", 0.3f), rate: 0f);
            var e = ps.emission; e.rateOverDistance = 6f;
            Shrink(ps);
        });
        Ps(root, "Dust", _alpha, ps =>
        {
            Main(ps, new ParticleSystem.MinMaxCurve(0.4f, 0.7f), new ParticleSystem.MinMaxCurve(0.3f, 1f), new ParticleSystem.MinMaxCurve(0.3f, 0.6f), Color.white, rate: 0f);
            var e = ps.emission; e.rateOverDistance = 8f;
            Shape(ps, ParticleSystemShapeType.Circle, 0.3f, new Vector3(-90f, 0f, 0f), new Vector3(0f, -0.9f, 0f));
            Fade(ps, Hex("#6A6278", 0.5f), Hex("#4A4458", 0.3f), Hex("#2E2C42", 0f));
            Grow(ps, 1.5f);
        });
        return Save(root);
    }

    static GameObject DashBurst()
    {
        var root = Root_("VFX_DashBurst", 0.8f, out _);
        Ps(root, "Ring", _alpha, ps =>
        {
            Main(ps, new ParticleSystem.MinMaxCurve(0.4f, 0.7f), new ParticleSystem.MinMaxCurve(2f, 4f), new ParticleSystem.MinMaxCurve(0.3f, 0.6f), Color.white, burst: 16);
            Shape(ps, ParticleSystemShapeType.Circle, 0.3f, new Vector3(-90f, 0f, 0f), new Vector3(0f, -0.9f, 0f));
            Fade(ps, Hex("#6A6278", 0.6f), Hex("#4A4458", 0.3f), Hex("#2E2C42", 0f));
            Grow(ps, 1.6f);
        });
        return Save(root);
    }

    // ---------- particle helpers ----------

    static GameObject Root_(string name, float linger, out VfxInstance instance)
    {
        var root = new GameObject(name);
        instance = root.AddComponent<VfxInstance>();
        instance.Linger = linger;
        return root;
    }

    static GameObject Save(GameObject root)
    {
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{Root}/Prefabs/{root.name}.prefab");
        UnityEngine.Object.DestroyImmediate(root);
        return prefab;
    }

    static ParticleSystem Ps(GameObject parent, string name, Material material, Action<ParticleSystem> configure)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent.transform, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        var shape = ps.shape; shape.enabled = false;
        configure(ps);
        return ps;
    }

    /// <summary>Core settings. Looping with rate, or a single burst (burst > 0) that isn't looping.</summary>
    static void Main(ParticleSystem ps, ParticleSystem.MinMaxCurve lifetime, ParticleSystem.MinMaxCurve speed, ParticleSystem.MinMaxCurve size,
                     Color color, float rate = 0f, int burst = 0, bool local = false)
    {
        var main = ps.main;
        main.playOnAwake = false;
        main.loop = burst == 0;
        main.duration = burst == 0 ? 1f : 0.1f;
        main.startLifetime = lifetime;
        main.startSpeed = speed;
        main.startSize = size;
        main.startColor = color;
        main.simulationSpace = local ? ParticleSystemSimulationSpace.Local : ParticleSystemSimulationSpace.World;
        main.maxParticles = 200;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        var emission = ps.emission;
        emission.rateOverTime = burst == 0 ? rate : 0f;
        emission.rateOverDistance = 0f;
        emission.SetBursts(burst > 0 ? new[] { new ParticleSystem.Burst(0f, (short)burst) } : Array.Empty<ParticleSystem.Burst>());
    }

    static void Shape(ParticleSystem ps, ParticleSystemShapeType type, float radius, Vector3 rotation = default, Vector3 offset = default)
    {
        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = type;
        shape.radius = radius;
        shape.rotation = rotation;
        shape.position = offset;
    }

    static void Fade(ParticleSystem ps, Color start, Color middle, Color end)
    {
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(start, 0f), new GradientColorKey(middle, 0.45f), new GradientColorKey(end, 1f) },
            new[] { new GradientAlphaKey(start.a, 0f), new GradientAlphaKey(middle.a, 0.45f), new GradientAlphaKey(0f, 1f) });
        col.color = gradient;
    }

    static void Shrink(ParticleSystem ps)
    {
        var size = ps.sizeOverLifetime; size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));
    }

    static void Grow(ParticleSystem ps, float to)
    {
        var size = ps.sizeOverLifetime; size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, to));
    }

    static void Stretch(ParticleSystem ps, float length)
    {
        var renderer = ps.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Stretch;
        renderer.lengthScale = length;
        renderer.velocityScale = 0.05f;
    }

    static MeshRenderer MeshPart(GameObject parent, string name, Mesh mesh, Material material, Vector3 position, Vector3 scale)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent.transform, false);
        go.transform.localPosition = position;
        go.transform.localScale = scale;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = go.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        return renderer;
    }

    // ---------- materials and textures ----------

    static Color Hex(string hex, float alpha = 1f)
    {
        ColorUtility.TryParseHtmlString(hex, out var c);
        c.a = alpha;
        return c;
    }

    static Texture2D SoftDot()
    {
        string path = $"{Root}/Textures/VFX_SoftDot.png";
        if (!File.Exists(path))
        {
            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(size / 2f, size / 2f)) / (size / 2f);
                    float a = Mathf.Clamp01(1f - d);
                    // A firm core with a short soft edge: reads as a comic blob rather than a haze
                    a = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(a * 2.2f));
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    /// <summary>URP Particles/Unlit, transparent: additive (glows) or alpha blended (smoke, dust); colour from the particles.</summary>
    static Material ParticleMaterial(string name, bool additive, Texture2D texture, CullMode cull)
    {
        string path = $"{Root}/Materials/{name}.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            AssetDatabase.CreateAsset(material, path);
        }
        material.SetTexture("_BaseMap", texture);
        material.SetColor("_BaseColor", Color.white);
        material.SetFloat("_Surface", 1f);
        material.SetFloat("_Blend", additive ? 2f : 0f);
        material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        material.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
        material.SetFloat("_ZWrite", 0f);
        material.SetFloat("_Cull", (float)cull);
        material.SetOverrideTag("RenderType", "Transparent");
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        material.renderQueue = (int)RenderQueue.Transparent;
        EditorUtility.SetDirty(material);
        return material;
    }

    /// <summary>A glowing PerfectLoot/Comic copy: flat colour, no hatching, emission, ink outline.</summary>
    static Material ComicGlow(string name, string baseHex, string emissionHex, float emission, float pulse)
    {
        string path = $"{Root}/Materials/{name}.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(AssetDatabase.LoadAssetAtPath<Material>(GlowSource));
            AssetDatabase.CreateAsset(material, path);
        }
        material.SetColor("_BaseColor", Hex(baseHex));
        material.SetColor("_EmissionColor", Hex(emissionHex) * emission);
        material.SetFloat("_EmissionPulse", pulse);
        material.SetFloat("_PatternStrength", 0f);
        material.SetFloat("_OutlineWidth", 2.5f);
        material.SetFloat("_UseSmoothNormals", 0f);
        EditorUtility.SetDirty(material);
        return material;
    }

    /// <summary>
    /// A comic glow material for each element, in DamageType order (Cold, Fire, Physical, Poison, Lightning), for a mesh
    /// that takes its effect's element (VfxInstance.ElementParts): the trait colors, lightning in sapphire, physical in
    /// dusty brown and steel.
    /// </summary>
    static Material[] ElementGlows(string name, float emission, float pulse) => new[]
    {
        ComicGlow($"{name}_Cold", "#BFF3FF", "#7FE6FF", emission, pulse),
        ComicGlow($"{name}_Fire", "#FF8A2A", "#FF7A1A", emission, pulse),
        ComicGlow($"{name}_Physical", "#B49A78", "#C8CED8", emission * 0.35f, pulse),
        ComicGlow($"{name}_Poison", "#9CFF4A", "#8CFF3A", emission, pulse),
        ComicGlow($"{name}_Lightning", "#8EBBFF", "#4A7CFF", emission, pulse),
    };

    /// <summary>A mesh part recolored to its effect's element (VfxInstance.ElementParts), starting in the default element's material.</summary>
    static VfxInstance.ElementPart ElementPart(Renderer renderer, Material[] materials, DamageType start)
    {
        renderer.sharedMaterial = materials[(int)start];
        return new VfxInstance.ElementPart { Renderer = renderer, Materials = materials };
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        EnsureFolder(Path.GetDirectoryName(path).Replace('\\', '/'));
        AssetDatabase.CreateFolder(Path.GetDirectoryName(path).Replace('\\', '/'), Path.GetFileName(path));
    }
}
