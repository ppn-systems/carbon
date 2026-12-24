// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using System;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Application.World.Admin;
using Carbon.Application.World.Players;
using Carbon.Application.World.Quests;
using Carbon.Application.World.StatusEffects;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Maps;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Rooms;
using Carbon.Maps.Data;
using Carbon.Maps.Hydrology;
using Carbon.Simulation.Clock;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.ECS.Systems;
using Carbon.Simulation.Events;
using Carbon.Simulation.Networking;
using Carbon.Simulation.World;
using Carbon.Survival.Components;
using Carbon.Survival.Stamina;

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
            this.KeepPlayersInBoundsLocked();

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
            _guildVault.Commits.DrainLocked();
            _auction.Commits.DrainLocked();
            _mail.Commits.DrainLocked();
            _playerTrade.DrainLocked();
            _playerTrade.TickLocked();
            _duels.DrainLocked();
            _duels.TickLocked();
            this.War?.DrainLocked();
            this.War?.TickLocked();
            this.DrainNearbyLookupsLocked();
            this.DrainFeeChargesLocked();
            _admin.DrainLocked();

            foreach (KeyValuePair<ulong, PlayerState> kvp in _players)
            {
                _protection.ExpireLocked(kvp.Value);
                this.PreparePlayerForTickLocked(kvp.Value, dt);
            }

            _environment.StepLunarEvents(
                _currentTick,
                this.TickRate,
                this.WorldKind == WorldKind.Overworld,
                _creatures.Spawner.BloodMoon,
                _entropy,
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
            _settlements.RestUnloadedVillagers();
            _simulation.Tick(new FixedTickArgs(_currentTick, dt, _currentTick * dt));
            this.ProcessStatusPulsesLocked();
            this.ProcessSurvivalEventsLocked();
            _oxygen.Step(_players, dt);
            if ((_currentTick % this.TickRate) == 0UL)
            {
                this.AdvanceFoodSpoilageLocked(SpoilageStepSeconds);
            }
            _monsterSpawns.ProcessAttackUtilities();
            this.StepTreasureLocked();
            _baseDefence.StepDefenceLocked();
            _worldBoss.StepLocked();
            _monsterSpawns.BindSpawned();
            _monsterSpawns.QueueAttackPhases();

            _projectiles.Step();

            foreach (KeyValuePair<ulong, PlayerState> kvp in _players)
            {
                PlayerState state = kvp.Value;
                if (state.HasPendingAttack)
                {
                    // ADR-029 D5: a stunned player's attack input is dropped. One that came just before the swing cooldown
                    // ends stays for the tick it ends on.
                    state.HasPendingAttack = !_statusEffects.IsStunned(state.Entity) && _actions.Attack(state);
                }
            }

            this.StepPetsLocked(dt);
            _building.StepJobs(dt);
            _doors.StepAutoDoorsLocked();
            _siege.Step();
            this.StepLightningLocked();
            this.ProcessDespawnedEntitiesLocked();
            this.StepFishingLocked();
            _farming.StepHarvestSaveLocked();
            this.StepTowerLocked();
            this.StepRiftLocked();

            this.StepPropRegrowthLocked();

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

                // ADR-124 D5: nobody is there to be told anything, or to pick anything up.
                if (observer.IsLingering)
                {
                    this.RegenerateHealthLocked(observer);
                    continue;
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

                this.RegenerateHealthLocked(observer);

                // Friendly NPCs near settlements slowly mend damaged tools, blades, and armor within 110px.
                if ((_currentTick % (ulong)(this.TickRate * 2)) == 0UL &&
                    _npcReach.HasFriendlyNpcNear(obsPos, 110f * 110f))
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

                // Again, for what this tick's attacks and pickups changed.
                this.SyncGearLocked(observer);
                if (observer.IsStatsDirty || (_currentTick % 10UL) == 0UL)
                {
                    this.EnqueueStatsSyncLocked(observer, observer.HasLeveledUpPending);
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

    // Out-of-combat HP regeneration (progression.json: flat + % of max HP per second) after 6 s without a hit.
    private void RegenerateHealthLocked(PlayerState observer)
    {
        if ((_currentTick % this.TickRate) != 0UL ||
            observer.IsInCombat(_currentTick, this.TickRate) ||
            _needs.IsHealthRegenBlocked(observer.Entity) ||
            !_simulation.Entities.HasHealth(observer.Entity))
        {
            return;
        }

        HealthComponent php = _simulation.Entities.GetHealth(observer.Entity);
        if (php.Current > 0f && php.Current < php.Max)
        {
            float healAmount = MathF.Max(0f, observer.Stats.HealthRegenPerSecond) * _statusEffects.GetHealthRegenMultiplier(observer.Entity, _needs.Config);
            _simulation.Entities.SetHealth(observer.Entity, HealthMath.Heal(in php, healAmount));
            _simulation.MarkDirty(observer.Entity, EntityDirtyMask.Health);
            observer.IsPersistenceDirty = true;
        }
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
        _power.SwapLocked();
        _fastTravel.SwapLocked();
        _lifecycleEvents.SwapBuffers();
        _arenas.SwapLocked();
    }

    /// <summary>
    /// Readies one player for the simulation step, in this order: wake on input, stamina (sprint, regen, bedroom bonus),
    /// the queued move at the resulting speed, mana regen, enchant mending, needs, and a queued loot pickup.
    /// </summary>
    // The tick walks the tiles around a player. A position far enough out overflows those loops and they never end, so a
    // player who is out there, whatever put them, is brought back before anything reads the position.
    private void KeepPlayersInBoundsLocked()
    {
        float limit = AdminTileLimits.MaxTileFromOrigin * this.TileSize;
        float farEdge = limit + this.TileSize;
        foreach (KeyValuePair<ulong, PlayerState> kvp in _players)
        {
            PlayerState state = kvp.Value;
            if (!_simulation.Entities.HasTransform(state.Entity))
            {
                continue;
            }

            Vector2 position = _simulation.Entities.GetTransform(state.Entity).Position;
            if (position.X >= -limit && position.X < farEdge && position.Y >= -limit && position.Y < farEdge)
            {
                continue;
            }

            Vector2 kept = new(Keep(position.X, limit), Keep(position.Y, limit));
            _simulation.Entities.GetTransform(state.Entity).Position = kept;
            _simulation.EnqueueCommand(SimulationCommand.Teleport(state.Entity, kept));
        }
    }

    private static float Keep(float coordinate, float limit) =>
        float.IsNaN(coordinate) ? 0f : Math.Clamp(coordinate, -limit, limit);

    private void PreparePlayerForTickLocked(PlayerState state, float dt)
    {
        this.SyncGearLocked(state);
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
        _enchanting.MendEnchantedGearLocked(state, dt);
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
            state.IsProtected(_currentTick) ||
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
}
