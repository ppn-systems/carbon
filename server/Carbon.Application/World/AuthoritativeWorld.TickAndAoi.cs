// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Quests;
using Carbon.Maps.Biomes;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.ExceptionServices;
using System.Threading.Tasks;
using System.Threading;
using System;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Chat;
using Carbon.Abstractions.World;
using Carbon.Application.World.Persistence;
using Carbon.Application.World.Treasure;
using Carbon.AI.Components;
using Carbon.AI.Threat;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Players;
using Carbon.Application.World.PlayerTrade;
using Carbon.Application.World.StatusEffects;
using Carbon.Items.Enchanting;
using Carbon.Application.World.Replication.Messages;
using Carbon.Contracts.Social;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Maps;
using Carbon.Creatures.Components;
using Carbon.Creatures.Scaling;
using Carbon.Economy.Trading;
using Carbon.Progression.Characters;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Hydrology;
using Carbon.Simulation.Clock;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.ECS.Systems;
using Carbon.Simulation.ECS;
using Carbon.Simulation.Events;
using Carbon.Simulation.Networking;
using Carbon.Simulation.World;
using Carbon.Survival.Components;
using Carbon.Survival.Stamina;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Maps.Props.Growth;
using Carbon.Maps.Building.Rooms;

namespace Carbon.Application.World;

public sealed partial class AuthoritativeWorld
{
    private const int UnwatchedMarginTiles = 8;

