// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World.Snapshots;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Commerce;
using Carbon.Application.World.Duels;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Persistence;
using Carbon.Application.World.Players;
using Carbon.Application.World.Progression;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages;
using Carbon.Application.World.StatusEffects;
using Carbon.Application.World.Water;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Economy.Currency;
using Carbon.Maps.Streaming;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.Networking;
using Carbon.Simulation.World;
using Carbon.Survival.Events;
using Carbon.Survival.Systems;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading;
using Carbon.Application.World.War;
using Carbon.Application.World.Needs;

namespace Carbon.Application.World.Death;

/// <summary>
/// Player death and respawn (ADR-031): a killed player stays dead at 0 HP where they fell, drops part of their gold, and
/// refuses every action until they ask to respawn; the respawn moves them to the sanctuary with full vitals.
/// </summary>
internal sealed class PlayerDeathService
{
    private readonly Lock _gate;
    private readonly PlayerRegistry _players;
    private readonly WorldSimulation _simulation;
    private readonly ChunkWorld2D _chunkWorld;
    private readonly OutboundTickBuffer _outbound;
    private readonly WorldTables _tables;
    private readonly Dictionary<ulong, NpcActorProfile> _actorsByNetworkId;
    private readonly StatusEffectService _statusEffects;
    private readonly CharacterPersistenceService _persistence;
    private readonly EconomyService _commerce;
    private readonly CharacterProgressionService _progression;
    private readonly DuelService _duels;
    private readonly WorldKind _worldKind;
    private readonly bool _isTowerWorld;
    private readonly bool _isRiftWorld;
    private readonly IWorldClock _clock;
    private readonly ICharacterChanges _characters;
    private readonly SurvivalService _survival;
    private readonly IPlayerFates _fates;
    private readonly WarfieldService _war;
    private readonly IArenaFallen _arenas;
    private readonly PlayerProtection _protection;

    public PlayerDeathService(
        Lock gate,
        PlayerRegistry players,
        WorldSimulation simulation,
        ChunkWorld2D chunkWorld,
        OutboundTickBuffer outbound,
        WorldTables tables,
        Dictionary<ulong, NpcActorProfile> actorsByNetworkId,
        StatusEffectService statusEffects,
        CharacterPersistenceService persistence,
        EconomyService commerce,
        CharacterProgressionService progression,
        DuelService duels,
        WorldKind worldKind,
        bool isTowerWorld,
        bool isRiftWorld,
        IWorldClock clock,
        ICharacterChanges characters,
        SurvivalService survival,
        IPlayerFates fates,
        WarfieldService war,
        IArenaFallen arenas,
        PlayerProtection protection)
    {
        _protection = protection;
        _gate = gate;
        _players = players;
        _simulation = simulation;
        _chunkWorld = chunkWorld;
        _outbound = outbound;
        _tables = tables;
        _actorsByNetworkId = actorsByNetworkId;
        _statusEffects = statusEffects;
        _persistence = persistence;
        _commerce = commerce;
        _progression = progression;
        _duels = duels;
        _worldKind = worldKind;
        _isTowerWorld = isTowerWorld;
        _isRiftWorld = isRiftWorld;
        _clock = clock;
        _characters = characters;
        _survival = survival;
        _fates = fates;
        _war = war;
        _arenas = arenas;
    }

    /// <summary>
    /// Respawns a dead player at the sanctuary (free) or in-place (spending 1 diamond), with full health, mana, stamina
    /// and refilled needs. Synchronous form used by the tick and tests; handlers queue it (ADR-017).
    /// </summary>
    /// <returns>
    /// <see cref="OpStatus.Ok"/>, also for a player who already stands (nothing moves and nothing is taken), or
    /// <see cref="OpStatus.Forbidden"/> when not in the world or short on diamonds.
    /// </returns>
    public OpStatus TryRespawn(ulong connectionId, RespawnMode mode = RespawnMode.Sanctuary)
    {
        if (!Enum.IsDefined(mode))
        {
            return OpStatus.Invalid;
        }

        lock (_gate)
        {
            if (!_players.TryGetByConnection(connectionId, out PlayerState? state))
            {
                return OpStatus.Forbidden;
            }

            // Whoever raised them meanwhile (a heal, a change of world) left a death screen that must be able to end.
            if (!state.IsDead)
            {
                return OpStatus.Ok;
            }

            if (_isRiftWorld || // ADR-106 D3: the run raises its fallen, never a request.
                !_simulation.Entities.IsAlive(state.Entity))
            {
                return OpStatus.Forbidden;
            }

            if (mode == RespawnMode.InPlaceWithDiamond)
            {
                long diamondCost = this.ReviveDiamonds;
                if (diamondCost > 0L)
                {
                    if (!state.Wallet.TrySpend(CurrencyKind.Diamond, diamondCost, CurrencyReason.InPlaceRevive, _clock.CurrentTick).IsOk)
                    {
                        return OpStatus.Forbidden;
                    }

                    _outbound.Pending.WalletSyncs.Add(new OutboundWalletSync(
                        state.Session.ConnectionId,
                        state.Wallet.Gold,
                        state.Wallet.Diamonds,
                        state.Wallet.Sequence));
                }
            }

            this.RespawnLocked(state, teleportToSanctuary: mode == RespawnMode.Sanctuary);

            // ADR-124 D1: whoever stands up where they fell is left alone for a moment.
            if (mode == RespawnMode.InPlaceWithDiamond)
            {
                _protection.GrantLocked(state);
            }

            return OpStatus.Ok;
        }
    }

