using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.NetCode;

/// <summary>
/// On player ghosts (and Mirror Image copies, made from the same prefab): what the player is doing, for its animation and
/// effects on every machine (RigidAnimationSystem, VfxSystem). The host fills it from the player's skills and passives,
/// which only it has. Casts counts up each time a skill is used (a fireball, a barrage bolt, a punch), with the skill.
/// Portal is the one field set elsewhere (NetPortal), and kept here: the portal the player chose.
/// </summary>
public struct NetPlayerActions : IComponentData
{
    // States: what the player is doing (held or lasting actions)
    public const ushort Dashing = 1, Spinning = 2, Winding = 4, Channeling = 8, Guarding = 16, Rolling = 32, Flying = 64,
        Phasing = 128, Hooking = 256, Leaping = 512;
    // Auras: lasting effects on the player
    public const byte Invulnerable = 1, Immolating = 2, GaleWard = 4, GaleWardReversed = 8, BarrageOn = 16, Empowered = 32,
        Shadowed = 64, Frenzied = 128;
    // Stance values (Stances skill); 0 is none
    public const byte StanceStrength = 1, StanceAgility = 2, StanceIntelligence = 3;
    // Forms: what the player is turned into or holds (FormVisualSystem)
    public const byte FormBear = 1, FormLightbringer = 2;

    /// <summary>Dashing (Dash, Charge), Spinning (Whirlwind), Winding (Fireball held), Channeling (Flamethrower, Tesla Coil),
    /// Guarding (Shield Wall raised), Rolling (Sonic Ball), Flying (Ball Lightning), Phasing (Phantom Edge flurry),
    /// Hooking (Hookshot Slash: hook out or pulling).</summary>
    [GhostField] public ushort States;
    /// <summary>Invulnerable, Immolating, GaleWard (with GaleWardReversed when it turns the other way), BarrageOn (toggle),
    /// Empowered (Blood Rite buff), Shadowed (Shadowstep buff), Frenzied (Frenzy buff).</summary>
    [GhostField] public byte Auras;
    [GhostField] public byte Stance;
    /// <summary>FormBear (Bear Form buff: the model is a bear), FormLightbringer (Lightbringer buff: a sword of light in hand).</summary>
    [GhostField] public byte Forms;
    /// <summary>
    /// The element the player's skills' damage is converted to (an elemental conversion legendary: every skill; with
    /// Lightbringer, Melee Physical skills take ConvertMelee first), as DamageType + 1, or 0 for none. For their
    /// effects' colors and style (VfxSystem).
    /// </summary>
    [GhostField] public byte Convert;
    [GhostField] public byte ConvertMelee;
    /// <summary>Counts up each time the player uses a skill; CastSkill is the last one used (a SkillType).</summary>
    [GhostField] public byte Casts;
    [GhostField] public byte CastSkill;
    /// <summary>While Hooking: where the hook is.</summary>
    [GhostField(Quantization = 100)] public float3 HookPoint;
    /// <summary>The enemy its Quarry passive marks, or Entity.Null.</summary>
    [GhostField] public Entity QuarryTarget;
    /// <summary>The ally its Lifeline heals while channeling (Channeling is set too), or Entity.Null.</summary>
    [GhostField] public Entity LifelineTarget;
    /// <summary>The ally its last Stasis holds while it lasts, or Entity.Null.</summary>
    [GhostField] public Entity StasisTarget;
    /// <summary>The portal (its scene) the player chose and stands at, or empty (NetPortal; PortalHUD shows it).</summary>
    [GhostField] public FixedString64Bytes Portal;

    public bool Has(ushort state) => (States & state) != 0;
    public bool HasAura(byte aura) => (Auras & aura) != 0;
    public bool HasForm(byte form) => (Forms & form) != 0;

    /// <summary>The element a hit of type from one of the player's Elemental skills really deals: StatBlock.ConvertedType, on every machine.</summary>
    public DamageType ConvertedType(DamageType type) => Convert > 0 ? (DamageType)(Convert - 1) : type;

    /// <summary>The element a hit of type from one of the player's skills with these tags really deals: StatBlock.ConvertedType, on every machine.</summary>
    public DamageType ConvertedType(DamageType type, SkillTags tags) =>
        ConvertMelee > 0 && type == DamageType.Physical && (tags & (SkillTags.Melee | SkillTags.Physical)) == (SkillTags.Melee | SkillTags.Physical)
            ? (DamageType)(ConvertMelee - 1)
            : (tags & SkillTags.Elemental) != 0 ? ConvertedType(type) : type;
}

