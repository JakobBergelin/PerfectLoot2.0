using Unity.Entities;
using Unity.Mathematics;

/// <summary>
/// A player's level and its experience toward the next one (ExperienceSystem levels it up). Sent to every machine; the
/// owner's CharacterManager keeps and saves it.
/// </summary>
public struct Level : IComponentData
{
    [Unity.NetCode.GhostField] public int Value;
    [Unity.NetCode.GhostField] public int Experience;
}

/// <summary>Experience every player gets when this enemy dies (EnemyDefinition.Experience).</summary>
public struct ExperienceReward : IComponentData
{
    public int Value;
}

/// <summary>An enemy whose experience was handed out (dying enemies can stay at 0 health for a while).</summary>
public struct ExperienceGiven : IComponentData
{
}

public struct UnitResource : IComponentData
{
    public ResourceType Type;
}

public struct UnitClass : IComponentData
{
    public ClassType Type;
}

public struct Passive : IBufferElementData
{
    public PassiveType Type;
}

public enum ResourceType
{
    None,
    Mana,
    Rage,
    Focus,
    Energy,
    Arcane
}

public enum ClassType
{
    None,
    Warrior,
    Mage,
    Rogue,
    Monk,
    Fighter,
    Paladin,
    Caster,
    Cleric,
    Fencer,
    Savant
}

public enum PassiveType
{
    None,
    Golem,
    Huskar,
    Medusa,
    Balance,
    Luminosity,
    Ghost,
    PixieDust,
    Quickening,
    Recharge,
    Bloodrush,
    Prism,
    Anchor,
    Brawler,
    Brittle,
    Meditation,
    Afterglow,
    PackInstinct,
    LifeLink,
    BoneWard,
    FesteringHorde,
    Quarry,
    Bulwark,
    BloodPact,

    // Class passives
    Precision,
    Exploit,
    Unstoppable,
    Vanish,
    Brace,
    Recall,
    Desperation,
    Overflow,
    Guardian,
    IronPalm,

    // Added later (kept at the end so the values above stay put)
    ShadowPriest,
    Ambidextrous,
    MomentumOfMind,
    RaiseDead,
    FrostAura,
    Split,
    Hopping,
    DeathPuddle,
    PoisonTrail,
    HealthSpawns,
    Circling,

    // Picked by one class or resource, or by everyone (PassiveSkill.Class and Resource)
    Prowl,
    Alacrity,
    Surplus,
    GlassCannon,
    DeepFreeze,
    Executioner,
    Transfusion,
    Slipstream,
    FleetFoot,
    ElementalWard,
    Retaliation,
    LingeringGrace,
    Steadfast,
    SoulHarvest,
    Ricochet,
    GiantSlayer,
    Expanse,
    InnerFire,
    LongReach,
    FrostBreaker,
    Brawn,
    SteadyPulse,
    Bloodletting,
}

/// <summary>Prowl: +MovementSpeed while out of combat (CombatTimer).</summary>
public struct Prowl : IComponentData { public float MovementSpeed; }

/// <summary>Alacrity: flat cooldown reduction, stacked like the affix.</summary>
public struct Alacrity : IComponentData { public float CooldownReduction; }

/// <summary>Surplus: every use of a skill tagged Generator gives ResourcePerUse more resource.</summary>
public struct Surplus : IComponentData { public float ResourcePerUse; }

/// <summary>Glass Cannon: +DamageBonus damage, and every hit on the wearer deals DamageTaken more (0.1 = +10%).</summary>
public struct GlassCannon : IComponentData
{
    public float DamageBonus;
    public float DamageTaken;
}

/// <summary>Deep Freeze: enemies frozen by the wearer's chill (Chilled.Source) stay frozen ExtraSeconds longer.</summary>
public struct DeepFreeze : IComponentData { public float ExtraSeconds; }

/// <summary>Executioner: the wearer's hits on enemies below HealthThreshold of their max health deal DamageBonus more.</summary>
public struct Executioner : IComponentData
{
    public float HealthThreshold;   // 0.3 = below 30%
    public float DamageBonus;       // 0.2 = +20%
}

/// <summary>Transfusion: resource spent on skills heals the wearer for HealPerResource of it (0.2 = 20%).</summary>
public struct Transfusion : IComponentData { public float HealPerResource; }

/// <summary>Slipstream: every use of a skill tagged Mobility gives ResourcePerUse resource.</summary>
public struct Slipstream : IComponentData { public float ResourcePerUse; }

/// <summary>Fleet Foot: flat +MovementSpeed.</summary>
public struct FleetFoot : IComponentData { public float MovementSpeed; }

/// <summary>Elemental Ward: non-Physical hits on the wearer deal DamageReduction less (0.15 = -15%), after resistances.</summary>
public struct ElementalWard : IComponentData { public float DamageReduction; }

/// <summary>Retaliation: every hit the wearer blocks (HitsAvoided.Blocks) gives ResourcePerBlock resource.</summary>
public struct Retaliation : IComponentData { public float ResourcePerBlock; }