    /// <inheritdoc/>
    public void StepFixedTick()
    {
        lock (_gate)
        {

            _currentTick++;
            float dt = 1f / this.TickRate;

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
            _isTickDraining = true;
            try
            {
                _commandExecutor.Drain(_commands);
            }
            finally
            {
                _isTickDraining = false;
            }

            _trade.DrainLocked();
            if ((_currentTick % this.TickRate) == 0UL)
            {
                _wanderer.UpdateLocked(_currentTick);
                _seasons.UpdateLocked(_currentTick);
            }

            this.DrainLuckyWheelSpinsLocked();
            _furnaces.DrainLocked();
            _furnaces.TickLocked(_currentTick);
            _chests.DrainLocked();
            _chests.TickLocked(_currentTick);
            _guildVault.DrainLocked();
            _auction.DrainLocked();
            _mail.DrainLocked();
            _playerTrade.DrainLocked();
            _playerTrade.TickLocked();
            _duels.DrainLocked();
            _duels.TickLocked();
            _war?.DrainLocked();
            _war?.TickLocked();
            this.DrainNearbyLookupsLocked();
            this.DrainFeeChargesLocked();
            if (!_pendingAdminActions.IsEmpty)
            {
                this.DrainAdminActionsLocked();
            }

            foreach (KeyValuePair<ulong, PlayerState> kvp in _players)
            {
                this.PreparePlayerForTickLocked(kvp.Value, dt);
            }

            _environment.StepLunarEvents(
                _currentTick,
                this.TickRate,
                this.WorldKind == WorldKind.Overworld,
                _creatures.Spawner.BloodMoon,
                this.WorldSeed,
                out bool envChanged);
            if (envChanged)
            {
                WorldEnvironmentSnapshot envSnapshot = _environment.Snapshot(_currentTick);
                foreach (KeyValuePair<ulong, PlayerState> kvp in _players)
                {
                    _outbound.Pending.EnvironmentSyncs.Add((kvp.Key, envSnapshot));
                }
            }

            this.StepWeatherLocked();

            bool isBloodMoonActive = _environment.ActiveNightEvent == NightEventKind.BloodMoon
                && _environment.NightEventPhase == NightEventPhase.Active;
            _creatures.Spawner.TimeOfDayHours = _environment.ComputeTimeOfDayHours(_currentTick, this.TickRate);
            _creatures.Spawner.IsBloodMoon = isBloodMoonActive;
            _creatures.Ai.IsNight = _creatures.Spawner.IsNight;
            _creatures.Ai.NightAggroBonusMultiplier = isBloodMoonActive
                ? _creatures.Spawner.BloodMoon.AggroMultiplierBonus
                : 1f;
            bool isNightNow = _creatures.Spawner.IsNight;
            _lifecycleEvents.RecordTimeTransitions(this.WorldId, isNightNow, isBloodMoonActive, this.LifecycleObserver is not null);
            this.ExtinguishInRainLocked();
            this.WatchForPlayersLocked();
            _simulation.Tick(new FixedTickArgs(_currentTick, dt, _currentTick * dt));
            this.ProcessStatusPulsesLocked();
            this.ProcessSurvivalEventsLocked();
            _oxygen.Step(_players, dt);
            if ((_currentTick % this.TickRate) == 0UL)
            {
                this.AdvanceFoodSpoilageLocked(SpoilageStepSeconds);
            }
            this.ProcessAttackUtilitiesLocked();
            this.StepTreasureLocked();
            this.StepDefenceLocked();
            this.StepWorldBossLocked();
            this.BindSpawnedMonstersLocked();
            this.QueueAttackPhasesLocked();

            _projectiles.Step();

            foreach (KeyValuePair<ulong, PlayerState> kvp in _players)
            {
                PlayerState state = kvp.Value;
                if (state.HasPendingAttack)
                {
                    // ADR-029 D5: a stunned player's attack input is dropped.
                    if (!_statusEffects.IsStunned(state.Entity))
                    {
                        _actions.Attack(state);
                    }

                    state.HasPendingAttack = false;
                }
            }

            this.StepPetsLocked(dt);
            this.ProcessBuildJobsLocked(dt);
            _doors.StepAutoDoorsLocked();
            this.ProcessMonsterStructureInteractionsLocked();
            this.StepLightningLocked();
            this.ProcessDespawnedEntitiesLocked();
            this.StepFishingLocked();
            this.StepTowerLocked();
            this.StepRiftLocked();

            if ((_currentTick % this.TickRate) == 0UL)
            {
                _respawnedPropsScratch.Clear();
                if (_chunkWorld.ProcessPropRespawns(_currentTick, _propRegrowth, this.TickRate, _isPropTileBlocked, _isPropTileWatched, _respawnedPropsScratch) > 0)
                {
                    for (int i = 0; i < _respawnedPropsScratch.Count; i++)
                    {
                        (int rtx, int rty, _, float durability, TreeGrowthStage stage) = _respawnedPropsScratch[i];
                        _flusher.MarkTileDirty(rtx, rty);
                        (int offset, int count) = this.AppendTileRecipientsLocked(rtx, rty);
                        if (count > 0)
                        {
                            _outbound.Pending.PropChanges.Add(new OutboundPropChange(
                                offset,
                                count,
                                rtx,
                                rty,
                                durability,
                                IsDestroyed: false,
                                stage));
                        }
                    }
                }
            }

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
                if (!this.IsRiftWorld && (observer.LastCodexTileX != obsTileX || observer.LastCodexTileY != obsTileY))
                {
                    observer.LastCodexTileX = obsTileX;
                    observer.LastCodexTileY = obsTileY;
                    BiomeKind biome = _chunkWorld.GetTileAtWorld(obsTileX, obsTileY).Biome;
                    _codex.RecordBiomeLocked(observer, biome);
                    this.OnPlayerDeedLocked(observer, PlayerDeed.Reach, (uint)biome);
                }

                int obsChunkX = Chunk2D.ToChunkCoord(obsTileX);
                int obsChunkY = Chunk2D.ToChunkCoord(obsTileY);
                if (observer.LastStreamedChunkX != obsChunkX || observer.LastStreamedChunkY != obsChunkY)
                {
                    observer.LastStreamedChunkX = obsChunkX;
                    observer.LastStreamedChunkY = obsChunkY;
                    _chunkWorld.UpdateAroundPosition(obsPos, chunkRadius: StreamChunkRadius, evictionRadius: 8, stream: kvp.Key);
                    this.PopulateWorldContentAroundLocked(obsPos);
                }

                EntityDirtyMask selfDirty = _replication.ReplicateTo(
                    observer.Session.ConnectionId,
                    observer.Session.PlayerNetworkId,
                    observer.Entity,
                    obsPos,
                    observer.LastClientTick,
                    _currentTick);
                if ((selfDirty & EntityDirtyMask.Transform) != 0)
                {
                    observer.IsPersistenceDirty = true;
                }

                // Out-of-combat HP regeneration (progression.json: flat + % of max HP per second) after 6 s without a hit.
                if ((_currentTick % this.TickRate) == 0UL &&
                    !observer.IsInCombat(_currentTick, this.TickRate) &&
                    !_needs.IsHealthRegenBlocked(observer.Entity) &&
                    _simulation.Entities.HasHealth(observer.Entity))
                {
                    HealthComponent php = _simulation.Entities.GetHealth(observer.Entity);
                    if (php.Current > 0f && php.Current < php.Max)
                    {
                        float healAmount = MathF.Max(0f, observer.Stats.HealthRegenPerSecond) * _statusEffects.GetHealthRegenMultiplier(observer.Entity, _needs.Config);
                        _simulation.Entities.SetHealth(observer.Entity, HealthMath.Heal(in php, healAmount));
                        _simulation.MarkDirty(observer.Entity, EntityDirtyMask.Health);
                        observer.IsPersistenceDirty = true;
                    }
                }

                // Friendly NPCs near settlements slowly mend damaged tools, blades, and armor within 110px.
                if ((_currentTick % (ulong)(this.TickRate * 2)) == 0UL &&
                    this.HasNearbyFriendlyNpcLocked(obsPos, 110f * 110f))
                {
                    _ = _inventory.MendNearbyEquipment(observer);
                }

                // Auto-collect nearby stackable/bag ground loot within 32px after brief drop grace period.
                if (!observer.IsDead && observer.Bout is null)
                {
                    _lootPickup.CollectNearbyGroundLoot(observer, obsPos);
                }

                this.QueueStatusEffectSyncLocked(observer);
                _oxygen.QueueSync(observer);

                if ((_currentTick % this.TickRate) == 0UL && observer.Progression.IsTrainingSkill)
                {
                    _ = _progressionService.TickSkillTraining(observer, _time.GetUtcNow().ToUnixTimeMilliseconds());
                }

                if (observer.IsStatsDirty || (_currentTick % 10UL) == 0UL)
                {
                    this.EnqueueStatsSyncLocked(observer, observer.HasLeveledUpPending);
                    observer.IsStatsDirty = false;
                }

                _stamina.QueueStatusIfChanged(observer);
            }

            _replication.ClearDirtyFlags();

            this.SwapOutboundBuffersLocked();
        }

