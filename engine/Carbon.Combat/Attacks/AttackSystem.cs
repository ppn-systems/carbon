// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Combat.Components;
using Carbon.Combat.Cooldowns;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Simulation.Clock;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Systems;
using Carbon.Simulation.World;

namespace Carbon.Combat.Attacks;

/// <summary>
/// Runs the attacks of a world, server-authoritative: advances every busy <see cref="AttackStateComponent"/> along its
/// <see cref="AttackTimeline"/>, has the rule of its kind move the attacker, follow the target and strike, keeps readiness,
/// cooldowns and interruption, and publishes <see cref="AttackPhaseChangedEvent"/> on every phase start, and once more
/// during the wind-up of an attack that stops following its target. Executes during <see cref="SimulationPhase.PreUpdate"/>; register it after the systems that start
/// attacks so the start tick counts as the first windup tick. Zero-allocation per tick.
/// </summary>
public sealed class AttackSystem : ISimulationSystem
{
    private readonly AttackProfile[] _profiles;
    private readonly MeleeAttackRule _melee;
    private readonly ProjectileAttackRule _projectile;
    private readonly SpellAttackRule _spell;
    private readonly LeapAttackRule _leap;
    private readonly BurningGround _burning;

    // The attackers of the running tick: effects may despawn some, which reorders the pool.
    private Entity[] _busy = new Entity[64];

    /// <summary>
    /// Initializes a new instance of the <see cref="AttackSystem"/> class with an immutable profile table.
    /// </summary>
    /// <param name="profiles">Attack profiles indexed by <see cref="AttackStateComponent.ProfileId"/>.</param>
    /// <param name="effects">Hit / projectile side effects.</param>
    /// <exception cref="ArgumentException">Thrown when a profile fails <see cref="AttackProfile.Validate"/>.</exception>
    public AttackSystem(ReadOnlySpan<AttackProfile> profiles, IAttackEffects effects)
    {
        ArgumentNullException.ThrowIfNull(effects);
        AttackStrikes strikes = new(effects);
        _melee = new MeleeAttackRule(strikes);
        _projectile = new ProjectileAttackRule(effects);
        _burning = new BurningGround(effects);
        _spell = new SpellAttackRule(strikes, _burning);
        _leap = new LeapAttackRule(strikes);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(profiles.Length, ushort.MaxValue + 1);
        for (int i = 0; i < profiles.Length; i++)
        {
            profiles[i].Validate();
        }

        _profiles = profiles.ToArray();
    }

    /// <inheritdoc/>
    public SimulationPhase Phase => SimulationPhase.PreUpdate;

    /// <summary>Gets the number of registered profiles.</summary>
    public int ProfileCount => _profiles.Length;

    /// <summary>Gets the circles that still burn.</summary>
    public int BurningCount => _burning.Count;

    /// <summary>
    /// Gets a registered profile by index.
    /// </summary>
    /// <param name="profileId">Profile index.</param>
    /// <returns>The profile.</returns>
    public ref readonly AttackProfile GetProfile(ushort profileId) => ref _profiles[profileId];

    /// <summary>
    /// Determines whether <paramref name="attacker"/> is idle and <paramref name="profileId"/> is off cooldown.
    /// </summary>
    /// <param name="world">Owning world simulation.</param>
    /// <param name="attacker">Attacking entity.</param>
    /// <param name="profileId">Profile index.</param>
    /// <param name="currentTick">Current simulation tick.</param>
    /// <returns><see langword="true"/> if the attack can start now.</returns>
    public static bool IsReady(WorldSimulation world, Entity attacker, ushort profileId, ulong currentTick)
    {
        ArgumentNullException.ThrowIfNull(world);

        if (world.Entities.TryGetComponent(attacker, out AttackStateComponent state) && state.IsBusy)
        {
            return false;
        }

        return !world.Entities.GetAttachmentStore<CooldownTracker>().TryGet(attacker, out CooldownTracker? cooldowns) ||
               cooldowns.IsReady(profileId, currentTick);
    }

    /// <summary>
    /// Starts the attack of <paramref name="order"/>: aims it, locks its origin and, for a leap, how far it goes. Starts the
    /// profile cooldown and publishes the first phase event.
    /// </summary>
    /// <param name="world">Owning world simulation.</param>
    /// <param name="attacker">Attacking entity (must have a transform).</param>
    /// <param name="order">What to do.</param>
    /// <param name="tick">The running tick.</param>
    /// <returns><see langword="true"/> if the attack started.</returns>
    public bool TryBeginAttack(WorldSimulation world, Entity attacker, in AttackOrder order, FixedTickArgs tick)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(order.ProfileId, _profiles.Length);

        EntityRegistry entities = world.Entities;
        if (!entities.IsAlive(attacker) || !entities.HasTransform(attacker) || !IsReady(world, attacker, order.ProfileId, tick.TickIndex))
        {
            return false;
        }

