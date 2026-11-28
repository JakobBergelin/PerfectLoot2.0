using LevelGeneration;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

/// <summary>
/// The water cells' state (WaterGrid) as a global texture for the water shader (PL_Liquid): R frost (chill stacks, 1 when
/// frozen), G poison (easing in and out over PoisonEase), B the lightning flash, A the ice cracking as it thaws. One texel per cell,
/// with _PL_WaterStateRect taking world xz to its uv. Black without a level, so the water looks as always.
/// </summary>
[UpdateInGroup(typeof(PresentationSystemGroup))]
public partial class WaterStateView : SystemBase
{
    const float ThawWarning = 1.5f;     // Seconds before the ice melts that it starts to crack
    const float PoisonEase = 0.3f;      // Seconds poison takes to show on a cell or leave it

    static readonly int StateId = Shader.PropertyToID("_PL_WaterState"), RectId = Shader.PropertyToID("_PL_WaterStateRect");
    Texture2D _texture;
    Color32[] _pixels;
    float[] _poison;    // Each cell's shown poison, easing toward whether it's infected
    bool _wasActive;

    protected override void OnDestroy() => Clear();

    protected override void OnUpdate()
    {
        if (!SystemAPI.TryGetSingletonEntity<WaterGrid>(out var gridEntity))
        {
            Clear();
            return;
        }
        var grid = SystemAPI.GetComponent<WaterGrid>(gridEntity);
        var cells = SystemAPI.GetBuffer<WaterCell>(gridEntity);
        if (_texture == null || _texture.width != grid.Width || _texture.height != grid.Height)
        {
            Clear();
            _texture = new Texture2D(grid.Width, grid.Height, TextureFormat.RGBA32, false, true)
                { name = "PL_WaterState", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            _pixels = new Color32[grid.Width * grid.Height];
            _poison = new float[grid.Width * grid.Height];
            _wasActive = true;      // Upload once, all clear
            Shader.SetGlobalTexture(StateId, _texture);
            Shader.SetGlobalVector(RectId, new Vector4(grid.Origin.x, grid.Origin.y, 1f / (grid.Width * grid.CellSize), 1f / (grid.Height * grid.CellSize)));
        }

        int maxChill = SystemAPI.TryGetSingleton<StatusEffectConfig>(out var settings) ? math.max(1, settings.ChillMaxStacks) : 10;
        float ease = SystemAPI.Time.DeltaTime / PoisonEase;
        bool active = false;
        for (int i = 0; i < cells.Length; i++)
        {
            var cell = cells[i];
            float poison = _poison[i] = math.clamp(cell.Infected && cell.Frozen <= 0f ? _poison[i] + ease : _poison[i] - ease, 0f, 1f);
            if (!cell.IsWater || (cell.Chill == 0 && cell.Frozen <= 0f && poison <= 0f && cell.Shock <= 0f))
            {
                _pixels[i] = default;
                continue;
            }
            active = true;
            bool frozen = cell.Frozen > 0f;
            float frost = frozen ? 1f : math.saturate((float)cell.Chill / maxChill) * 0.6f;
            float shock = math.saturate(cell.Shock / LightningSystem.ShockFlash);
            float thaw = frozen ? math.saturate(1f - cell.Frozen / ThawWarning) : 0f;
            _pixels[i] = new Color32((byte)(frost * 255f), (byte)(poison * 255f), (byte)(shock * 255f), (byte)(thaw * 255f));
        }
        if (!active && !_wasActive) return;
        _wasActive = active;
        _texture.SetPixels32(_pixels);
        _texture.Apply(false);
    }

    void Clear()
    {
        if (_texture == null) return;
        Shader.SetGlobalTexture(StateId, Texture2D.blackTexture);
        Shader.SetGlobalVector(RectId, Vector4.zero);   // The shader skips it without a rect
        Object.Destroy(_texture);
        _texture = null;
        _pixels = null;
        _poison = null;
    }
}
