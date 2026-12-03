using Unity.Entities;
using Unity.Mathematics;

/// <summary>
/// Every stat a unit can have. Shared by BaseStats, EquipmentStats and CalculatedStats.
/// Percentages are fractions: 0.1 = 10%.
/// </summary>
[System.Serializable]
public struct StatBlock
{
    public float Strength;
    public float Agility;
    public float Intelligence;

    public float WeaponDamage;
    public float WeaponDamageRange;     // Weapon damage rolls are WeaponDamage +- this
    public float WeaponReach;           // How far in front of the unit melee attacks land; CombatSettings.UnarmedWeaponReach when 0
    public float WeaponCooldown;        // Multiplies the time between attacks (folded into AttackSpeed when stats are finalized); 1 when 0
    public float AttackSpeed;
    public float Damage;
    public float ElementalDamage;       // Extra damage on every non-Physical hit; adds to Damage, see DamageMultiplier
    public float FireDamage;
    public float ColdDamage;
    public float LightningDamage;
    public float PoisonDamage;

    public float Health;
    public float HealthRegeneration;
    public float Resource;
    public float ResourceRegeneration;
    public float OutOfCombatHealthRegeneration;     // Per second, added to HealthRegeneration while out of combat (CombatTimer)
    public float OutOfCombatResourceRegeneration;   // Per second, added to ResourceRegeneration while out of combat (CombatTimer)
    public float ResourceCostReduction;
    public float ResourceOnHit;         // Resource gained on every main hit (OnHitSystem); not taken from the target
    public float ResourceOnCrit;        // Resource gained on every critical main hit (OnHitSystem); not taken from the target
    public float ResourceSteal;         // Resource taken from the target on every main hit and given to this unit (OnHitSystem)
    public float LifeOnHit;

    public int Pierce;
    public int Bounces;
    public float ProjectileSpeed;       // Projectiles this unit spawns fly this much faster (negative: slower)
    public int Armor;
    public float ArmorPierce;           // Armor ignored on the targets of this unit's physical hits (flat, before their multipliers)

    public float MovementSpeed;
    public float AreaOfEffect;
    public float Knockback;             // This unit's hits push (or pull) this much further: 0.2 = +20%; see KnockbackMultiplier
    public float CooldownReduction;     // Shorter skill cooldowns (Dash, Teleport...); repeated attacks (Fireball...) use AttackSpeed. See SkillUtil.Cooldown
    public float BuffDuration;          // Buffs received last this much longer (negative: shorter); see EffectApply.BuffDuration
    public float PickupRange;           // Meters added to how far away gold is picked up (GroundLootManager); not scaled by AreaOfEffect

    public float ColdResistance;
    public float FireResistance;
    public float PoisonResistance;
    public float LightningResistance;
    public float AllResistance;

    public float CriticalChance;
    public float CriticalDamage;
    public float BlockChance;
    public float DodgeChance;
    public float ProjectileDamageReduction;    // Less damage from projectiles' hits: 0.2 = -20% (no cap; 1 or more takes none)
    public float MeleeDamageReduction;         // Less damage from enemies' melee hits, the same way
    public float AgilityForStrength;           // Share of Agility that also counts toward Strength requirements (Ambidextrous: 0.5); not an affix

    // Elemental conversion legendary powers: every hit and area of this unit's Elemental skills deals ConvertDamageTo instead.
    // Set each frame by ElementalConversionSystem, not by items' stats (Add leaves them alone).
    [System.NonSerialized] public bool ConvertsDamage;
    [System.NonSerialized] public DamageType ConvertDamageTo;

    // Channeled skills cost this much more (0.3 = 30% more, negative: cheaper), see SkillUtil.ChannelCost.
    // Set each frame by AfterburnerStatsSystem, not by items' stats (Add leaves it alone).
    [System.NonSerialized] public float ChannelCostChange;

    // Lightbringer: hits of this unit's Melee Physical skills deal ConvertMeleeTo, ahead of the conversion above.
    // Set each frame by LightbringerStatsSystem (Add leaves them alone).
    [System.NonSerialized] public bool ConvertsMelee;
    [System.NonSerialized] public DamageType ConvertMeleeTo;

    /// <summary>The damage type a hit of type from one of this unit's Elemental skills deals (type itself without a conversion).</summary>
    public DamageType ConvertedType(DamageType type) => ConvertsDamage ? ConvertDamageTo : type;