        ref readonly AttackProfile profile = ref _profiles[order.ProfileId];
        if (entities.TryGetComponent(attacker, out CombatStateComponent combat) &&
            (profile.Kind == AttackKind.Spell ? !combat.CanCast : !combat.CanAct))
        {
            return false;
        }

        Vector2 origin = entities.GetTransform(attacker).Position;
        Aimer aimer = new(origin, SecondsLeft: profile.WindupTicks * tick.DeltaTime, Accuracy: order.Accuracy);
        if (!AttackAim.TryAim(entities, this.RuleOf(profile.Kind), in profile, order.Target, in aimer, out Vector2 aim))
        {
            aim = order.Point;
        }

        Vector2 direction = DirectionTo(origin, aim, Vector2.UnitX);
        if (profile.Kind == AttackKind.Leap && Vector2.DistanceSquared(origin, aim) > profile.MaxRange * profile.MaxRange)
        {
            aim = origin + (direction * profile.MaxRange);
        }

        AttackStateComponent state = new(
            AttackPhase.None,
            profile.Kind,
            order.ProfileId,
            PhaseElapsedTicks: 0,
            PhaseDurationTicks: 0,
            TotalElapsedTicks: 0,
            TotalDurationTicks: profile.TotalTicks,
            order.Target,
            origin,
            aim,
            direction,
            order.Damage,
            order.TargetLayerMask,
            order.Accuracy,
            default);

        entities.GetAttachmentStore<CooldownTracker>()
            .GetOrAdd(attacker, static () => new CooldownTracker())
            .StartCooldown(order.ProfileId, tick.TickIndex, profile.CooldownTicks);