/// <summary>Lingering Grace: +BuffDuration on buffs the wearer gets, but skills cost CostIncrease more (0.2 = +20%).</summary>
public struct LingeringGrace : IComponentData
{
    public float BuffDuration;
    public float CostIncrease;
}

/// <summary>Steadfast: debuffs on the wearer run out DebuffReduction sooner (0.2 = 20% shorter), but ArmorPenalty less armor.</summary>
public struct Steadfast : IComponentData
{
    public float DebuffReduction;
    public int ArmorPenalty;
}

/// <summary>Soul Harvest: each enemy that dies within Radius gives HealthShare of max health and ResourceShare of max resource.</summary>
public struct SoulHarvest : IComponentData
{
    public float Radius;
    public float HealthShare;       // 0.01 = 1%
    public float ResourceShare;
}

/// <summary>Ricochet: projectiles bounce Bounces more times.</summary>
public struct Ricochet : IComponentData { public int Bounces; }

/// <summary>Giant Slayer: the wearer's hits on dungeon bosses (DungeonBoss) deal DamageBonus more.</summary>
public struct GiantSlayer : IComponentData { public float DamageBonus; }

/// <summary>Expanse: +AreaPerIntelligence area of effect per point of Intelligence (0.005 = +0.5%).</summary>
public struct Expanse : IComponentData { public float AreaPerIntelligence; }

/// <summary>Inner Fire: when the wearer is Frozen and Remaining is 0, the freeze breaks at once and Remaining starts at Cooldown.</summary>
public struct InnerFire : IComponentData
{
    public float Cooldown;
    public float Remaining;         // Seconds until it can thaw again
}

/// <summary>Long Reach: melee attacks land WeaponReach meters further (unarmed too).</summary>
public struct LongReach : IComponentData { public float WeaponReach; }

/// <summary>Frost Breaker: skills tagged Invulnerable can be used while Frozen (SkillActivationSystem).</summary>
public struct FrostBreaker : IComponentData { }

/// <summary>Brawn: +HealthPerStrength max health per point of Strength.</summary>
public struct Brawn : IComponentData { public float HealthPerStrength; }

/// <summary>Steady Pulse: health regeneration is always HealthRegeneration per second, and no other healing lands.</summary>
public struct SteadyPulse : IComponentData { public float HealthRegeneration; }

/// <summary>Bloodletting: +Health and +LifeOnHit, but the wearer loses HealthLossPerSecond (never below 1 health).</summary>
public struct Bloodletting : IComponentData
{
    public float HealthLossPerSecond;
    public float Health;
    public float LifeOnHit;
}

/// <summary>
/// Raise Dead: a unit on the wearer's side (players too) that dies within Radius gets back up at full health instead,
/// sinking into the ground and rising over RiseDuration, invulnerable and unable to act meanwhile (no experience, loot,
/// kill or player death for that death). It's then Risen for RisenDuration and can't be raised again until that runs
/// out. Units with Raise Dead aren't raised.
/// </summary>
public struct RaiseDead : IComponentData
{
    public float Radius;
    public float RiseDuration;
    public float RiseDepth;
    public float RisenDuration;
}

/// <summary>Frost Aura: every TickRate seconds, units on the other side within Radius get ChillPerTick chill stacks.</summary>
public struct FrostAura : IComponentData
{
    public float Radius;
    public int ChillPerTick;
    public float TickRate;
    public float Elapsed;
}

// Resource types, added by CharacterManager from a ResourceDefinition asset
public struct Mana : IComponentData
{
    public float MaxResource;
    public float Regeneration;
}
public struct Rage : IComponentData
{
    public float MaxResource;
    public float Regeneration;
    public float ResourcePerHit;
}
public struct Focus : IComponentData
{
    public float MaxResource;
    public float Regeneration;
    // Added to the regeneration multiplier while standing still or channeling, 0.2 = +20%
    public float StandingStillRegenerationMultiplier;
}
public struct Energy : IComponentData
{
    public float MaxResource;
    public float Regeneration;
    public float ResourceOnSkillUse;
}
public struct Arcane : IComponentData
{
    public float MaxResource;
    public float Regeneration;
}

// Class, added by CharacterManager from a CharacterClass asset
public struct ClassAttributes : IComponentData
{
    public int StrengthPerLevel;
    public int AgilityPerLevel;
    public int IntelligencePerLevel;
}

public struct Golem : IComponentData
{
    // Can't regenerate hp
    public float MaxHealthMultiplier;
    public float PhysicalResistanceMultiplier;
}

public struct Huskar : IComponentData
{
    //Skills costs health instead of mana
}

public struct Medusa : IComponentData
{
    //Damage removes mana before health
}

public struct Balance : IComponentData
{
    // Damage bonus per point of the lowest of Strength, Agility and Intelligence
    public float DamagePerLowestAttribute;
}

public struct Ghost : IComponentData
{
    // Phased while Invulnerable
}

