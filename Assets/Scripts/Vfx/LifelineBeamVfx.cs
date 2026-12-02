using UnityEngine;

/// <summary>
/// Lifeline's beam (VfxType.LifelineBeam): every LineRenderer under it drawn from one end to the other, with a gentle
/// sway in the middle so it reads as living light rather than a laser, and the End child (healing motes) kept at the far
/// end. SetEnds also puts the root at the first end, so the effect needs no Move.
/// </summary>
[RequireComponent(typeof(VfxInstance))]
public class LifelineBeamVfx : MonoBehaviour, IVfxEnds
{
    [Tooltip("Kept at the far end: the motes rising off the ally being healed")]
    public Transform End;
    [Tooltip("Meters the middle of the beam sways sideways")]
    public float Sway = 0.12f;
    [Tooltip("Points along the beam")]
    public int Points = 12;

    LineRenderer[] _lines;

    void OnEnable()
    {
        // Back from the pool: nothing shows until the first SetEnds
        _lines ??= GetComponentsInChildren<LineRenderer>(true);
        foreach (var line in _lines) line.positionCount = 0;
    }

    public void SetEnds(Vector3 from, Vector3 to)
    {
        transform.SetPositionAndRotation(from, Quaternion.identity);
        if (End != null) End.position = to;

        var along = to - from;
        var side = Vector3.Cross(along.sqrMagnitude > 1e-6f ? along.normalized : Vector3.forward, Vector3.up);
        float time = Time.time;
        _lines ??= GetComponentsInChildren<LineRenderer>(true);
        for (int l = 0; l < _lines.Length; l++)
        {
            var line = _lines[l];
            line.positionCount = Points;
            for (int i = 0; i < Points; i++)
            {
                float u = i / (Points - 1f);
                // Zero at both ends, two slow waves in between; each line a little out of step with the others
                float wave = Mathf.Sin(u * Mathf.PI) * Mathf.Sin(u * 2f * Mathf.PI * 2f - time * 6f + l * 1.3f);
                line.SetPosition(i, from + along * u + side * (wave * Sway));
            }
        }
    }
}