        state = this.EnterNextPhase(world, attacker, in state, in profile);
        entities.SetComponent(attacker, in state);
        return true;
    }

    /// <summary>
    /// Interrupts the attack in progress on <paramref name="attacker"/> (publishing an interrupted
    /// <see cref="AttackPhase.None"/> event). The cooldown already started is kept.
    /// </summary>
    /// <param name="world">Owning world simulation.</param>
    /// <param name="attacker">Attacking entity.</param>
    /// <returns><see langword="true"/> if an attack was interrupted.</returns>
    public bool Cancel(WorldSimulation world, Entity attacker)
    {
        ArgumentNullException.ThrowIfNull(world);

        if (!world.Entities.HasComponent<AttackStateComponent>(attacker))
        {
            return false;
        }

        ref AttackStateComponent state = ref world.Entities.GetComponent<AttackStateComponent>(attacker);
        if (!state.IsBusy)
        {
            return false;
        }

        state = this.Interrupt(world, attacker, in state);
        return true;
    }

    /// <inheritdoc/>
    public void Update(WorldSimulation world, FixedTickArgs tick)
    {
        ArgumentNullException.ThrowIfNull(world);

        EntityRegistry entities = world.Entities;

        // Before the attacks, so that a circle lit on this tick first pulses a whole pulse later.
        _burning.Step(world);
        int count = this.CollectBusy(entities);
        for (int i = 0; i < count; i++)
        {
            Entity attacker = _busy[i];
            if (!entities.TryGetComponent(attacker, out AttackStateComponent state) || !state.IsBusy || !entities.HasTransform(attacker))
            {
                continue;
            }

            state = this.Step(world, attacker, in state, tick.DeltaTime);

            // The effects of the step may have ended the attacker.
            if (entities.IsAlive(attacker))
            {
                entities.SetComponent(attacker, in state);
            }
        }
    }

    private static Vector2 DirectionTo(Vector2 from, Vector2 to, Vector2 fallback)
    {
        Vector2 delta = to - from;
        float lengthSquared = delta.LengthSquared();
        return lengthSquared > 1e-6f ? delta / MathF.Sqrt(lengthSquared) : fallback;
    }

    private int CollectBusy(EntityRegistry entities)
    {
        ComponentPool<AttackStateComponent> pool = entities.GetPool<AttackStateComponent>();
        ReadOnlySpan<int> slots = pool.EntitySlots;
        ReadOnlySpan<AttackStateComponent> states = pool.AsSpan();
        if (_busy.Length < states.Length)
        {
            Array.Resize(ref _busy, Math.Max(states.Length, _busy.Length * 2));
        }

        int count = 0;
        for (int i = 0; i < states.Length; i++)
        {
            if (states[i].IsBusy)
            {
                _busy[count++] = entities.GetEntity(slots[i]);
            }
        }

        return count;
    }

    private AttackKindRule RuleOf(AttackKind kind) => kind switch
    {
        AttackKind.Melee => _melee,
        AttackKind.Projectile => _projectile,
        AttackKind.Leap => _leap,
        AttackKind.Spell or _ => _spell
    };

    private AttackStateComponent Step(WorldSimulation world, Entity attacker, in AttackStateComponent state, float deltaTime)
    {
        if (world.Entities.TryGetComponent(attacker, out CombatStateComponent combat) && !combat.CanAct)
        {
            return this.Interrupt(world, attacker, in state);
        }

        ref readonly AttackProfile profile = ref _profiles[state.ProfileId];
        AttackStateComponent current = state;
        if (current.PhaseElapsedTicks >= current.PhaseDurationTicks)
        {
            current = this.EnterNextPhase(world, attacker, in current, in profile);
            if (!current.IsBusy)
            {
                world.SetLinearVelocity(attacker, Vector2.Zero);
                return current;
            }
        }

        current = current with
        {
            PhaseElapsedTicks = current.PhaseElapsedTicks + 1,
            TotalElapsedTicks = current.TotalElapsedTicks + 1
        };
        return this.ExecutePhase(world, attacker, in current, in profile, deltaTime);
    }

    private AttackStateComponent ExecutePhase(
        WorldSimulation world,
        Entity attacker,
        in AttackStateComponent state,
        in AttackProfile profile,
        float deltaTime)
    {
        AttackKindRule rule = this.RuleOf(state.Kind);
        switch (state.Phase)
        {
            case AttackPhase.Windup:
                bool follows = rule.Follows(in profile, state.PhaseElapsedTicks);
                world.SetLinearVelocity(attacker, follows ? rule.WindupVelocity(in state, in profile) : Vector2.Zero);

                if (!follows)
                {
                    this.TellTheLockedAim(world, attacker, in state, in profile);
                }

                Vector2 from = world.Entities.GetTransform(attacker).Position;
                float secondsLeft = MathF.Max(0f, (profile.WindupTicks - state.PhaseElapsedTicks) * deltaTime);
                Aimer aimer = new(from, SecondsLeft: secondsLeft, Accuracy: state.Accuracy);
                return follows && AttackAim.TryAim(world.Entities, rule, in profile, state.Target, in aimer, out Vector2 aim)
                        ? state with { TargetPosition = aim, Direction = DirectionTo(from, aim, state.Direction) }
                        : state;

            case AttackPhase.Travel:
                float travelSeconds = profile.TravelTicks * deltaTime;
                world.SetLinearVelocity(attacker, travelSeconds > 0f ? rule.TravelVelocity(in state, in profile, travelSeconds) : Vector2.Zero);
                return state;

            case AttackPhase.Active:
                world.SetLinearVelocity(attacker, Vector2.Zero);
                AttackSelfEffects.Apply(world, attacker, in state, in profile);
                return rule.Strike(world, attacker, in state, in profile, deltaTime);

            case AttackPhase.None:
            case AttackPhase.Recovery:
            default:
                world.SetLinearVelocity(attacker, Vector2.Zero);
                return state;
        }
    }

    // The aim of an attack that stopped following is said again, once, on the tick it stops (ADR-158): the first word
    // was said before the attacker turned.
    private void TellTheLockedAim(
        WorldSimulation world,
        Entity attacker,
        in AttackStateComponent state,
        in AttackProfile profile)
    {
        if (state.PhaseElapsedTicks > 1 && state.Target.IsValid && this.RuleOf(state.Kind).Follows(in profile, state.PhaseElapsedTicks - 1))
        {
            this.Publish(world, attacker, in state, in profile, interrupted: false);
        }
    }

    private AttackStateComponent EnterNextPhase(
        WorldSimulation world,
        Entity attacker,
        in AttackStateComponent state,
        in AttackProfile profile)
    {
        AttackStateComponent updated = AttackTimeline.Advance(in state, in profile);
        this.Publish(world, attacker, in updated, in profile, interrupted: false);
        return updated;
    }

    private AttackStateComponent Interrupt(WorldSimulation world, Entity attacker, in AttackStateComponent state)
    {
        world.SetLinearVelocity(attacker, Vector2.Zero);
        AttackStateComponent updated = state with { Phase = AttackPhase.None, PhaseElapsedTicks = 0, PhaseDurationTicks = 0 };
        this.Publish(world, attacker, in updated, in _profiles[state.ProfileId], interrupted: true);
        return updated;
    }

    private void Publish(
        WorldSimulation world,
        Entity attacker,
        in AttackStateComponent state,
        in AttackProfile profile,
        bool interrupted)
    {
        // A word said again inside a wind-up counts through that phase: it is where a late viewer starts its clock.
        float progress = state.Phase == AttackPhase.Windup && state.PhaseElapsedTicks > 0
            ? (float)state.PhaseElapsedTicks / state.PhaseDurationTicks
            : state.Phase == AttackPhase.None && !interrupted ? 1f : state.TotalProgress;
        world.Events.Publish(new AttackPhaseChangedEvent(
            attacker,
            state.Kind,
            state.Phase,
            state.ProfileId,
            state.Origin,
            state.TargetPosition,
            state.Direction,
            profile.AreaRadius,
            this.RuleOf(state.Kind).HalfAngle(in profile),
            this.RuleOf(state.Kind).AreaShape(in profile),
            state.PhaseDurationTicks,
            progress,
            interrupted,
            profile.VisualVfxId));
    }
}