    /// <summary>
    /// The damage type a hit of type from a skill with these tags deals: Melee Physical skills' first take ConvertMeleeTo,
    /// and only Elemental skills take the elemental conversion. Anything else (item powers, untagged hits) keeps type.
    /// </summary>
    public DamageType ConvertedType(DamageType type, SkillTags tags) =>
        ConvertsMelee && type == DamageType.Physical && (tags & MeleePhysical) == MeleePhysical ? ConvertMeleeTo
        : (tags & SkillTags.Elemental) != 0 ? ConvertedType(type) : type;

    const SkillTags MeleePhysical = SkillTags.Melee | SkillTags.Physical;

    /// <summary>What the radius of this unit's attacks and areas is multiplied by: 1 + AreaOfEffect, never below 0.</summary>
    public float AreaMultiplier => math.max(0f, 1f + AreaOfEffect);
    /// <summary>What the HitForce of this unit's hits is multiplied by: 1 + Knockback, never below 0.</summary>
    public float KnockbackMultiplier => math.max(0f, 1f + Knockback);

    /// <summary>
    /// What a hit of this damage type is multiplied by: 1 + Damage, plus ElementalDamage for non-Physical types, plus
    /// the type's own damage %. All additive.
    /// </summary>
    public float DamageMultiplier(DamageType type)
    {
        float bonus = Damage + type switch
        {
            DamageType.Fire => ElementalDamage + FireDamage,
            DamageType.Cold => ElementalDamage + ColdDamage,
            DamageType.Lightning => ElementalDamage + LightningDamage,
            DamageType.Poison => ElementalDamage + PoisonDamage,
            _ => 0f
        };
        return 1f + bonus;
    }

    /// <summary>
    /// Combines two reductions or chances (cooldown and cost reduction, block, dodge, melee and projectile damage
    /// reduction): the second only takes its share of what the first left, so 50% and 50% make 75%, never 100%.
    /// </summary>
    public static float Stack(float total, float value) => 1f - (1f - total) * (1f - value);

    /// <summary>Undoes Stack: takes value back out of total.</summary>
    public static float Unstack(float total, float value) => value >= 1f ? 0f : 1f - (1f - total) / (1f - value);

    public void Add(in StatBlock other)
    {
        Strength += other.Strength;
        Agility += other.Agility;
        Intelligence += other.Intelligence;

        WeaponDamage += other.WeaponDamage;
        WeaponDamageRange += other.WeaponDamageRange;
        WeaponReach += other.WeaponReach;
        WeaponCooldown += other.WeaponCooldown;
        AttackSpeed += other.AttackSpeed;
        Damage += other.Damage;
        ElementalDamage += other.ElementalDamage;
        FireDamage += other.FireDamage;
        ColdDamage += other.ColdDamage;
        LightningDamage += other.LightningDamage;
        PoisonDamage += other.PoisonDamage;

        Health += other.Health;
        HealthRegeneration += other.HealthRegeneration;
        Resource += other.Resource;
        ResourceRegeneration += other.ResourceRegeneration;
        OutOfCombatHealthRegeneration += other.OutOfCombatHealthRegeneration;
        OutOfCombatResourceRegeneration += other.OutOfCombatResourceRegeneration;
        ResourceCostReduction = Stack(ResourceCostReduction, other.ResourceCostReduction);
        ResourceOnHit += other.ResourceOnHit;
        ResourceOnCrit += other.ResourceOnCrit;
        ResourceSteal += other.ResourceSteal;
        LifeOnHit += other.LifeOnHit;

        Pierce += other.Pierce;
        Bounces += other.Bounces;
        ProjectileSpeed += other.ProjectileSpeed;
        Armor += other.Armor;
        ArmorPierce += other.ArmorPierce;

        MovementSpeed += other.MovementSpeed;
        AreaOfEffect += other.AreaOfEffect;
        Knockback += other.Knockback;
        CooldownReduction = Stack(CooldownReduction, other.CooldownReduction);
        BuffDuration += other.BuffDuration;
        PickupRange += other.PickupRange;

        ColdResistance += other.ColdResistance;
        FireResistance += other.FireResistance;
        PoisonResistance += other.PoisonResistance;
        LightningResistance += other.LightningResistance;
        AllResistance += other.AllResistance;

        CriticalChance += other.CriticalChance;
        CriticalDamage += other.CriticalDamage;
        BlockChance = Stack(BlockChance, other.BlockChance);
        DodgeChance = Stack(DodgeChance, other.DodgeChance);
        ProjectileDamageReduction = Stack(ProjectileDamageReduction, other.ProjectileDamageReduction);
        MeleeDamageReduction = Stack(MeleeDamageReduction, other.MeleeDamageReduction);
        AgilityForStrength += other.AgilityForStrength;
    }