public struct PixieDust : IComponentData
{
    // Added to the health and resource regeneration multipliers while Invulnerable, 2 = +200%
    public float RegenerationMultiplier;
}

public struct Quickening : IComponentData
{
    // Cooldown reduction from Agility: Agility × this / (1 + Agility × this), so it never reaches 100% on its own
    public float CooldownPerAgility;
}

public struct Recharge : IComponentData
{
    public float ResourcePerTrigger;    // Resource spent on skills for each cooldown cut
    public float CooldownReduction;     // Seconds taken off one random skill's remaining cooldown
    public float Spent;                 // Toward the next cut
    public Unity.Mathematics.Random Random;
}

/// <summary>The wearer's companions' hits use its Life on Hit, Resource on Hit and Resource Steal (OnHitSystem).</summary>
public struct BloodPact : IComponentData { }

public struct Bulwark : IComponentData
{
    public float FrontReduction;    // Hits from in front, 0.4 = -40%
    public float BackIncrease;      // Hits from behind, 0.5 = +50%
}

public struct Bloodrush : IComponentData
{
    public float AttackSpeedPerStack;   // 0.03 = +3%
    public int MaxStacks;
    public float Duration;              // Seconds BloodrushBuff lasts after the last death
}

public struct Prism : IComponentData
{
    public float DamageBonus;           // Of PrismBuff, 0.2 = +20%
    public float Duration;              // Seconds PrismBuff lasts after the last change of element
    public bool HasElement;             // False until the first hit
    public DamageType LastElement;
}

public struct Anchor : IComponentData
{
    public int ArmorPerStack;
    public int MaxStacks;
    public float SecondsPerStack;       // Of standing still
    public float Elapsed;               // Toward the next stack
}

public struct Brawler : IComponentData
{
    public float DamageBonus;           // 0.2 = +20%
    public float Radius;
}

public struct Brittle : IComponentData
{
    public float DamageBonus;           // 0.3 = +30%
}

/// <summary>
/// Shadow Priest: the wearer's share of Intelligence in Strength + Intelligence (Int / (Str + Int), 0 without either)
/// lowers all their damage by that share, and the same share of the damage they deal (after the reduction; not their
/// companions') heals them and every ally within Range, split evenly, as dark healing orbs flying back from the enemy
/// hit hardest. Healing is merged: the first damage sends at once, and the rest gathers for SendInterval (ShadowPriestSystem).
/// </summary>
/// <summary>Ambidextrous: AgilityForStrength of Agility also counts toward Strength requirements (StatBlock.AgilityForStrength).</summary>
public struct Ambidextrous : IComponentData
{
    public float AgilityForStrength;    // 0.5 = half of Agility
}

/// <summary>Momentum of Mind: IntelligencePerCooldown for each of the unit's skills on cooldown right now.</summary>
public struct MomentumOfMind : IComponentData
{
    public float IntelligencePerCooldown;
}

public struct ShadowPriest : IComponentData
{
    public float Range;             // Meters around the wearer an ally can be
    public float SendInterval;      // Seconds healing gathers before the next orbs fly
    public float ProjectileSpeed;

    // Running state
    public float Pending;           // Healing gathered, not sent yet
    public float Wait;              // Seconds until orbs can fly again
    public float3 Origin;           // Where they fly from: the enemy that gave the most healing since the last orbs
    public float OriginHeal;
}

public struct Meditation : IComponentData
{
    public float DamageReduction;       // 0.2 = -20%
    public float HealthRegeneration;
}

public struct Afterglow : IComponentData
{
    public float DamageBonus;           // Of AfterglowBuff, 0.15 = +15%
    public float Duration;              // Seconds AfterglowBuff lasts after the last skill tagged Cooldown
}

public struct LifeLink : IComponentData
{
    public float Range;     // Meters from the wearer to a player it can link to
    public float TickRate;  // Seconds between payouts of its regeneration
    public Entity Target;   // The player it's linked to, Entity.Null: none (LifeLinkSystem)
}

public struct PackInstinct : IComponentData
{
    public float Radius;                // Meters from the wearer
    public float CriticalChanceBonus;   // Of PackInstinctBuff, 0.1 = +10%
}

public struct BoneWard : IComponentData
{
    public float Radius;            // Meters from the wearer
    public float ColdResistance;    // Added to ResistanceAuraBuff by each wearer
}

public struct FesteringHorde : IComponentData
{
    public float Radius;            // Meters from the wearer
    public float PoisonResistance;  // Added to ResistanceAuraBuff by each wearer
}

public struct Quarry : IComponentData
{
    public float Radius;            // Meters from the wearer a target is picked in and kept in
    public float DamagePenalty;     // To enemies other than the target, 0.3 = -30%
    public float ResourceRefund;    // Part of maximum resource when the target dies, 0.2 = 20%
    public Entity Target;           // Entity.Null: none (QuarrySystem)
    public Unity.Mathematics.Random Random;
}
