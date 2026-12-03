using Unity.Entities;

// Components added by legendary powers (LegendaryPower<T>) while the item is equipped, for powers that are only data.

/// <summary>Vanguard: main physical hits on the wearer deal a flat amount less, after armor (CalculateDamageSystem).</summary>
public struct Vanguard : IComponentData
{
    public float DamageReduction;
}

/// <summary>Vigil (Mantle of the Watcher): each hit the wearer dodges heals it (CalculateDamageSystem).</summary>
public struct Vigil : IComponentData
{
    public float HealAmount;
}

/// <summary>Ambush (Ambusher): hits on targets at or above HealthThreshold of their max health always crit (AttackSystem.CalculateCrit).</summary>
public struct Ambush : IComponentData
{
    public float HealthThreshold;   // 1 = full health
}

/// <summary>Festering Wounds (Adder's Kiss): the wearer's physical damage has more critical chance against poisoned targets (AttackSystem.CalculateCrit).</summary>
public struct FesteringWounds : IComponentData
{
    public float CriticalChanceBonus;   // 0.3 = +30%
}

/// <summary>Long Shot (Farsight): the wearer's projectile hits deal more the further they are from where they were fired (LongShotSystem).</summary>
public struct LongShot : IComponentData
{
    public float DamagePerMeter;    // 0.02 = +2%
    public float MaxBonus;
}

/// <summary>Refractionist: using a mobility skill grants Refraction stacks (RefractionistSystem).</summary>
public struct Refractionist : IComponentData
{
    public int RefractionStacks;
    public int MaxStacks;
}

/// <summary>
/// Echoing Blade (Master Sword): while the resource is at least ResourceThreshold full, each melee attack also casts a
/// random equipped projectile skill toward the cursor, paying its cost (EchoingBladeSystem).
/// </summary>
public struct EchoingBlade : IComponentData
{
    public float ResourceThreshold;
}

/// <summary>
/// Cascade (Cascade Grips): a frame with a critical hit from a Generator skill has Chance to also cast a random equipped
/// Area skill, for free (CascadeSystem).
/// </summary>
public struct Cascade : IComponentData
{
    public float Chance;
}

/// <summary>
/// Elemental conversion (Pyromancy, Frostbound, Stormborn, Venomous): every hit and area of the wearer's Elemental skills deals Type
/// damage instead, status effect included. Other skills and item powers keep their element (ElementalConversionSystem sets it on the stats, InitializeFromSourceSystem converts).
/// </summary>
public struct ElementalConversion : IComponentData
{
    public DamageType Type;
}

/// <summary>
/// Event Horizon (Gravity Orb): the wearer's projectiles orbit it, up to MaxProjectiles; each new one pushes the oldest
/// out. Faster projectiles orbit further out (EventHorizonSystems).
/// </summary>
public struct EventHorizon : IComponentData
{
    public int MaxProjectiles;
    public float RadiusPerSpeed;    // Orbit radius = current projectile speed * this, clamped to Min/MaxRadius, every frame
    public float MinRadius;
    public float MaxRadius;
    public float PullStrength;      // How hard a projectile is steered toward its radius
    public float TurnSpeed;         // Radians per second the orbit can turn a projectile
    public float SpreadStrength;    // Radius change for a projectile half a turn from its even-spaced place (OrbitSteeringSystem)
    public uint NextOrder;          // Capture counter: lower Orbiting.Order is older
}

/// <summary>Arrow Ring: Multishot fires its volley in a full circle around the wearer, with ExtraArrows more arrows (MultishotSystem).</summary>
public struct ArrowRing : IComponentData
{
    public int ExtraArrows;
}

/// <summary>
/// Band of Echoes: skills whose cooldown, after cooldown reduction, is above CooldownThreshold seconds get a spare charge
/// with its own cooldown, so they can be cast twice (SkillChargeSystem).
/// </summary>
public struct ExtraCharge : IComponentData
{
    public float CooldownThreshold;
}

/// <summary>
/// Salaz Locket: every main Physical hit the wearer lands also deals a separate PoisonDamage poison hit (the wearer's
/// Poison damage % applies, never a crit, it poisons). The wearer itself is kept Poisoned (SalazVenomSystems).
/// </summary>
public struct SalazVenom : IComponentData
{
    public float PoisonDamage;
}