    // What a revival on the spot costs: told with the death, charged with the request.
    private int ReviveDiamonds => _tables.Economy?.Config.DeathPenalty.InPlaceReviveDiamonds ?? 1;

    /// <summary>Gets whether the connection's player is dead and waiting to respawn.</summary>
    public bool IsPlayerDead(ulong connectionId)
    {
        lock (_gate)
        {
            return _players.TryGetByConnection(connectionId, out PlayerState? state) && state.IsDead;
        }
    }

    /// <summary>
    /// Kills a player: health stays at 0, movement and queued actions stop, monsters drop them as a target, the death
    /// penalty is dropped as gold piles at <paramref name="deathPos"/>, and the player is told who killed them.
    /// </summary>
    public void KillPlayerLocked(PlayerState victim, ulong killerNetworkId, Vector2 deathPos, DeathCause cause, ushort killerArchetype = 0)
    {
        if (victim.IsDead)
        {
            return;
        }

        // ADR-097 D5: nobody dies on the guild war battlefield.
        if (victim.Bout is War.WarFighter)
        {
            _war.DownLocked(victim, byEnemy: false);
            return;
        }

        // ADR-084: a death that is not the duel's (an admin command) calls the duel off and restores first.
        _duels.CancelLocked(victim);
        if (_isTowerWorld)
        {
            _arenas.DieInTower(victim);
            return;
        }

        if (_isRiftWorld)
        {
            _arenas.DieInRift(victim);
            return;
        }

        _protection.EndLocked(victim);
        victim.IsDead = true;
        HealthComponent hp = _simulation.Entities.GetHealth(victim.Entity);
        _simulation.Entities.SetHealth(victim.Entity, new HealthComponent(0f, hp.Max));
        _simulation.MarkDirty(victim.Entity, EntityDirtyMask.Health);
        if (_simulation.Entities.HasVelocity(victim.Entity))
        {
            _simulation.Entities.SetVelocity(victim.Entity, new Velocity2D(0f, 0f, 5f));
        }

        if (_simulation.Entities.HasCollider(victim.Entity))
        {
            Collider2D col = _simulation.Entities.GetCollider(victim.Entity);
            _simulation.Entities.SetCollider(victim.Entity, col with { IsTrigger = true });
        }

        victim.HasPendingInput = false;
        victim.IsPendingJump = false;
        victim.HasPendingAttack = false;
        victim.PendingPickupLootId = 0UL;
        _ = EatActionSystem.CancelEat(_simulation, victim.Entity, MealInterruptReason.Died);
        victim.EatingSlot = -1;
        victim.Build.Clear();
        _survival.WakeLocked(victim);
        _fates.DropAggro(victim.Entity, deathPos);
        _statusEffects.Clear(victim.Entity); // ADR-029: death clears every status effect

        // A shot names its shooter's species itself: the shooter may be dead by now.
        if (cause == DeathCause.Monster && killerArchetype == 0 && _actorsByNetworkId.TryGetValue(killerNetworkId, out NpcActorProfile killer))
        {
            killerArchetype = killer.ArchetypeId;
        }
        else if (cause == DeathCause.Monster && killerArchetype == 0)
        {
            cause = DeathCause.Unknown;
        }

        // Gold on the ground while the victim's record is held by a vault commit, or owed by another world, would exist twice.
        long goldDropped = _persistence.IsHeld(victim.SourceCharacter.Id) || _persistence.IsOwedElsewhere(victim.SourceCharacter.Id)
            ? 0L
            : _commerce.DropDeathGold(victim, deathPos, _progression.Config.GetEquivalentStage(victim.Power));
        ushort lootSeconds = goldDropped > 0L ? (ushort)Math.Clamp(_tables.Economy?.Config.DeathPenalty.LootLifetimeSeconds ?? 0f, 0f, ushort.MaxValue) : (ushort)0;
        _outbound.Pending.PlayerDeaths.Add(new OutboundPlayerDeath(
            victim.Session.ConnectionId,
            new PlayerDeathSnapshot(cause, killerArchetype, cause == DeathCause.Unknown ? 0UL : killerNetworkId, goldDropped, lootSeconds, this.ReviveDiamonds)));

        victim.IsStatsDirty = true;
        _characters.MarkDirty(victim, inventoryChanged: false);
    }

    /// <summary>Restores a dead player's health, mana, stamina and needs, optionally teleporting to the sanctuary spawn.</summary>
    public void RespawnLocked(PlayerState state, bool teleportToSanctuary)
    {
        _simulation.Entities.SetHealth(state.Entity, new HealthComponent(state.Stats.MaxHealth, state.Stats.MaxHealth));
        _simulation.MarkDirty(state.Entity, EntityDirtyMask.Health);
        if (teleportToSanctuary && _worldKind != WorldKind.Dungeon)
        {
            Vector2 sanctuaryPos = _chunkWorld.SpawnWorldPosition;
            _simulation.EnqueueCommand(SimulationCommand.Teleport(state.Entity, sanctuaryPos));
        }
        if (_simulation.Entities.HasVelocity(state.Entity))
        {
            _simulation.Entities.SetVelocity(state.Entity, new Velocity2D(0f, 0f, 5f));
        }

        if (_simulation.Entities.HasCollider(state.Entity))
        {
            Collider2D col = _simulation.Entities.GetCollider(state.Entity);
            _simulation.Entities.SetCollider(state.Entity, col with { IsTrigger = false });
        }

        state.IsDead = false;
        OxygenService.RefillBreath(state); // a full breath at the sanctuary
        _survival.ResetNeedsAfterDeathLocked(state);
        state.RefillVitals();
        state.IsStatsDirty = true;
        _characters.MarkDirty(state, inventoryChanged: false);
    }
}