        this.DispatchPendingTickOutputs();
    }

    // ADR-112 D1: a monster is distant when no living player is within the view radius plus eight tiles.
    private void WatchForPlayersLocked()
    {
        _creatures.Ai.WatchRadius = _replication.ViewRadius + (UnwatchedMarginTiles * this.TileSize);
        _creatures.Ai.ClearWatchers();
        foreach (KeyValuePair<ulong, PlayerState> kvp in _players)
        {
            PlayerState state = kvp.Value;
            if (!state.IsDead && _simulation.Entities.IsAlive(state.Entity) && _simulation.Entities.HasTransform(state.Entity))
            {
                _creatures.Ai.AddWatcher(_simulation.Entities.GetTransform(state.Entity).Position);
            }
        }
    }

    private void SwapOutboundBuffersLocked()
    {
        _outbound.Swap();
        (_dispatchLevelChanges, _pendingLevelChanges) = (_pendingLevelChanges, _dispatchLevelChanges);
        _pendingLevelChanges.Clear();
        (_dispatchHomeRecalls, _pendingHomeRecalls) = (_pendingHomeRecalls, _dispatchHomeRecalls);
        _pendingHomeRecalls.Clear();
        _lifecycleEvents.SwapBuffers();
        (_dispatchTowerReturns, _pendingTowerReturns) = (_pendingTowerReturns, _dispatchTowerReturns);
        _pendingTowerReturns.Clear();
        (_dispatchTowerSave, _pendingTowerSave) = (_pendingTowerSave, false);
    }

    /// <summary>
    /// Readies one player for the simulation step, in this order: wake on input, stamina (sprint, regen, bedroom bonus),
    /// the queued move at the resulting speed, mana regen, enchant mending, needs, and a queued loot pickup.
    /// </summary>
    private void PreparePlayerForTickLocked(PlayerState state, float dt)
    {
        float statusMoveScale = _statusEffects.GetMoveScale(state.Entity);
        // ADR-097: a downed or waiting guild war fighter stands still.
        bool movementLocked = statusMoveScale <= 0f || state.Bout is { IsImmobile: true };

        bool inputMoving = false;
        bool wantsSprint = false;
        bool pendingJump = false;
        if (state.HasPendingInput)
        {
            inputMoving = state.PendingDirection.LengthSquared() > 1e-4f;
            pendingJump = !movementLocked && state.IsPendingJump;
            if (inputMoving || state.IsPendingJump)
            {
                this.WakeLocked(state);
            }

            wantsSprint = !movementLocked && inputMoving && state.IsPendingSprint;
        }

        bool isMoving = !movementLocked && (inputMoving || this.IsPlayerMovingLocked(state));

        // ADR-094 D2/D3: on board there is no sprint, no jump and no swimming.
        float hullSpeed = this.HullSpeedLocked(state);
        bool aboard = this.IsAboardLocked(state);
        if (aboard)
        {
            wantsSprint = false;
            pendingJump = false;
            if (isMoving)
            {
                this.StepBoatWearLocked(state, dt);
            }
        }

        // ADR-105 D3: no sprint in the saddle, so no stamina is spent; jumping stays.
        float mountSpeed = this.MountSpeedLocked(state);
        if (mountSpeed > 0f)
        {
            wantsSprint = false;
            if (isMoving)
            {
                this.StepMountWearLocked(state, dt);
            }
        }

        float staminaRegenMult = _statusEffects.GetStaminaRegenMultiplier(state.Entity)
            * state.Enchants.StaminaRegenScale;
        if (state.RestMode == RestMode.SleepingComfortable && this.IsBedroomCachedLocked(state))
        {
            staminaRegenMult *= 1.25f;
        }

        StaminaTickOutcome staminaStep = state.IsCreative
            ? new StaminaTickOutcome(wantsSprint, IsSwimStroking: false, IsDrained: false)
            : _stamina.StepTick(
                state,
                dt,
                wantsSprint,
                isSwimming: !aboard && state.SwimState >= SwimState.Swimming,
                isMoving: isMoving,
                staminaRegenMult);
        if (state.IsCreative)
        {
            state.CurrentStamina = state.Stats.MaxStamina;
        }

        bool isSprinting = staminaStep.IsSprinting;

        if (state.HasPendingInput)
        {
            // ADR-033: sprint drains stamina and is off while exhausted.
            float baseMoveSpeed = state.IsCreativeFlying
                ? MovementSystem.SprintSpeed * (isSprinting ? CreativeColliders.FlightSprintMultiplier : CreativeColliders.FlightSpeedMultiplier)
                : (isSprinting ? MovementSystem.SprintSpeed : MovementSystem.BaseWalkSpeed * (mountSpeed > 0f ? mountSpeed : 1f));
            float speed = movementLocked
                ? 0f
                : baseMoveSpeed
                    * state.Stats.MoveSpeedMultiplier
                    * (state.IsCreative ? 1f : _needs.GetMoveScale(state.Entity))
                    * statusMoveScale;
            _simulation.EnqueueCommand(SimulationCommand.MoveInput(
                state.Entity,
                state.PendingDirection,
                speed,
                state.LastClientTick,
                pendingJump,
                hullSpeed));
            state.HasPendingInput = false;
            state.IsPendingJump = false;
        }

        state.RegenerateMana(dt);
        this.MendEnchantedGearLocked(state, dt);
        if ((state.IsGodMode || state.IsCreative) && !state.IsDead)
        {
            if (_simulation.Entities.HasHealth(state.Entity))
            {
                HealthComponent maxHp = _simulation.Entities.GetHealth(state.Entity);
                if (maxHp.Current < maxHp.Max)
                {
                    _simulation.Entities.SetHealth(state.Entity, new HealthComponent(maxHp.Max, maxHp.Max));
                    _simulation.MarkDirty(state.Entity, EntityDirtyMask.Health);
                }
            }

            if (_simulation.Entities.HasComponent<NeedsComponent>(state.Entity))
            {
                ref NeedsComponent needs = ref _simulation.Entities.GetComponent<NeedsComponent>(state.Entity);
                needs.Food = needs.FoodMax;
                needs.Rest = needs.RestMax;
            }
        }

        this.PrepareNeedsForTickLocked(state, isSprinting);
        this.StepCavernHazardsLocked(state);

        if (state.PendingPickupLootId != 0UL)
        {
            if (state.Bout is null)
            {
                _ = _lootPickup.TryPickup(state, state.PendingPickupLootId, 84f * 84f);
            }

            state.PendingPickupLootId = 0UL;
        }
    }

    private void StepCavernHazardsLocked(PlayerState state)
    {
        if (this.WorldKind != WorldKind.Dungeon ||
            (long)_currentTick < state.NextTrapTriggerTick ||
            state.IsDead ||
            state.IsGodMode ||
            state.IsCreative ||
            !_simulation.Entities.HasTransform(state.Entity) ||
            !_simulation.Entities.HasHealth(state.Entity))
        {
            return;
        }

        Vector2 pos = _simulation.Entities.GetTransform(state.Entity).Position;
        int tileX = (int)MathF.Floor(pos.X / this.TileSize);
        int tileY = (int)MathF.Floor(pos.Y / this.TileSize);
        if (tileX == state.LastSafeHazardTileX && tileY == state.LastSafeHazardTileY)
        {
            return;
        }

        long nextTrapTick = state.NextTrapTriggerTick;
        Caverns.CavernHazardEffect effect = Caverns.CavernHazardService.TryTriggerEffectAtPlayerPosition(
            _chunkWorld,
            pos,
            (long)_currentTick,
            ref nextTrapTick);
        state.NextTrapTriggerTick = nextTrapTick;

        if (!effect.IsTriggered)
        {
            state.LastSafeHazardTileX = tileX;
            state.LastSafeHazardTileY = tileY;
            return;
        }

        state.LastSafeHazardTileX = int.MinValue;
        state.LastSafeHazardTileY = int.MinValue;

        // ADR-084 D8: the world is not held off by a duel; it is called off, then the hazard hits in full.
        _duels.CancelLocked(state);
        HealthComponent hp = _simulation.Entities.GetHealth(state.Entity);
        float nextHp = MathF.Max(0f, hp.Current - effect.Damage);
        _simulation.Entities.SetHealth(state.Entity, new HealthComponent(nextHp, hp.Max));
        _simulation.MarkDirty(state.Entity, EntityDirtyMask.Health);
        state.LastCombatDamageTick = _currentTick;
        state.IsStatsDirty = true;
        this.InterruptMealOnDamageLocked(state);

        bool hasDungeonWard = _statusEffects.HasDungeonWard(state.Entity);
        StatusDurationWard ward = StatusDurationWard.Of(state, hasDungeonWard);
        float wardedDuration = effect.StatusDurationSeconds * ward.ScaleFor(effect.StatusEffectKey);
        if (wardedDuration > 0f)
        {
            _ = _statusEffects.TryApply(
                state.Entity,
                effect.StatusEffectKey,
                Carbon.Combat.Statuses.StatusSource.Monster,
                0,
                wardedDuration,
                effect.StatusLevel);
        }

        bool killed = nextHp <= 0f;
        if (_simulation.TryGetNetworkIdentity(state.Entity, out NetworkIdentity netId))
        {
            this.QueueCombatHitLocked(pos, 0UL, netId.NetworkId, effect.Damage, nextHp, false, killed);
        }

        if (killed)
        {
            this.KillPlayerLocked(state, 0UL, pos, DeathCause.Monster);
        }
    }

    private bool IsBedroomCachedLocked(PlayerState state)
    {
        int rev = _chunkWorld.Buildings.Revision;
        if (state.RestRoomRevision != rev || state.RestRoomBedX != state.RestBedTileX || state.RestRoomBedY != state.RestBedTileY)
        {
            state.RestIsBedroom = RoomRoleClassifier.Classify(_chunkWorld.Buildings, state.RestBedTileX, state.RestBedTileY).Role == RoomRole.Bedroom;
            state.RestRoomRevision = rev;
            state.RestRoomBedX = state.RestBedTileX;
            state.RestRoomBedY = state.RestBedTileY;
        }

        return state.RestIsBedroom;
    }

    // Trader sales first, then hunts, characters, chunks and plots collected under one lock: a saved bag never runs ahead
    // of its hunt (ADR-088) or of the trader's stock, and a plot never runs ahead of its bag (ADR-103). Call with the
    // treasure ledger's gate held. Characters owed after a transfer have left the world, so they are added by hand.
    private async Task<List<Exception>?> SaveRowsGatedAsync(CancellationToken ct)
    {
        List<Exception>? failures = null;
        try
        {
            List<TraderSalesRecord> sales;
            lock (_gate)
            {
                sales = _trade.DrainDirtyLocked();
            }

            try
            {
                await _trade.SaveAsync(sales, ct).ConfigureAwait(false);
            }
            catch
            {
                lock (_gate)
                {
                    _trade.RequeueLocked(sales);
                }

                throw;
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            (failures ??= []).Add(ex);
        }

        TreasureHuntLedger.Batch hunts;
        WorldPersistenceFlusher.FlushBatch batch;
        List<Guid> traded = [];
        lock (_gate)
        {
            hunts = _treasureLedger.CollectLocked();
            foreach (PlayerState state in _players.Values)
            {
                // Read before the characters are collected, which clears the mark.
                Guid id = state.SourceCharacter.Id;
                if (hunts.HasHuntOf(id) && _persistence.HasTraded(id))
                {
                    traded.Add(id);
                }
            }

            // A record left by a save that failed after its character moved on is older than the owed one.
            foreach (Guid id in _owedTransfers.Keys)
            {
                if (this.FindPlayerByCharacterLocked(id) is null)
                {
                    _persistence.DiscardPending(id);
                }
            }

            batch = _flusher.CollectLocked(_persistence, _players.Values, _currentTick, _time.GetUtcNow());
            _plotsSaving = batch.Farm is not null;
        }

        bool huntsFailed = false;
        try
        {
            await _treasureLedger.SaveAsync(hunts, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            (failures ??= []).Add(ex);
            huntsFailed = true;
            lock (_gate)
            {
                HashSet<Guid> held = [];
                foreach (CharacterRecord deferred in WorldPersistenceFlusher.DeferUnsavedHunts(_persistence, batch, hunts, traded))
                {
                    _ = held.Add(deferred.Id);
                }

                _flusher.HoldBackPlotsLocked(batch, held);
            }
        }

        List<CharacterRecord> owed;
        lock (_gate)
        {
            owed = this.AddOwedLocked(batch, hunts, huntsFailed, traded.Count > 0);
        }

        await _flusher.SaveAsync(batch, ct).ConfigureAwait(false);
        lock (_gate)
        {
            this.SettleOwedLocked(batch);

            // The owed records stay owed if this failed; they were never marked in flight here.
            foreach (CharacterRecord record in owed)
            {
                _ = batch.Characters.Remove(record);
            }

            _plotsSaving = false;

            _flusher.CompleteLocked(_persistence, batch);
        }

        if (batch.Failures.Count > 0)
        {
            (failures ??= []).AddRange(batch.Failures);
        }

        return failures;
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Trader sales, chunk deltas and characters are saved independently: a failing store keeps its own rows dirty
    /// for the next flush, but never stops the other stores from saving in this one. The failures are rethrown at
    /// the end (one as-is, several as an <see cref="AggregateException"/>) so the host logs them.
    /// </remarks>
    public async Task FlushDirtyPersistenceAsync(CancellationToken ct = default)
    {
        List<Exception>? failures = null;
        await this.SaveTowerBestAsync(ct).ConfigureAwait(false);
        await this.SaveRiftProgressAsync(ct).ConfigureAwait(false); // Before the wallets below.

        // The gate is held over the whole save, so an older farm plot row never lands after a newer one (ADR-103).
        await _treasureLedger.EnterAsync(ct).ConfigureAwait(false);
        try
        {
            failures = await this.SaveRowsGatedAsync(ct).ConfigureAwait(false);
        }
        finally
        {
            _treasureLedger.Exit();
        }

        try
        {
            await _worldBounties.FlushDirtyAsync(ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            (failures ??= []).Add(ex);
        }

        try
        {
            await _codex.FlushDirtyAsync(ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            (failures ??= []).Add(ex);
        }

        // ADR-097: a war result being written is waited for; a failed write was logged and never faults the flush.
        if (_war is { } war)
        {
            await war.Saves.ConfigureAwait(false);
        }

        if (failures is null)
        {
            return;
        }

        ct.ThrowIfCancellationRequested();
        if (failures.Count == 1)
        {
            ExceptionDispatchInfo.Capture(failures[0]).Throw();
        }

        throw new AggregateException("Persistence flush failed for more than one store; the failed rows stay dirty for the next flush.", failures);
    }

    private void DispatchPendingTickOutputs()
    {
        _outbound.Dispatch(_outboundSink);
        this.MirrorTradeRequestsInChat();
        this.MirrorDuelInvitesInChat();
        this.DispatchGuildWar();
        this.DispatchWorldBoss();
        this.DispatchLevelChanges();
        this.DispatchHomeRecalls();
        this.DispatchTowerOutputs();
        _lifecycleEvents.DrainAndDispatch(this.LifecycleObserver);
    }

    private void DispatchLevelChanges()
    {
        IPlayerPresenceObserver? presence = this.Presence;
        if (presence is null || _dispatchLevelChanges.Count == 0)
        {
            _dispatchLevelChanges.Clear();
            return;
        }

        for (int i = 0; i < _dispatchLevelChanges.Count; i++)
        {
            (ulong connectionId, Guid characterId, ulong power) = _dispatchLevelChanges[i];
            presence.OnPlayerLevelChanged(connectionId, characterId, power);
        }

        _dispatchLevelChanges.Clear();
    }

    /// <summary>
    /// ADR-059 D10: each trade request sent this tick also lands in the invited player's chat as an Accept/Decline line
    /// (ADR-058 D9). Runs after the dispatch, outside the world lock; the answer is queued like a click on the notice.
    /// </summary>
    private void MirrorTradeRequestsInChat()
    {
        ISystemNoticeService? notices = this.Notices;
        while (_playerTrade.TakeChatOffer(out PlayerTradeService.ChatOffer offer))
        {
            if (notices is null)
            {
                continue;
            }

            ulong target = offer.TargetConnectionId;
            ulong requester = offer.RequesterNetworkId;
            _ = notices.Offer(
                target,
                SystemNoticeKind.TradeInvite,
                TimeSpan.FromSeconds(PlayerTradeService.RequestTimeoutSeconds),
                accept => _ = _playerTrade.SubmitTradeRespondAsync(target, requester, accept).AsTask(),
                offer.RequesterName);
        }
    }

    private void ProcessMonsterStructureInteractionsLocked()
    {
        if (_actorsByNetworkId.Count == 0)
        {
            return;
        }

        bool checkSiegeThisTick = (_currentTick % this.TickRate) == 0UL;
        bool hasTraps = _chunkWorld.Buildings.HasActiveTraps;
        if (!checkSiegeThisTick && !hasTraps)
        {
            return;
        }

        _killedByTrapScratch.Clear();
        float invTile = 1f / this.TileSize;

        foreach (KeyValuePair<ulong, NpcActorProfile> kvp in _actorsByNetworkId)
        {
            NpcActorProfile meta = kvp.Value;
            if (meta.Kind != EntityKind.Monster)
            {
                continue;
            }

            if (!_simulation.TryGetEntityByNetworkId(kvp.Key, out Entity ent) ||
                !_simulation.Entities.IsAlive(ent) ||
                !_simulation.Entities.HasTransform(ent))
            {
                continue;
            }

            Vector2 pos = _simulation.Entities.GetTransform(ent).Position;
            int mtx = (int)MathF.Floor(pos.X * invTile);
            int mty = (int)MathF.Floor(pos.Y * invTile);

            // ADR-096: a battle monster only touches the plot under attack; DefenceService drives its siege.
            if (hasTraps && kvp.Key != _bossNetworkId &&
                (!meta.IsBattleMonster || _defence.PlotAt(mtx, mty) is not null) &&
                _construction.TryGetTrapDamage(mtx, mty, out float trapDamage) &&
                _simulation.Entities.HasHealth(ent))
            {
                HealthComponent hp = _simulation.Entities.GetHealth(ent);
                if (!hp.IsDead)
                {
                    HealthComponent damaged = new(MathF.Max(0f, hp.Current - trapDamage), hp.Max);
                    _simulation.Entities.SetHealth(ent, in damaged);
                    _simulation.MarkDirty(ent, EntityDirtyMask.Health);
                    this.QueueCombatHitLocked(pos, kvp.Key, kvp.Key, trapDamage, damaged.Current, isCritical: false, isKilled: damaged.IsDead);
                    _ = _construction.DamageStructureFromMonster(mtx, mty, 1_000f);
                    if (damaged.IsDead)
                    {
                        _killedByTrapScratch.Add(kvp.Key);
                        continue;
                    }
                }
            }

            if (checkSiegeThisTick && !meta.IsBattleMonster &&
                _simulation.Entities.TryGetComponent(ent, out AiBrainComponent brain) &&
                brain.State == AiState.Chase &&
                brain.TargetEntity.IsValid &&
                _simulation.Entities.HasTransform(brain.TargetEntity))
            {
                Vector2 targetPos = _simulation.Entities.GetTransform(brain.TargetEntity).Position;
                Vector2 delta = targetPos - pos;
                int stepX = MathF.Abs(delta.X) >= MathF.Abs(delta.Y) ? Math.Sign(delta.X) : 0;
                int stepY = MathF.Abs(delta.Y) > MathF.Abs(delta.X) ? Math.Sign(delta.Y) : 0;
                if (stepX != 0 || stepY != 0)
                {
                    int targetTileX = mtx + stepX;
                    int targetTileY = mty + stepY;
                    if (_chunkWorld.Buildings.TryGetStructure(targetTileX, targetTileY, out StructureTile targetStruct) &&
                        targetStruct.IsSolid &&
                        targetStruct.Category != StructureCategory.Door)
                    {
                        _ = _construction.DamageStructureFromMonster(targetTileX, targetTileY, MathF.Max(10f, meta.AttackDamage));
                    }
                }
            }
        }

        for (int i = 0; i < _killedByTrapScratch.Count; i++)
        {
            ulong netId = _killedByTrapScratch[i];
            if (_simulation.TryGetEntityByNetworkId(netId, out Entity deadEnt))
            {
                _simulation.DespawnEntity(deadEnt);
            }

            _ = _actorsByNetworkId.Remove(netId);
        }
    }

    /// <returns>The damage dealt after mitigation; 0 when the hit was avoided or the target cannot be damaged.</returns>
    private float ApplyDamageToPlayerLocked(
        PlayerState? victim,
        ulong attackerNetId,
        Entity targetEntity,
        ulong targetNetId,
        Vector2 defPos,
        float rawDamage,
        DamageKind kind = DamageKind.Physical,
        string? attackProcEffectKey = null,
        float attackProcChance = 1f,
        byte attackProcLevel = 1)
    {
        if (!_simulation.Entities.IsAlive(targetEntity) ||
            !_simulation.Entities.HasHealth(targetEntity) ||
            victim?.IsDead == true ||
            (victim is not null && this.IsLeavingTowerLocked(victim)) ||
            victim?.IsGodMode == true ||
            victim?.IsCreative == true)
        {
            return 0f;
        }

        float monsterDamage = rawDamage;
        if (victim is not null)
        {
            int attackerLevel = _actorsByNetworkId.TryGetValue(attackerNetId, out NpcActorProfile attackerMeta)
                ? attackerMeta.Level
                : _progressionService.Config.GetEquivalentStage(victim.Power);
            monsterDamage = _progressionService.ResolveIncomingDamage(victim, rawDamage, kind, attackerLevel, out bool avoided);
            if (avoided)
            {
                // A dodged (or refused) hit deals nothing and does not count as a hit; clients show it as a miss.
                this.QueueCombatHitLocked(defPos, attackerNetId, targetNetId, 0f, _simulation.Entities.GetHealth(targetEntity).Current, false, false);
                return 0f;
            }

            // ADR-084 D8: restore first, then the monster's hit counts in full.
            _duels.CancelLocked(victim);
            victim.LastCombatDamageTick = _currentTick;
            victim.IsStatsDirty = true;
            _actions.WearArmor(victim, 0.5f);
            if (this.IsAboardLocked(victim))
            {
                this.WearBoatLocked(victim, _chunkWorld.WaterRules.BoatWearPerHit);
            }

            this.UnsaddleOnHitLocked(victim);
            this.InterruptMealOnDamageLocked(victim);
        }

        HealthComponent hp = _simulation.Entities.GetHealth(targetEntity);
        float nextHp = MathF.Max(0f, hp.Current - monsterDamage);
        bool killed = nextHp <= 0f;

        if (killed && victim is not null)
        {
            // ADR-031: the player stays dead where they fell until they ask to respawn.
            this.KillPlayerLocked(victim, attackerNetId, defPos, DeathCause.Monster);
        }
        else if (killed)
        {
            Vector2 sanctuaryPos = _chunkWorld.SpawnWorldPosition;
            _simulation.Entities.SetHealth(targetEntity, new HealthComponent(hp.Max, hp.Max));
            _simulation.EnqueueCommand(SimulationCommand.Teleport(targetEntity, sanctuaryPos));
            if (_simulation.Entities.HasVelocity(targetEntity))
            {
                _simulation.Entities.SetVelocity(targetEntity, new Velocity2D(0f, 0f, 5f));
            }

            this.ClearAggroAgainstTargetLocked(targetEntity, defPos);
            _statusEffects.Clear(targetEntity);
        }
        else
        {
            _simulation.Entities.SetHealth(targetEntity, new HealthComponent(nextHp, hp.Max));
            if (victim is not null && _actorsByNetworkId.TryGetValue(attackerNetId, out NpcActorProfile hitter) &&
                _simulation.TryGetEntityByNetworkId(attackerNetId, out Entity attackerEntity))
            {
                string? rareProcKey = null;
                float rareProcChance = 0f;
                byte rareProcLevel = 1;
                if (_simulation.Entities.TryGetComponent(attackerEntity, out MonsterComponent hitterMonster))
                {
                    if (hitterMonster.AffixMask != 0)
                    {
                        this.ApplyChampionAffixesOnHitLocked(attackerEntity, hitterMonster.AffixMask, monsterDamage, ref attackProcEffectKey, ref attackProcChance, ref attackProcLevel);
                    }

                    if ((hitterMonster.Traits & MonsterTraits.RareProc) != 0 &&
                        _creatureCatalog.GetDefinition(hitterMonster.MonsterIndex).RareProc is { } rareProc)
                    {
                        rareProcKey = rareProc.EffectKey;
                        rareProcChance = rareProc.HitChance;
                        rareProcLevel = rareProc.Level;
                    }
                }

                // ADR-036 D8 + ADR-048: proc level scales with monster level, night, and elite rank.
                _ = _statusEffects.OnMonsterHit(
                    targetEntity,
                    targetNetId,
                    attackerEntity,
                    attackerNetId,
                    hitter.ArchetypeId,
                    monsterDamage,
                    hp.Max,
                    _currentTick,
                    hitter.Level,
                    _creatures.Spawner.IsNight,
                    MonsterRankPolicy.GetStatusProcLevelBonus(_creatures.Spawner.Ranks, hitter.Rank),
                    attackProcEffectKey,
                    attackProcChance,
                    attackProcLevel,
                    StatusDurationWard.Of(victim),
                    rareProcKey,
                    rareProcChance,
                    rareProcLevel);
            }

            if (victim is not null && kind == DamageKind.Physical && monsterDamage > 0f)
            {
                this.ReflectThornsLocked(victim, attackerNetId, defPos, monsterDamage);
            }
        }

        _simulation.MarkDirty(targetEntity, EntityDirtyMask.Health);
        this.QueueCombatHitLocked(defPos, attackerNetId, targetNetId, monsterDamage, killed && victim is null ? hp.Max : nextHp, false, killed);
        return monsterDamage;
    }

    /// <summary>
    /// Reflects the victim's barbed-veil share (ADR-052, at most a few percent) of a physical hit back to the attacking
    /// monster through the ordinary player-hit path (armor and aggro apply; weapon enchants do not). Reflection never
    /// finishes a monster: it stops at 1 HP, so a kill (and its despawn) never happens inside the monster attack pass.
    /// </summary>
    private void ReflectThornsLocked(PlayerState victim, ulong attackerNetId, Vector2 defPos, float taken)
    {
        float share = victim.Enchants.Fraction(EnchantEffect.ThornsPercent);
        if (share <= 0f ||
            !_actorsByNetworkId.ContainsKey(attackerNetId) ||
            !_simulation.TryGetEntityByNetworkId(attackerNetId, out Entity attacker) ||
            !_simulation.Entities.IsAlive(attacker))
        {
            return;
        }

        float reflect = MathF.Min(taken * share, _simulation.Entities.HasHealth(attacker) ? _simulation.Entities.GetHealth(attacker).Current - 1f : 0f);
        if (reflect < 1f)
        {
            return;
        }

        Vector2 attackerPos = _simulation.Entities.HasTransform(attacker) ? _simulation.Entities.GetTransform(attacker).Position : defPos;
        Vector2 away = attackerPos - defPos;
        Vector2 dir = away.LengthSquared() > 1e-4f ? Vector2.Normalize(away) : Vector2.UnitX;
        _thornsScratch[0] = attacker;
        _ = _combat.ApplyMonsterHits(victim, defPos, dir, _thornsScratch, reflect, isCritical: false, knockbackSpeed: 0f);
    }

    private void ClearAggroAgainstTargetLocked(Entity victimEntity, Vector2 deathPos)
    {
        _simulation.OverlapCircle(deathPos, 480f, _combatHitScratch, out int count, MonsterLayer);
        EntityAttachmentStore<ThreatTable> threatStore = _simulation.Entities.GetAttachmentStore<ThreatTable>();

        for (int i = 0; i < count; i++)
        {
            Entity mob = _combatHitScratch[i];
            if (threatStore.TryGet(mob, out ThreatTable? table) && table is not null)
            {
                table.Clear();
            }

            if (_simulation.Entities.HasComponent<AiBrainComponent>(mob))
            {
                ref AiBrainComponent brain = ref _simulation.Entities.GetComponent<AiBrainComponent>(mob);
                if (brain.TargetEntity == victimEntity)
                {
                    brain = brain with
                    {
                        State = AiState.ReturnHome,
                        TargetEntity = Entity.Null,
                        WindupRemainingTicks = 0,
                        RepathCooldownTicks = 0,
                    };
                }
            }
        }
    }

    private void ProcessDespawnedEntitiesLocked()
    {
        ReadOnlySpan<EntityDespawnedEvent> despawns = _simulation.ReadEvents<EntityDespawnedEvent>();
        for (int i = 0; i < despawns.Length; i++)
        {
            ulong netId = despawns[i].NetworkId;
            if (netId != 0UL)
            {
                _groundLoot.Forget(netId);
                _ = _actorsByNetworkId.Remove(netId);
                _projectiles.Forget(netId);
            }
        }

        _simulation.ClearEvents<EntityDespawnedEvent>();
        _groundLoot.ForgetDeadStacks();
    }

    private void CollectNearbyConnectionsLocked(int tileX, int tileY, List<ulong> output)
    {
        Vector2 target = new((tileX + 0.5f) * this.TileSize, (tileY + 0.5f) * this.TileSize);
        this.CollectNearbyConnectionsAroundWorldLocked(target, output);
    }

    private void CollectNearbyConnectionsAroundWorldLocked(Vector2 target, List<ulong> output)
    {
        output.Clear();
        float radiusSq = (_replication.ViewRadius + (this.TileSize * 2f)) * (_replication.ViewRadius + (this.TileSize * 2f));
        foreach (KeyValuePair<ulong, PlayerState> kvp in _players)
        {
            PlayerState state = kvp.Value;
            if (!_simulation.Entities.HasTransform(state.Entity))
            {
                continue;
            }

            if (Vector2.DistanceSquared(_simulation.Entities.GetTransform(state.Entity).Position, target) <= radiusSq)
            {
                output.Add(kvp.Key);
            }
        }
    }
}
