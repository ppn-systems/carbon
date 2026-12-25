// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Bouts;
using Carbon.Application.World.Entropy;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Application.World.Projectiles;
using Carbon.Application.World.StatusEffects;
using Carbon.Combat.Statuses;
using Carbon.Combat.Statuses.Config;
using Carbon.Contracts.Entities;
using Carbon.Primitives.Random;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Combat;

/// <summary>What a projectile does to whatever it reaches: a monster, a duel opponent or a player.</summary>
internal sealed class ProjectileImpactService : IProjectileHitHandler
{
    private readonly PlayerRegistry _players;
    private readonly WorldSimulation _simulation;
    private readonly CombatService _combat;
    private readonly StatusEffectService _statusEffects;
    private readonly GameplayEntropy _entropy;
    private readonly PlayerDamageService _damage;
    private readonly IWorldClock _clock;
    private readonly BoutService _opponents;
    private readonly IMonsterBlowReactions _reactions;
    private readonly float _entityRadius;
    private readonly Entity[] _struckScratch = new Entity[1];

    /// <summary>Initializes a new instance of the <see cref="ProjectileImpactService"/> class.</summary>
    public ProjectileImpactService(
        PlayerRegistry players,
        WorldSimulation simulation,
        CombatService combat,
        StatusEffectService statusEffects,
        GameplayEntropy entropy,
        PlayerDamageService damage,
        IWorldClock clock,
        BoutService opponents,
        IMonsterBlowReactions reactions,
        float entityRadius)
    {
        _players = players;
        _simulation = simulation;
        _combat = combat;
        _statusEffects = statusEffects;
        _entropy = entropy;
        _damage = damage;
        _clock = clock;
        _opponents = opponents;
        _reactions = reactions;
        _entityRadius = entityRadius;
    }

    /// <inheritdoc/>
    public void OnMonsterHit(in ProjectileState projectile, Entity monster, Vector2 segmentStart, Vector2 shotDirection)
    {
        if (_players.TryGetByConnection(projectile.OwnerConnectionId, out PlayerState? ownerState))
        {
            _struckScratch[0] = monster;
            bool damaged = _combat.ApplyMonsterHits(
                ownerState,
                segmentStart,
                shotDirection,
                _struckScratch,
                projectile.Damage,
                projectile.IsCritical,
                knockbackSpeed: 85f,
                weaponStrike: projectile.IsWeaponShot);

            if (damaged &&
                !string.IsNullOrEmpty(projectile.ProcEffectKey) &&
                _simulation.Entities.IsAlive(monster) &&
                _statusEffects.Catalog.TryGetByKey(projectile.ProcEffectKey, out StatusEffectDefinition procDef))
            {
                DeterministicRandom rng = _entropy.KeyAt(_clock.CurrentTick).CreateRandom(
                    GameplayDomain.StatusProc,
                    _clock.CurrentTick,
                    projectile.OwnerNetworkId,
                    ((ulong)(uint)projectile.Entity.Id << 32) | (uint)monster.Id);
                if (rng.NextFloat() < projectile.ProcChance)
                {
                    _ = _statusEffects.Attach(monster);
                    _ = _statusEffects.Apply(
                        monster,
                        procDef,
                        ownerState.Entity,
                        StatusSource.Skill,
                        projectile.VisualArchetype,
                        level: projectile.ProcLevel);
                }
            }
        }
    }

    /// <inheritdoc/>
    public bool TryHitOpponent(in ProjectileState projectile, Vector2 segmentStart, Vector2 segmentEnd, out bool duelist)
    {
        duelist = false;
        if (!_players.TryGetByConnection(projectile.OwnerConnectionId, out PlayerState? shooter))
        {
            return false;
        }

        BoutFighter? fighter = shooter.Bout;
        if (projectile.BoutId != 0U && (fighter?.BoutId != projectile.BoutId || !fighter.IsFighting))
        {
            // Fired in a bout that is over, or by a fighter who is down: it hits nothing.
            duelist = true;
            return true;
        }

        if (fighter is null)
        {
            return false;
        }

        duelist = true;
        PlayerState? victim = null;
        for (int i = 0; i < fighter.OpponentCount && victim is null; i++)
        {
            PlayerState opponent = fighter.OpponentAt(i);
            if (opponent.Bout is { IsFighting: true } &&
                _simulation.Entities.HasTransform(opponent.Entity) &&
                ProjectileService.DistancePointToSegmentSq(
                    _simulation.Entities.GetTransform(opponent.Entity).Position, segmentStart, segmentEnd, out _) <=
                (_entityRadius + 5f) * (_entityRadius + 5f))
            {
                victim = opponent;
            }
        }

        if (victim is null)
        {
            return false;
        }

        Entity target = victim.Entity;
        Vector2 direction = projectile.Velocity.LengthSquared() > 1e-4f ? Vector2.Normalize(projectile.Velocity) : Vector2.UnitX;
        bool damaged = _opponents.StrikeOpponentLocked(
            shooter,
            victim,
            segmentStart,
            direction,
            projectile.Damage,
            projectile.IsCritical,
            knockbackSpeed: 85f,
            projectile.IsWeaponShot,
            projectile.DamageKind);
        if (damaged && ReferenceEquals(shooter.Bout, fighter) && !string.IsNullOrEmpty(projectile.ProcEffectKey) &&
            _statusEffects.Catalog.TryGetByKey(projectile.ProcEffectKey, out StatusEffectDefinition procDef))
        {
            DeterministicRandom rng = _entropy.KeyAt(_clock.CurrentTick).CreateRandom(
                GameplayDomain.StatusProc,
                _clock.CurrentTick,
                projectile.OwnerNetworkId,
                ((ulong)(uint)projectile.Entity.Id << 32) | (uint)target.Id);
            if (rng.NextFloat() < projectile.ProcChance)
            {
                _ = _statusEffects.Attach(target);
                _ = _statusEffects.Apply(target, procDef, shooter.Entity, StatusSource.Skill, projectile.VisualArchetype, level: projectile.ProcLevel);
            }
        }

        return true;
    }

    /// <inheritdoc/>
    public bool TryHitPlayer(in ProjectileState projectile, Vector2 segmentStart, Vector2 segmentEnd)
    {
        foreach (KeyValuePair<ulong, PlayerState> pkv in _players)
        {
            PlayerState player = pkv.Value;
            if (!_simulation.Entities.IsAlive(player.Entity) ||
                !_simulation.Entities.HasTransform(player.Entity) ||
                !_simulation.Entities.HasHealth(player.Entity))
            {
                continue;
            }

            Vector2 playerPos = _simulation.Entities.GetTransform(player.Entity).Position;
            float hitR = _entityRadius + 5f;
            if (ProjectileService.DistancePointToSegmentSq(playerPos, segmentStart, segmentEnd, out _) <= (hitR * hitR))
            {
                float dealt = _damage.Apply(
                    player,
                    projectile.OwnerNetworkId,
                    player.Entity,
                    player.Session.PlayerNetworkId,
                    playerPos,
                    projectile.Damage,
                    _damage.ResolveDamageKind(projectile.OwnerNetworkId, AttackKind.Projectile),
                    projectile.ProcEffectKey,
                    projectile.ProcChance,
                    projectile.ProcLevel);
                if (_simulation.TryGetEntityByNetworkId(projectile.OwnerNetworkId, out Entity shooter))
                {
                    _reactions.Struck(shooter, dealt);
                }

                return true;
            }
        }

        return false;
    }
}