    /// <summary>Undoes Add (the character panel's swap preview takes one set of equipment stats out). Keep in step with Add.</summary>
    public void Subtract(in StatBlock other)
    {
        Strength -= other.Strength;
        Agility -= other.Agility;
        Intelligence -= other.Intelligence;

        WeaponDamage -= other.WeaponDamage;
        WeaponDamageRange -= other.WeaponDamageRange;
        WeaponReach -= other.WeaponReach;
        WeaponCooldown -= other.WeaponCooldown;
        AttackSpeed -= other.AttackSpeed;
        Damage -= other.Damage;
        ElementalDamage -= other.ElementalDamage;
        FireDamage -= other.FireDamage;
        ColdDamage -= other.ColdDamage;
        LightningDamage -= other.LightningDamage;
        PoisonDamage -= other.PoisonDamage;

        Health -= other.Health;
        HealthRegeneration -= other.HealthRegeneration;
        Resource -= other.Resource;
        ResourceRegeneration -= other.ResourceRegeneration;
        OutOfCombatHealthRegeneration -= other.OutOfCombatHealthRegeneration;
        OutOfCombatResourceRegeneration -= other.OutOfCombatResourceRegeneration;
        ResourceCostReduction = Unstack(ResourceCostReduction, other.ResourceCostReduction);
        ResourceOnHit -= other.ResourceOnHit;
        ResourceOnCrit -= other.ResourceOnCrit;
        ResourceSteal -= other.ResourceSteal;
        LifeOnHit -= other.LifeOnHit;

        Pierce -= other.Pierce;
        Bounces -= other.Bounces;
        ProjectileSpeed -= other.ProjectileSpeed;
        Armor -= other.Armor;
        ArmorPierce -= other.ArmorPierce;

        MovementSpeed -= other.MovementSpeed;
        AreaOfEffect -= other.AreaOfEffect;
        Knockback -= other.Knockback;
        CooldownReduction = Unstack(CooldownReduction, other.CooldownReduction);
        BuffDuration -= other.BuffDuration;
        PickupRange -= other.PickupRange;

        ColdResistance -= other.ColdResistance;
        FireResistance -= other.FireResistance;
        PoisonResistance -= other.PoisonResistance;
        LightningResistance -= other.LightningResistance;
        AllResistance -= other.AllResistance;

        CriticalChance -= other.CriticalChance;
        CriticalDamage -= other.CriticalDamage;
        BlockChance = Unstack(BlockChance, other.BlockChance);
        DodgeChance = Unstack(DodgeChance, other.DodgeChance);
        ProjectileDamageReduction = Unstack(ProjectileDamageReduction, other.ProjectileDamageReduction);
        MeleeDamageReduction = Unstack(MeleeDamageReduction, other.MeleeDamageReduction);
        AgilityForStrength -= other.AgilityForStrength;
    }
}

public struct BaseStats : IComponentData
{
    public StatBlock Value;
}

/// <summary>Summed stats of all equipped items. Written by InventoryManager when equipment changes.</summary>
public struct EquipmentStats : IComponentData
{
    public StatBlock Value;
}

/// <summary>
/// The kinds of the equipped weapon and offhand, for skills that need one (Skill.RequiredGear, SkillActivationSystem).
/// Written by InventoryManager with EquipmentStats; Mirror Image copies get their owner's.
/// </summary>
public struct EquippedGear : IComponentData
{
    public Equipment.GearKinds Kinds;
}

/// <summary>
/// Reset to BaseStats every frame, then built up by the systems in CalculateStatsSystemGroup. A player's are sent to every
/// machine, for its character panel and the unit panel.
/// </summary>
public struct CalculatedStats : IComponentData
{
    [Unity.NetCode.GhostField] public StatBlock Value;
    [Unity.NetCode.GhostField] public bool PierceOnCrit;
    [Unity.NetCode.GhostField] public float AlwaysAffordableCost;  // One-off skill costs up to this can be paid without enough resource (Bottomless)
    [Unity.NetCode.GhostField] public float CooldownDamage;        // Extra damage per second of a skill's base cooldown (Patience), see SkillUtil.CooldownDamage
}

public struct MovementSpeed : IComponentData
{
    public float Value;
}

public struct Armor : IComponentData
{
    public int Value;
    public float PhysicalResistanceMultiplier;

    public float PhysicalResistance;
}
