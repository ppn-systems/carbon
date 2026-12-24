// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Commands;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication.Messages;
using Carbon.Application.World.Water;
using Carbon.Contracts.Common;
using Carbon.Economy.Currency;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.Networking;
using Carbon.Simulation.World;
using Carbon.Survival.Events;
using Carbon.Survival.Systems;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Contracts.Entities;

namespace Carbon.Application.World;

/// <summary>
/// Player death and respawn (ADR-031): a killed player stays dead at 0 HP where they fell, drops part of their gold, and
/// refuses every action until they ask to respawn; the respawn moves them to the sanctuary with full vitals.
/// </summary>
public sealed partial class AuthoritativeWorld
{
    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitRespawnAsync(ulong connectionId, RespawnMode mode = RespawnMode.Sanctuary) =>
        _commands.SubmitAsync(WorldCommandKind.Respawn, connectionId, (ushort)mode);

    /// <summary>
    /// Respawns a dead player at the sanctuary (free) or in-place (spending 1 diamond), with full health, mana, stamina
    /// and refilled needs. Synchronous form used by the tick and tests; handlers use <see cref="SubmitRespawnAsync"/> (ADR-017).
    /// </summary>
    /// <returns><see cref="OpStatus.Ok"/>, or <see cref="OpStatus.Forbidden"/> when alive, not in the world, or short on diamonds.</returns>
    public OpStatus TryRespawn(ulong connectionId, RespawnMode mode = RespawnMode.Sanctuary)
    {
        if (!Enum.IsDefined(mode))
        {
            return OpStatus.Invalid;
        }

        lock (_gate)
        {
            if (!_players.TryGetByConnection(connectionId, out PlayerState? state) ||
                !state.IsDead ||
                this.IsRiftWorld || // ADR-106 D3: the run raises its fallen, never a request.
                !_simulation.Entities.IsAlive(state.Entity))
            {
                return OpStatus.Forbidden;
            }

            if (mode == RespawnMode.InPlaceWithDiamond)
            {
                long diamondCost = _economy?.Config.DeathPenalty.InPlaceReviveDiamonds ?? 1L;
                if (diamondCost > 0L)
                {
                    if (!state.Wallet.TrySpend(CurrencyKind.Diamond, diamondCost, CurrencyReason.InPlaceRevive, _currentTick).IsOk)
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
            return OpStatus.Ok;
        }
    }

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
    private void KillPlayerLocked(PlayerState victim, ulong killerNetworkId, Vector2 deathPos, DeathCause cause)
    {
        if (victim.IsDead)
        {
            return;
        }

        // ADR-097 D5: nobody dies on the guild war battlefield.
        if (victim.Bout is War.WarFighter)
        {
            this.War!.DownLocked(victim, byEnemy: false);
            return;
        }

        // ADR-084: a death that is not the duel's (an admin command) calls the duel off and restores first.
        _duels.CancelLocked(victim);
        if (this.IsTowerWorld)
        {
            this.DieInTowerLocked(victim);
            return;
        }

        if (this.IsRiftWorld)
        {
            this.DieInRiftLocked(victim);
            return;
        }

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
        this.WakeLocked(victim);
        this.ClearAggroAgainstTargetLocked(victim.Entity, deathPos);
        _statusEffects.Clear(victim.Entity); // ADR-029: death clears every status effect

        ushort killerArchetype = 0;
        if (cause == DeathCause.Monster && _actorsByNetworkId.TryGetValue(killerNetworkId, out NpcActorProfile killer))
        {
            killerArchetype = killer.ArchetypeId;
        }
        else if (cause == DeathCause.Monster)
        {
            cause = DeathCause.Unknown;
        }

        // Gold on the ground while the victim's record is held by a vault commit, or owed by another world, would exist twice.
        long goldDropped = _persistence.IsHeld(victim.SourceCharacter.Id) || _persistence.IsOwedElsewhere(victim.SourceCharacter.Id)
            ? 0L
            : _commerce.DropDeathGold(victim, deathPos, _progressionService.Config.GetEquivalentStage(victim.Power));
        _outbound.Pending.PlayerDeaths.Add(new OutboundPlayerDeath(
            victim.Session.ConnectionId,
            new PlayerDeathSnapshot(cause, killerArchetype, cause == DeathCause.Unknown ? 0UL : killerNetworkId, goldDropped)));

        victim.IsStatsDirty = true;
        this.MarkCharacterDirtyLocked(victim, inventoryChanged: false);
    }

    /// <summary>Restores a dead player's health, mana, stamina and needs, optionally teleporting to the sanctuary spawn.</summary>
    private void RespawnLocked(PlayerState state, bool teleportToSanctuary)
    {
        _simulation.Entities.SetHealth(state.Entity, new HealthComponent(state.Stats.MaxHealth, state.Stats.MaxHealth));
        _simulation.MarkDirty(state.Entity, EntityDirtyMask.Health);
        if (teleportToSanctuary && this.WorldKind != WorldKind.Dungeon)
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
        this.ResetNeedsAfterDeathLocked(state);
        state.RefillVitals();
        state.IsStatsDirty = true;
        this.MarkCharacterDirtyLocked(state, inventoryChanged: false);
    }
}
