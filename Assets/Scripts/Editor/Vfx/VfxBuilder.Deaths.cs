using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static partial class VfxBuilder
{
    /// <summary>
    /// Rebuilds only the death effects (DeathEffects) and adds them to the library, leaving the other effects as they are.
    /// Build Skill Effects builds them too.
    /// </summary>
    [MenuItem("Tools/VFX/Build Death Effects")]
    public static void BuildDeaths()
    {
        foreach (var folder in new[] { Root, $"{Root}/Textures", $"{Root}/Materials", $"{Root}/Meshes", $"{Root}/Prefabs" }) EnsureFolder(folder);
        _dot = SoftDot();
        _additive = ParticleMaterial("VFX_Additive", true, _dot, UnityEngine.Rendering.CullMode.Back);
        _alpha = ParticleMaterial("VFX_Alpha", false, _dot, UnityEngine.Rendering.CullMode.Back);

        var library = AssetDatabase.LoadAssetAtPath<VfxLibrary>($"{Root}/VfxLibrary.asset");
        if (library == null)
        {
            Debug.LogError("No VfxLibrary yet: run Tools/VFX/Build Skill Effects first.");
            return;
        }
        foreach (var (type, prefab) in DeathEffects().ToList())
        {
            library.Entries.RemoveAll(e => e.Type == type);
            library.Entries.Add(new VfxLibrary.Entry { Type = type, Prefab = prefab, Prewarm = 6 });
        }
        EditorUtility.SetDirty(library);
        DecalBuilder.AttachToEffects();
        AssetDatabase.SaveAssets();
        Debug.Log("Death effects built.");
    }

    // How enemies' bodies go (DeathStyle): the parts themselves fly as DeathPieces, these are the bursts around them.
    // Hard-edged comic shapes that shrink away; no gore (style guide)
    static IEnumerable<(VfxType, GameObject)> DeathEffects()
    {
        const string Orange = "#FF7A1A", FireBase = "#FF8A2A", HotWhite = "#FFF6DC", Ash = "#2A2228", AshPale = "#5A5058";

        // Shatter: a frost flash, ice splinters flying out and frost dust settling; a frost mark on the ground (DecalBuilder)
        var ice = Root_("VFX_DeathIceBurst", 1.4f, out _);
        Ps(ice, "Flash", _additive, ps => Main(ps, 0.14f, 0f, 2.2f, Hex(FrostPale, 0.8f), burst: 1));
        Ps(ice, "Splinters", _additive, ps =>
        {
            Main(ps, new ParticleSystem.MinMaxCurve(0.25f, 0.45f), new ParticleSystem.MinMaxCurve(4f, 9f), new ParticleSystem.MinMaxCurve(0.1f, 0.18f), Color.white, burst: 22);
            var m = ps.main; m.gravityModifier = 0.8f;
            Shape(ps, ParticleSystemShapeType.Sphere, 0.35f);
            Fade(ps, Hex("#FFFFFF"), Hex(FrostPale), Hex(Frost, 0f));
            Stretch(ps, 2.5f);
        });
        Ps(ice, "Chips", _alpha, ps =>
        {
            Main(ps, new ParticleSystem.MinMaxCurve(0.5f, 0.9f), new ParticleSystem.MinMaxCurve(2f, 5f), new ParticleSystem.MinMaxCurve(0.12f, 0.24f), Hex(FrostPale), burst: 14);
            var m = ps.main; m.gravityModifier = 1.6f;
            Shape(ps, ParticleSystemShapeType.Sphere, 0.4f);
            Shrink(ps);
        });
        Ps(ice, "Frost", _alpha, ps =>
        {
            Main(ps, new ParticleSystem.MinMaxCurve(0.8f, 1.2f), new ParticleSystem.MinMaxCurve(0.4f, 1.2f), new ParticleSystem.MinMaxCurve(0.7f, 1.2f), Color.white, burst: 8);
            Shape(ps, ParticleSystemShapeType.Sphere, 0.5f);
            Fade(ps, Hex("#E8FAFF", 0.7f), Hex(FrostPale, 0.45f), Hex(Frost, 0f));
            Grow(ps, 1.6f);
        });
        yield return (VfxType.DeathIceBurst, Save(ice));

        // Burn: embers and small flames rising off the body while it chars (DeathStyles.BreakTime, about a second)
        var embers = Root_("VFX_DeathEmbers", 1.8f, out _);
        Ps(embers, "Embers", _additive, ps =>
        {
            Main(ps, new ParticleSystem.MinMaxCurve(0.5f, 0.9f), new ParticleSystem.MinMaxCurve(0.5f, 1.6f), new ParticleSystem.MinMaxCurve(0.07f, 0.13f), Hex(FireBase), burst: 6);
            Repeat(ps, 6, 9, 0.12f);
            var m = ps.main; m.gravityModifier = -0.45f;
            Shape(ps, ParticleSystemShapeType.Sphere, 0.45f);
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.8f; noise.frequency = 1.2f;
            Fade(ps, Hex(HotWhite), Hex(Orange), Hex("#B8301A", 0f));
            Shrink(ps);
        });
        Ps(embers, "Flames", _additive, ps =>
        {
            Main(ps, new ParticleSystem.MinMaxCurve(0.25f, 0.4f), new ParticleSystem.MinMaxCurve(0.6f, 1.4f), new ParticleSystem.MinMaxCurve(0.25f, 0.45f), Hex(Orange, 0.85f), burst: 3);
            Repeat(ps, 3, 9, 0.12f);
            var m = ps.main; m.gravityModifier = -0.6f;
            Shape(ps, ParticleSystemShapeType.Sphere, 0.35f);
            Fade(ps, Hex(HotWhite, 0.9f), Hex(Orange, 0.7f), Hex("#B8301A", 0f));
            Shrink(ps);
        });
        Ps(embers, "Smoke", _alpha, ps =>
        {
            Main(ps, new ParticleSystem.MinMaxCurve(0.8f, 1.2f), new ParticleSystem.MinMaxCurve(0.4f, 0.9f), new ParticleSystem.MinMaxCurve(0.4f, 0.7f), Color.white, burst: 2);
            Repeat(ps, 2, 7, 0.15f);
            var m = ps.main; m.gravityModifier = -0.3f;
            Shape(ps, ParticleSystemShapeType.Sphere, 0.4f);
            Fade(ps, Hex(AshPale, 0.6f), Hex(Ash, 0.4f), Hex(Ash, 0f));
            Grow(ps, 1.8f);
        });
        yield return (VfxType.DeathEmbers, Save(embers));

        // The burnt body crumbling: a puff of ash, a last burst of sparks and flakes drifting down; a scorch mark (DecalBuilder)
        var ash = Root_("VFX_DeathAshPuff", 1.8f, out _);
        Ps(ash, "Ash", _alpha, ps =>
        {
            Main(ps, new ParticleSystem.MinMaxCurve(0.7f, 1.1f), new ParticleSystem.MinMaxCurve(0.6f, 1.8f), new ParticleSystem.MinMaxCurve(0.8f, 1.4f), Color.white, burst: 12);
            Shape(ps, ParticleSystemShapeType.Sphere, 0.5f);
            Fade(ps, Hex(AshPale, 0.85f), Hex(Ash, 0.6f), Hex(Ash, 0f));
            Grow(ps, 1.8f);
        });
        Ps(ash, "Sparks", _additive, ps =>
        {
            Main(ps, new ParticleSystem.MinMaxCurve(0.3f, 0.6f), new ParticleSystem.MinMaxCurve(2f, 5f), new ParticleSystem.MinMaxCurve(0.06f, 0.11f), Hex(FireBase), burst: 14);
            var m = ps.main; m.gravityModifier = 0.6f;
            Shape(ps, ParticleSystemShapeType.Sphere, 0.3f);
            Fade(ps, Hex(HotWhite), Hex(Orange), Hex("#B8301A", 0f));
            Stretch(ps, 2f);
        });
        Ps(ash, "Flakes", _alpha, ps =>
        {
            Main(ps, new ParticleSystem.MinMaxCurve(1.1f, 1.6f), new ParticleSystem.MinMaxCurve(0.8f, 2f), new ParticleSystem.MinMaxCurve(0.08f, 0.15f), Hex(Ash), burst: 16);
            var m = ps.main; m.gravityModifier = 0.25f;
            Shape(ps, ParticleSystemShapeType.Sphere, 0.5f);
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.5f; noise.frequency = 0.9f;
            Shrink(ps);
        });
        yield return (VfxType.DeathAshPuff, Save(ash));
    }

    // Bursts of count, cycles times, interval seconds apart (an effect that keeps going for a moment, then ends)
    static void Repeat(ParticleSystem ps, int count, int cycles, float interval)
    {
        var main = ps.main;
        main.duration = cycles * interval;
        var emission = ps.emission;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count, (short)count, cycles, interval) });
    }
}
