using Unity.Mathematics;

/// <summary>
/// Where the marks on a health bar go, scaled to its max health so a boss's bar isn't a solid wall of lines: thick marks
/// every 50, 100, 200, 500, 1000, 2000, 5000... (the smallest that splits the bar into at most MaxSections parts), small
/// marks every fifth of that. A 200 health player gets thick marks every 50 and small ones every 10. Used by the
/// players' bars (UnitBarHUD) and everyone else's (HealthUISystem, UnitBar.shader).
/// </summary>
public static class BarMarks
{
    public const float SmallestStep = 50f;
    public const float MaxSections = 7f;
    public const int SmallPerThick = 5;

    /// <summary>Health between thick marks.</summary>
    public static float ThickStep(float maxHealth)
    {
        float step = SmallestStep;
        while (maxHealth / step > MaxSections) step = Next(step);
        return step;
    }

    /// <summary>Health between small marks.</summary>
    public static float SmallStep(float maxHealth) => ThickStep(maxHealth) / SmallPerThick;

    // 50 -> 100 -> 200 -> 500 -> 1000 ...: a leading 1 becomes 2, 2 becomes 5 and 5 becomes 10
    static float Next(float step)
    {
        float magnitude = math.pow(10f, math.floor(math.log10(step)));
        float digit = math.round(step / magnitude);
        return (digit < 2f ? 2f : digit < 5f ? 5f : 10f) * magnitude;
    }
}