/// <summary>
/// The host: fills each player's NetPlayerActions from its skills' own state (read only), skill uses and Quarry. Phasing
/// hides the Invulnerable aura: Phantom Edge keeps its caster invulnerable while it's gone.
/// </summary>
[UpdateInGroup(typeof(HealthAndResourceSystemGroup), OrderLast = true)]
[WorldSystemFilter(GameWorlds.Server)]
[BurstCompile]
public partial struct NetPlayerActionsWriteSystem : ISystem
{
    [BurstCompile]
    public void OnUpdate(ref SystemState state)
    {
        var dashes = SystemAPI.GetComponentLookup<Dash>(true);
        var charges = SystemAPI.GetComponentLookup<Charge>(true);
        var whirlwinds = SystemAPI.GetComponentLookup<Whirlwind>(true);
        var fireballs = SystemAPI.GetComponentLookup<FireBall>(true);
        var flamethrowers = SystemAPI.GetComponentLookup<Flamethrower>(true);
        var teslaCoils = SystemAPI.GetComponentLookup<TeslaCoil>(true);
        var starfalls = SystemAPI.GetComponentLookup<Starfall>(true);
        var shieldWalls = SystemAPI.GetComponentLookup<ShieldWall>(true);
        var sonicBalls = SystemAPI.GetComponentLookup<SonicBall>(true);
        var ballLightnings = SystemAPI.GetComponentLookup<BallLightning>(true);
        var flurries = SystemAPI.GetComponentLookup<PhantomEdgeFlurry>(true);
        var hookshots = SystemAPI.GetComponentLookup<HookshotSlash>(true);
        var leaps = SystemAPI.GetComponentLookup<Leap>(true);
        var lunges = SystemAPI.GetComponentLookup<Lunge>(true);
        var invulnerables = SystemAPI.GetComponentLookup<Invulnerable>(true);
        var immolations = SystemAPI.GetComponentLookup<Immolation>(true);
        var galeWards = SystemAPI.GetComponentLookup<GaleWard>(true);
        var barrages = SystemAPI.GetComponentLookup<Barrage>(true);
        var bloodRites = SystemAPI.GetComponentLookup<BloodRiteBuff>(true);
        var shadowsteps = SystemAPI.GetComponentLookup<ShadowstepBuff>(true);
        var frenzies = SystemAPI.GetComponentLookup<Frenzy>(true);
        var bears = SystemAPI.GetComponentLookup<BearFormBuff>(true);
        var lightbringers = SystemAPI.GetComponentLookup<LightbringerBuff>(true);
        var stats = SystemAPI.GetComponentLookup<CalculatedStats>(true);
        var quarries = SystemAPI.GetComponentLookup<Quarry>(true);
        var lifelines = SystemAPI.GetComponentLookup<Lifeline>(true);
        var stasises = SystemAPI.GetComponentLookup<Stasis>(true);
        var stasisBuffs = SystemAPI.GetComponentLookup<StasisBuff>(true);
        var skills = SystemAPI.GetBufferLookup<Skill>(true);
        foreach (var (actions, entity) in SystemAPI.Query<RefRW<NetPlayerActions>>().WithEntityAccess())
        {
            var value = actions.ValueRO;
            value.States = 0;
            if (dashes.HasComponent(entity) && dashes[entity].Dashing || charges.HasComponent(entity) && charges[entity].Charging
                || lunges.HasComponent(entity) && lunges[entity].Lunging) value.States |= NetPlayerActions.Dashing;
            if (whirlwinds.HasComponent(entity) && whirlwinds[entity].Spinning) value.States |= NetPlayerActions.Spinning;
            if (fireballs.HasComponent(entity) && fireballs.IsComponentEnabled(entity)) value.States |= NetPlayerActions.Winding;
            if (flamethrowers.HasComponent(entity) && flamethrowers[entity].Spraying || teslaCoils.HasComponent(entity) && teslaCoils[entity].Channeling
                || starfalls.HasComponent(entity) && starfalls[entity].Channeling)
                value.States |= NetPlayerActions.Channeling;
            if (shieldWalls.HasComponent(entity) && shieldWalls[entity].Raised) value.States |= NetPlayerActions.Guarding;
            if (sonicBalls.HasComponent(entity) && sonicBalls[entity].Rolling) value.States |= NetPlayerActions.Rolling;
            if (ballLightnings.HasComponent(entity) && ballLightnings[entity].Flying) value.States |= NetPlayerActions.Flying;
            if (flurries.HasComponent(entity) && flurries[entity].Active) value.States |= NetPlayerActions.Phasing;
            if (leaps.HasComponent(entity) && leaps[entity].Airborne) value.States |= NetPlayerActions.Leaping;
            if (hookshots.HasComponent(entity) && hookshots[entity].State != HookshotState.Idle)
            {
                value.States |= NetPlayerActions.Hooking;
                value.HookPoint = hookshots[entity].HookPosition;
            }

            value.Auras = 0;
            if (Enabled(invulnerables, entity) && !value.Has(NetPlayerActions.Phasing)) value.Auras |= NetPlayerActions.Invulnerable;
            if (immolations.HasComponent(entity) && immolations[entity].Active) value.Auras |= NetPlayerActions.Immolating;
            // Direction: 1 clockwise, -1 counter-clockwise (the second press), 0 off or paused for lack of resource
            float wind = galeWards.HasComponent(entity) ? galeWards[entity].Direction : 0f;
            if (wind != 0f) value.Auras |= NetPlayerActions.GaleWard;
            if (wind < 0f) value.Auras |= NetPlayerActions.GaleWardReversed;
            if (barrages.HasComponent(entity) && barrages[entity].Active) value.Auras |= NetPlayerActions.BarrageOn;
            if (Enabled(bloodRites, entity)) value.Auras |= NetPlayerActions.Empowered;
            if (Enabled(shadowsteps, entity)) value.Auras |= NetPlayerActions.Shadowed;
            if (frenzies.HasComponent(entity) && frenzies[entity].Active) value.Auras |= NetPlayerActions.Frenzied;

            value.Forms = 0;
            if (Enabled(bears, entity)) value.Forms |= NetPlayerActions.FormBear;
            if (Enabled(lightbringers, entity)) value.Forms |= NetPlayerActions.FormLightbringer;

            var s = stats.HasComponent(entity) ? stats[entity].Value : default;
            value.Convert = s.ConvertsDamage ? (byte)((int)s.ConvertDamageTo + 1) : (byte)0;
            value.ConvertMelee = s.ConvertsMelee ? (byte)((int)s.ConvertMeleeTo + 1) : (byte)0;

            value.Stance = 0;
            if (skills.HasBuffer(entity))
                foreach (var skill in skills[entity])
                {
                    // Stances' Variant: 0 Strength, 1 Agility, 2 Intelligence; it gives its bonus while usable
                    if (skill.Type == SkillType.Stances && skill.State.Usable)
                        value.Stance = (byte)(NetPlayerActions.StanceStrength + math.clamp(skill.State.Variant, 0, 2));
                    if (!skill.events.OnUsed) continue;
                    value.Casts++;
                    value.CastSkill = (byte)skill.Type;
                }
            value.QuarryTarget = quarries.HasComponent(entity) ? quarries[entity].Target : Entity.Null;
            value.LifelineTarget = lifelines.HasComponent(entity) ? lifelines[entity].Target : Entity.Null;
            if (value.LifelineTarget != Entity.Null) value.States |= NetPlayerActions.Channeling;
            var stasisTarget = stasises.HasComponent(entity) ? stasises[entity].Target : Entity.Null;
            value.StasisTarget = Enabled(stasisBuffs, stasisTarget) ? stasisTarget : Entity.Null;

            var old = actions.ValueRO;
            if (value.States != old.States || value.Auras != old.Auras || value.Stance != old.Stance || value.Forms != old.Forms || value.Convert != old.Convert || value.ConvertMelee != old.ConvertMelee || value.Casts != old.Casts ||
                value.CastSkill != old.CastSkill || !value.HookPoint.Equals(old.HookPoint) || value.QuarryTarget != old.QuarryTarget ||
                value.LifelineTarget != old.LifelineTarget || value.StasisTarget != old.StasisTarget)
                actions.ValueRW = value;
        }
    }

    static bool Enabled<T>(ComponentLookup<T> lookup, Entity entity) where T : unmanaged, IComponentData, IEnableableComponent =>
        lookup.HasComponent(entity) && lookup.IsComponentEnabled(entity);
}
