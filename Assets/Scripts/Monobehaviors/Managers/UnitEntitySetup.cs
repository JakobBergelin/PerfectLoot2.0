using System.Collections.Generic;
using Passives;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Physics.GraphicsIntegration;

/// <summary>
/// Adds the combat components every unit (player or enemy) needs to a spawned visual-only entity:
/// stats, health, damage buffers, status effects and knockback. PlayerEntitySetup and EnemyEntitySetup add the rest.
/// </summary>
public static class UnitEntitySetup
{
    public static void AddCombatComponents(EntityManager entityManager, Entity entity, StatBlock baseStats)
    {
        // Stats. CalculatedStats starts at the base values so the first frame before stats are calculated is sane.
        AddOrSet(entityManager, entity, new BaseStats { Value = baseStats });
        AddOrSet(entityManager, entity, new EquipmentStats());
        AddOrSet(entityManager, entity, new EquippedGear());
        AddOrSet(entityManager, entity, new CalculatedStats { Value = baseStats });
        AddOrSet(entityManager, entity, new MovementSpeed { Value = baseStats.MovementSpeed });
        AddOrSet(entityManager, entity, new Armor { Value = baseStats.Armor });

        // Health. Starts at base health so CheckDeathSystem doesn't kill it before the first stat calculation;
        // FillHealthAndResource then fills it to the calculated max.
        float health = math.max(1f, baseStats.Health);
        AddOrSet(entityManager, entity, new Health { MaxValue = health, CurrentValue = health });
        AddOrSet(entityManager, entity, new HealthRegeneration { Value = baseStats.HealthRegeneration });
        AddBuffer<DamageInstance>(entityManager, entity);
        AddBuffer<HealingInstance>(entityManager, entity);
        AddBuffer<PeriodicHealingInstance>(entityManager, entity);
        AddBuffer<PeriodicDamageInstance>(entityManager, entity);
        AddBuffer<CalculatedDamageInstance>(entityManager, entity);
        AddOrSet(entityManager, entity, new Knockback());
        AddOrSet(entityManager, entity, new LastHit());
        AddOrSet(entityManager, entity, new CombatTimer());
        AddOrSet(entityManager, entity, new Barrier());
        AddOrSet(entityManager, entity, new HitsAvoided());
        AddOrSet(entityManager, entity, new AttackRecovery());
        AddBuffer<ChargedInstance>(entityManager, entity);

        // Buffs and debuffs: every effect component is present but disabled until applied
        AddDisabled(entityManager, entity, new BrokenPromisesBuff());
        AddDisabled(entityManager, entity, new DeathsDoorBuff());
        AddDisabled(entityManager, entity, new CounterStrikeCharge());
        AddDisabled(entityManager, entity, new Refraction());
        AddDisabled(entityManager, entity, new Invulnerable());
        AddDisabled(entityManager, entity, new ShadowstepBuff());
        AddDisabled(entityManager, entity, new ChargeBuff());
        AddDisabled(entityManager, entity, new FrostLanceBuff());
        AddDisabled(entityManager, entity, new BloodRiteBuff());
        AddDisabled(entityManager, entity, new BearFormBuff());
        AddDisabled(entityManager, entity, new LightbringerBuff());
        AddDisabled(entityManager, entity, new Risen());
        AddDisabled(entityManager, entity, new BloodrushBuff());
        AddDisabled(entityManager, entity, new PrismBuff());
        AddDisabled(entityManager, entity, new AnchorBuff());
        AddDisabled(entityManager, entity, new MomentumBuff());
        AddDisabled(entityManager, entity, new AsceticBuff());
        AddDisabled(entityManager, entity, new AfterglowBuff());
        AddDisabled(entityManager, entity, new PackInstinctBuff());
        AddDisabled(entityManager, entity, new LifeLinkBuff());
        AddDisabled(entityManager, entity, new StasisBuff());
        AddOrSet(entityManager, entity, new ResistanceAuraBuff());
        AddDisabled(entityManager, entity, new Bleeding());
        AddBuffer<BleedInstance>(entityManager, entity);
        AddDisabled(entityManager, entity, new Burning());
        AddBuffer<BurnInstance>(entityManager, entity);
        AddDisabled(entityManager, entity, new Poisoned());
        AddDisabled(entityManager, entity, new PoisonMark());
        AddDisabled(entityManager, entity, new ThrallMark());
        AddDisabled(entityManager, entity, new Exposed());
        AddDisabled(entityManager, entity, new Chilled());
        AddDisabled(entityManager, entity, new Frozen());
        AddDisabled(entityManager, entity, new Conductive());
        AddDisabled(entityManager, entity, new Sundered());
        // One-frame event for mobility skills (Dash, ...), read by Refractionist and similar
        AddDisabled(entityManager, entity, new MobilitySkillUsed());
        AddDisabled(entityManager, entity, new MeleeAttackUsed());
        if (!entityManager.HasBuffer<SkillCastRequest>(entity)) entityManager.AddBuffer<SkillCastRequest>(entity);
        AddOrSet(entityManager, entity, new MovementModifiers { SpeedMultiplier = 1f });
        AddOrSet(entityManager, entity, new EffectDamageText());

        // Kinematic bodies: the physics solver never pushes, drops or launches units. UnitMoverSystem moves them (collide
        // and slide, floor follow) from UnitMotion; their colliders still take hits and block. The baked weight is kept
        // in BodyMass for knockback (an enemy definition overrides it).
        float inverseMass = 1f;
        if (entityManager.HasComponent<PhysicsMass>(entity))
        {
            var mass = entityManager.GetComponentData<PhysicsMass>(entity);
            if (mass.InverseMass > 0f) inverseMass = mass.InverseMass;
            mass.InverseMass = 0f;
            mass.InverseInertia = float3.zero;
            entityManager.SetComponentData(entity, mass);
        }
        if (entityManager.HasComponent<PhysicsVelocity>(entity)) entityManager.SetComponentData(entity, new PhysicsVelocity());
        if (entityManager.HasComponent<PhysicsVelocity>(entity)) AddOrSet(entityManager, entity, new PhysicsGravityFactor { Value = 0f });
        // Moved every rendered frame now: the Rigidbody's baked smoothing would draw it at the last physics step instead
        if (entityManager.HasComponent<PhysicsGraphicalSmoothing>(entity)) entityManager.RemoveComponent<PhysicsGraphicalSmoothing>(entity);
        if (entityManager.HasComponent<PhysicsGraphicalInterpolationBuffer>(entity)) entityManager.RemoveComponent<PhysicsGraphicalInterpolationBuffer>(entity);
        AddOrSet(entityManager, entity, new BodyMass { InverseMass = inverseMass });
        AddOrSet(entityManager, entity, new UnitMotion());
        AddDisabled(entityManager, entity, new WaterWalking());
        AddDisabled(entityManager, entity, new Phased());

        // Fill health (and resource) once the stats have been calculated
        AddOrSet(entityManager, entity, new FillHealthAndResource());
    }

    /// <summary>The same passives on a player, companion or enemy. After its other components.</summary>
    public static void AddPassives(EntityManager entityManager, Entity entity, List<PassiveSkill> passives)
    {
        foreach (var passive in passives)
            if (passive != null) passive.Apply(entityManager, entity);
    }

    public static void AddOrSet<T>(EntityManager entityManager, Entity entity, T data) where T : unmanaged, IComponentData
    {
        if (!entityManager.HasComponent<T>(entity))
            entityManager.AddComponentData(entity, data);
        else if (!ComponentType.ReadWrite<T>().IsZeroSized)
            entityManager.SetComponentData(entity, data);
    }

    public static void AddDisabled<T>(EntityManager entityManager, Entity entity, T data) where T : unmanaged, IComponentData, IEnableableComponent
    {
        AddOrSet(entityManager, entity, data);
        entityManager.SetComponentEnabled<T>(entity, false);
    }

    public static void AddBuffer<T>(EntityManager entityManager, Entity entity) where T : unmanaged, IBufferElementData
    {
        if (!entityManager.HasBuffer<T>(entity))
            entityManager.AddBuffer<T>(entity);
    }
}
