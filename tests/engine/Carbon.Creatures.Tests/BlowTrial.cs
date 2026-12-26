// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Combat.Attacks;
using Carbon.Contracts.Entities;
using Carbon.Simulation.Clock;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;

namespace Carbon.Creatures.Tests;

/// <summary>One attack run against one hero through the real <see cref="AttackSystem"/>, tick by tick.</summary>
internal sealed class BlowTrial : IAttackEffects
{
    /// <summary>Gets the collider radius of a hero.</summary>
    public const float HeroRadius = 7f;

    private const float Dt = 1f / FixedTickClock.WorldTickRate;
    private const uint HeroLayer = 2;

    private readonly AttackSystem _attacks;
    private readonly AttackProfile _profile;
    private readonly WorldSimulation _world = new(FixedTickClock.WorldTickRate);
    private readonly Entity _attacker;
    private ulong _tick;

    public BlowTrial(in AttackProfile profile, float attackerRadius, float heroDistance)
    {
        _profile = profile;
        _attacks = new AttackSystem([profile], this);
        _world.RegisterSystem(_attacks);

        _attacker = _world.SpawnEntity(Vector2.Zero, attackerRadius);
        _world.Entities.SetCollider(_attacker, Collider2D.CreateCircle(attackerRadius) with { Layer = 4 });
        _world.Entities.SetVelocity(_attacker, new Velocity2D(Vector2.Zero));
        this.Hero = _world.SpawnEntity(new Vector2(heroDistance, 0f), HeroRadius);
        _world.Entities.SetCollider(this.Hero, Collider2D.CreateCircle(HeroRadius) with { Layer = HeroLayer });
        _world.Entities.SetHealth(this.Hero, new HealthComponent(1000f, 1000f));
        _world.Entities.SetVelocity(this.Hero, new Velocity2D(Vector2.Zero));
    }

    public Entity Hero { get; }

    /// <summary>Gets every word about the attack with the tick it was said on.</summary>
    public List<(int Tick, AttackPhaseChangedEvent Word)> Words { get; } = [];

    /// <summary>Gets the tick the hero was struck or shot at on; <see langword="null"/> when never.</summary>
    public int? HitTick { get; private set; }

    /// <summary>Gets the tick of the last word that changed where the attack goes.</summary>
    public int LastWordAboutThePlace()
    {
        (int tick, AttackPhaseChangedEvent last) = this.Words.FindLast(w => w.Word.Phase != AttackPhase.None);
        for (int i = this.Words.Count - 1; i >= 0; i--)
        {
            AttackPhaseChangedEvent word = this.Words[i].Word;
            if (word.Phase != AttackPhase.None && Vector2.DistanceSquared(word.TargetPosition, last.TargetPosition) < 0.01f &&
                Vector2.DistanceSquared(word.Direction, last.Direction) < 1e-6f)
            {
                tick = this.Words[i].Tick;
            }
        }

        return tick;
    }

    /// <summary>
    /// Runs the whole attack. The hero walks at <paramref name="velocity"/> from tick <paramref name="from"/> on.
    /// </summary>
    public BlowTrial Run(Vector2 velocity, int from)
    {
        AttackOrder order = new(0, this.Hero, 10f, HeroLayer, Accuracy: 1f);
        if (!_attacks.TryBeginAttack(_world, _attacker, in order, new FixedTickArgs(_tick, Dt, _tick * Dt)))
        {
            throw new InvalidOperationException("The attack did not start.");
        }

        this.Collect(0);
        for (int tick = 0; tick < _profile.TotalTicks + 2; tick++)
        {
            if (tick >= from)
            {
                _world.SetLinearVelocity(this.Hero, velocity);
            }

            _world.Tick(new FixedTickArgs(_tick, Dt, _tick * Dt));
            this.Collect(tick);
            _tick++;
        }

        return this;
    }

    public bool ApplyHit(WorldSimulation world, Entity attacker, Entity victim, Vector2 origin, float damage)
    {
        this.HitTick ??= (int)_tick;
        return true;
    }

    public Entity LaunchProjectile(WorldSimulation world, in ProjectileLaunchRequest request)
    {
        this.HitTick ??= (int)_tick;
        return Entity.Null;
    }

    private void Collect(int tick)
    {
        foreach (AttackPhaseChangedEvent word in _world.Events.Read<AttackPhaseChangedEvent>())
        {
            this.Words.Add((tick, word));
        }

        _world.Events.ClearAll();
    }
}
