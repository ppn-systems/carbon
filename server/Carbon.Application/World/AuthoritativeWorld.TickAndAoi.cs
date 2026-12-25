// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using System;
using Carbon.Combat.Statuses;
using Carbon.Application.World.Players;
using Carbon.Application.World.Quests;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Simulation.Clock;
using Carbon.Simulation.Networking;

namespace Carbon.Application.World;

public sealed partial class AuthoritativeWorld
{
    /// <inheritdoc/>
    public void StepFixedTick()
    {
        lock (_gate)
        {

            _clock.Advance();
            float dt = 1f / this.TickRate;
            _bounds.KeepPlayersInsideLocked();

            while (_pendingMoveInputs.TryDequeue(out PendingMoveInput moveInput))
            {
                if (_players.TryGetByConnection(moveInput.ConnectionId, out PlayerState? moveState) && !moveState.IsDead)
                {
                    moveState.PendingDirection = moveInput.Direction;
                    moveState.IsPendingSprint = moveInput.Sprint;
                    moveState.IsPendingJump |= moveInput.Jump;
                    moveState.LastClientTick = moveInput.ClientTick;
                    moveState.HasPendingInput = true;
                }
            }

            // ADR-017: mutating requests submitted since the last tick run first, in arrival order.
            _commandExecutor.Drain(_commands);

            _trade.DrainLocked();
            if ((_clock.CurrentTick % this.TickRate) == 0UL)
            {
                _wanderer.UpdateLocked(_clock.CurrentTick);
                _seasons.UpdateLocked(_clock.CurrentTick);
            }

            _luckyWheel.DrainSpinsLocked();
            _furnaces.DrainLocked();
            _furnaces.TickLocked(_clock.CurrentTick);
            _chests.DrainLocked();
            _chests.TickLocked(_clock.CurrentTick);
            _guildVault.Commits.DrainLocked();
            _auction.Commits.DrainLocked();
            _mail.Commits.DrainLocked();
            _playerTrade.DrainLocked();
            _playerTrade.TickLocked();
            _duels.DrainLocked();
            _duels.TickLocked();
            this.War?.Inbox.DrainLocked();
            this.War?.Round.TickLocked();
            _chat.DrainNearbyLookupsLocked();
            _chat.DrainFeeChargesLocked();
            _admin.DrainLocked();

            _preparation.StepLocked(dt);

            _lunarEvents.StepLocked();

            _weather.StepWeatherLocked();

            _night.StepLocked();
            _weather.ExtinguishInRainLocked();
            _monsterWatch.StepLocked();
            _villagerRest.RestUnloaded();
            _simulation.Tick(new FixedTickArgs(_clock.CurrentTick, dt, _clock.CurrentTick * dt));
            _statusPulses.ProcessStatusPulsesLocked();
            _survival.ProcessSurvivalEventsLocked(_death, _bouts);
            _oxygen.Step(_players, dt);
            if ((_clock.CurrentTick % this.TickRate) == 0UL)
            {
                _survival.AdvanceFoodSpoilageLocked(SpoilageStepSeconds);
            }
            _monsterSpawns.ProcessAttackUtilities();
            _treasure.StepTreasureLocked();
            _baseDefence.StepDefenceLocked();
            _worldBoss.StepLocked();
            _monsterSpawns.BindSpawned();
            _monsterSpawns.QueueAttackPhases();

            _projectiles.Step(_projectileImpacts);

            foreach (KeyValuePair<ulong, PlayerState> kvp in _players)
            {
                PlayerState state = kvp.Value;
                if (state.HasPendingAttack)
                {
                    // ADR-029 D5: a stunned player's attack input is dropped. One that came just before the swing cooldown
                    // ends stays for the tick it ends on.
                    state.HasPendingAttack = !(_statusEffects.TryGetBuffer(state.Entity, out StatusEffectBuffer held) && held.IsStunned) && _actions.Attack(state);
                }
            }

            _petStep.StepLocked(dt);
            _building.StepJobs(dt);
            _doors.StepAutoDoorsLocked();
            _siege.Step();
            _weather.StepLightningLocked(_blows);
            _despawns.StepLocked();
            _fishing.StepLocked();
            _fields?.Pace?.Step();
            _tower.StepTowerLocked();
            this.StepRiftLocked();

            _propRegrowth.StepLocked();

            foreach (KeyValuePair<ulong, PlayerState> kvp in _players)
            {
                PlayerState observer = kvp.Value;
                if (!_simulation.Entities.IsAlive(observer.Entity) || !_simulation.Entities.HasTransform(observer.Entity))
                {
                    continue;
                }

                Vector2 obsPos = _simulation.Entities.GetTransform(observer.Entity).Position;
                int obsTileX = (int)MathF.Floor(obsPos.X / this.TileSize);
                int obsTileY = (int)MathF.Floor(obsPos.Y / this.TileSize);
                // ADR-106 D6: a rift unlocks nothing, not even a biome.
                if (!_traits.IsRift && (observer.LastCodexTileX != obsTileX || observer.LastCodexTileY != obsTileY))
                {
                    observer.LastCodexTileX = obsTileX;
                    observer.LastCodexTileY = obsTileY;
                    BiomeKind biome = _chunkWorld.GetTileAtWorld(obsTileX, obsTileY).Biome;
                    _codex.RecordBiomeLocked(observer, biome);
                    _questService.OnPlayerDeedLocked(observer, PlayerDeed.Reach, (uint)biome);
                }

                int obsChunkX = Chunk2D.ToChunkCoord(obsTileX);
                int obsChunkY = Chunk2D.ToChunkCoord(obsTileY);
                if (observer.LastStreamedChunkX != obsChunkX || observer.LastStreamedChunkY != obsChunkY)
                {
                    observer.LastStreamedChunkX = obsChunkX;
                    observer.LastStreamedChunkY = obsChunkY;
                    _chunkWorld.UpdateAroundPosition(obsPos, chunkRadius: StreamChunkRadius, evictionRadius: 8, stream: kvp.Key);
                    _population.PopulateAround(obsPos);
                }

                // ADR-124 D5: nobody is there to be told anything, or to pick anything up.
                if (observer.IsLingering)
                {
                    _healthRegeneration.StepLocked(observer);
                    continue;
                }

                EntityDirtyMask selfDirty = _replication.ReplicateTo(
                    observer.Session.ConnectionId,
                    observer.Session.PlayerNetworkId,
                    observer.Entity,
                    obsPos,
                    observer.LastClientTick,
                    _clock.CurrentTick);
                if ((selfDirty & EntityDirtyMask.Transform) != 0)
                {
                    observer.IsPersistenceDirty = true;
                }

                _healthRegeneration.StepLocked(observer);

                // Auto-collect nearby stackable/bag ground loot within 32px after brief drop grace period.
                if (!observer.IsDead && observer.Bout is null)
                {
                    _lootPickup.CollectNearbyGroundLoot(observer, obsPos);
                }

                _statusPulses.QueueStatusEffectSyncLocked(observer);
                _oxygen.QueueSync(observer);

                if ((_clock.CurrentTick % this.TickRate) == 0UL && observer.Progression.IsTrainingSkill)
                {
                    _ = _progressionService.TickSkillTraining(observer, _time.GetUtcNow().ToUnixTimeMilliseconds());
                }

                // Again, for what this tick's attacks and pickups changed.
                _gear.SyncLocked(observer);
                if (observer.IsStatsDirty || (_clock.CurrentTick % 10UL) == 0UL)
                {
                    _updates.StageStats(observer, observer.HasLeveledUpPending);
                    observer.IsStatsDirty = false;
                }

                _stamina.QueueStatusIfChanged(observer);
            }

            _shrines.StepLocked(); // after the loop above, which regenerates health

            _linger.StepLocked();
            _replication.ClearDirtyFlags();

            this.SwapOutboundBuffersLocked();
        }

        this.DispatchPendingTickOutputs();
    }

    private void SwapOutboundBuffersLocked()
    {
        _outbound.Swap();
        _power.SwapLocked();
        _fastTravel.SwapLocked();
        _lifecycleEvents.SwapBuffers();
        _arenas.SwapLocked();
    }


}
