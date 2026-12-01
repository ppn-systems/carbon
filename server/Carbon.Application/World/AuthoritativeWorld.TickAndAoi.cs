// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using System.Runtime.ExceptionServices;
using System.Threading.Tasks;
using System.Threading;
using System;
using Carbon.Abstractions.Chat;
using Carbon.Abstractions.Persistence;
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
using Carbon.Creatures.Scaling;
using Carbon.Items.Progression;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Props;
using Carbon.Maps.Streaming;
using Carbon.Simulation.Clock;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.ECS.Systems;
using Carbon.Simulation.ECS;
using Carbon.Simulation.Events;
using Carbon.Simulation.Networking;
using Carbon.Simulation.World;
using Carbon.Survival.Stamina;

namespace Carbon.Application.World;

public sealed partial class AuthoritativeWorld
{
    /// <inheritdoc/>
    public void StepFixedTick()
    {
        lock (_gate)
        {

            _currentTick++;
            float dt = 1f / this.TickRate;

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
            _furnaces.DrainLocked();
            _furnaces.TickLocked(_currentTick);
            _playerTrade.DrainLocked();
            _playerTrade.TickLocked();
            this.DrainNearbyLookupsLocked();
            this.DrainFeeChargesLocked();

            foreach (KeyValuePair<ulong, PlayerState> kvp in _players)
            {
                PlayerState state = kvp.Value;
                bool inputMoving = false;
                bool wantsSprint = false;
                if (state.HasPendingInput)
                {
                    inputMoving = state.PendingDirection.LengthSquared() > 1e-4f;
                    if (inputMoving || state.IsPendingJump)
                    {
                        this.WakeLocked(state);
                    }

                    wantsSprint = inputMoving && state.IsPendingSprint;
                }

                bool isMoving = inputMoving || this.IsPlayerMovingLocked(state);
                float staminaRegenMult = _statusEffects.GetStaminaRegenMultiplier(state.Entity)
                    * (1f + MathF.Min(MaxEnchantStaminaRegen, state.Enchants.Fraction(EnchantEffect.StaminaRegenPercent)));
                if (state.RestMode == RestMode.SleepingComfortable &&
                    RoomRoleClassifier.Classify(_chunkWorld.Buildings, state.RestBedTileX, state.RestBedTileY).Role == RoomRole.Bedroom)
                {
                    staminaRegenMult *= 1.25f;
                }

                StaminaTickOutcome staminaStep = _stamina.StepTick(
                    state,
                    dt,
                    wantsSprint,
                    isSwimming: state.SwimState >= SwimState.Swimming,
                    isMoving: isMoving,
                    staminaRegenMult);
                bool isSprinting = staminaStep.IsSprinting;

                if (state.HasPendingInput)
                {
                    // ADR-033: sprint drains stamina and is off while exhausted.
                    float speed = (isSprinting ? MovementSystem.SprintSpeed : MovementSystem.BaseWalkSpeed)
                        * state.Stats.MoveSpeedMultiplier
                        * _needs.GetMoveScale(state.Entity)
                        * _statusEffects.GetMoveScale(state.Entity);
                    _simulation.EnqueueCommand(SimulationCommand.MoveInput(
                        state.Entity,
                        state.PendingDirection,
                        speed,
                        state.LastClientTick,
                        state.IsPendingJump));
                    state.HasPendingInput = false;
                    state.IsPendingJump = false;
                }

                state.RegenerateMana(dt);
                this.MendEnchantedGearLocked(state, dt);

                this.PrepareNeedsForTickLocked(state, isSprinting);

                if (state.PendingPickupLootId != 0UL)
                {
                    _ = _inventory.TryPickup(state, state.PendingPickupLootId, 84f * 84f);
                    state.PendingPickupLootId = 0UL;
                }
            }

            _creatures.Spawner.TimeOfDayHours = WorldProgression.ComputeTimeOfDayHours(_currentTick, this.TickRate);
            _creatures.Ai.IsNight = _creatures.Spawner.IsNight;
            _simulation.Tick(new FixedTickArgs(_currentTick, dt, _currentTick * dt));
            this.ProcessStatusPulsesLocked();
            this.ProcessSurvivalEventsLocked();
            _oxygen.Step(_players, dt);
            if ((_currentTick % this.TickRate) == 0UL)
            {
                this.AdvanceFoodSpoilageLocked(SpoilageStepSeconds);
            }
            this.ProcessAttackUtilitiesLocked();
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

            this.ProcessBuildJobsLocked(dt);
            this.StepAutoDoorsLocked();
            this.ProcessMonsterStructureInteractionsLocked();
            this.ProcessDespawnedEntitiesLocked();

            if ((_currentTick % this.TickRate) == 0UL)
            {
                _respawnedPropsScratch.Clear();
                if (_chunkWorld.ProcessPropRespawns(_currentTick, _propRegrowth, this.TickRate, _isPropTileBlocked, _isPropTileWatched, _respawnedPropsScratch) > 0)
                {
                    for (int i = 0; i < _respawnedPropsScratch.Count; i++)
                    {
                        (int rtx, int rty, _, float durability, TreeGrowthStage stage) = _respawnedPropsScratch[i];
                        _ = _dirtyChunks.Add(Chunk2D.PackKey(Chunk2D.ToChunkCoord(rtx), Chunk2D.ToChunkCoord(rty)));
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
                if ((_currentTick % 10UL) == 0UL)
                {
                    _chunkWorld.UpdateAroundPosition(obsPos, chunkRadius: StreamChunkRadius, evictionRadius: 8, stream: kvp.Key);
                    _settlements.PopulateAround(obsPos, radius: 2);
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
                if (!observer.IsDead)
                {
                    _inventory.CollectNearbyGroundLoot(observer, obsPos);
                }

                this.QueueStatusEffectSyncLocked(observer);
                _oxygen.QueueSync(observer);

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

    private void SwapOutboundBuffersLocked() => _outbound.Swap();

    /// <inheritdoc/>
    /// <remarks>
    /// Trader sales, chunk deltas and characters are saved independently: a failing store keeps its own rows dirty
    /// for the next flush, but never stops the other stores from saving in this one. The failures are rethrown at
    /// the end (one as-is, several as an <see cref="AggregateException"/>) so the host logs them.
    /// </remarks>
    public async Task FlushDirtyPersistenceAsync(CancellationToken ct = default)
    {
        List<Exception>? failures = null;
        try
        {
            await _trade.FlushAsync(ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            (failures ??= []).Add(ex);
        }

        List<PersistedChunkDelta> chunkBatch = [];
        List<CharacterRecord> characterBatch = [];
        List<(ulong OwnerId, ulong GuestId, bool Allow)> permissionBatch = [];
        DateTimeOffset now = _time.GetUtcNow();

        lock (_gate)
        {
            if (_dirtyChunks.Count > 0)
            {
                foreach (long key in _dirtyChunks)
                {
                    (int cx, int cy) = UnpackKey(key);
                    if (_chunkWorld.TryGetDelta(cx, cy, out ChunkDelta? delta) && delta is not null)
                    {
                        chunkBatch.Add(new PersistedChunkDelta(
                            cx,
                            cy,
                            delta.Revision,
                            delta.GeneratorVersion,
                            delta.Serialize(_currentTick),
                            now,
                            this.WorldId));
                    }
                }

                _dirtyChunks.Clear();
            }

            _persistence.CollectBatch(_players.Values, characterBatch);
            if (_pendingPermissionWrites.Count > 0)
            {
                permissionBatch.AddRange(_pendingPermissionWrites);
                _pendingPermissionWrites.Clear();
            }
        }

        if (chunkBatch.Count > 0)
        {
            try
            {
                await _chunkDeltaStore.SaveBatchAsync(chunkBatch, ct).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                lock (_gate)
                {
                    for (int i = 0; i < chunkBatch.Count; i++)
                    {
                        _ = _dirtyChunks.Add(Chunk2D.PackKey(chunkBatch[i].ChunkX, chunkBatch[i].ChunkY));
                    }
                }

                (failures ??= []).Add(ex);
            }
        }

        if (characterBatch.Count > 0)
        {
            try
            {
                await _characterStore.SaveBatchAsync(characterBatch, ct).ConfigureAwait(false);
                lock (_gate)
                {
                    _persistence.Release(characterBatch);
                }
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                lock (_gate)
                {
                    _persistence.Requeue(characterBatch);
                }

                (failures ??= []).Add(ex);
            }
        }

        if (_buildPermissionStore is not null && permissionBatch.Count > 0)
        {
            for (int i = 0; i < permissionBatch.Count; i++)
            {
                (ulong ownerId, ulong guestId, bool allow) = permissionBatch[i];
                try
                {
                    if (allow)
                    {
                        await _buildPermissionStore.GrantAsync(ownerId, guestId, ct).ConfigureAwait(false);
                    }
                    else
                    {
                        await _buildPermissionStore.RevokeAsync(ownerId, guestId, ct).ConfigureAwait(false);
                    }
                }
                catch (Exception ex) when (ex is not OutOfMemoryException)
                {
                    lock (_gate)
                    {
                        _pendingPermissionWrites.Add((ownerId, guestId, allow));
                    }

                    (failures ??= []).Add(ex);
                }
            }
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

        _killedByTrapScratch.Clear();
        bool checkSiegeThisTick = (_currentTick % this.TickRate) == 0UL;
        float invTile = 1f / this.TileSize;

        foreach (KeyValuePair<ulong, NpcActorMeta> kvp in _actorsByNetworkId)
        {
            NpcActorMeta meta = kvp.Value;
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

            if (_construction.TryGetTrapDamage(mtx, mty, out float trapDamage) &&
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

            if (checkSiegeThisTick &&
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
                    if (_chunkWorld.Buildings.IsSolidAt(targetTileX, targetTileY))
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
        if (!_simulation.Entities.IsAlive(targetEntity) || !_simulation.Entities.HasHealth(targetEntity) || victim?.IsDead == true)
        {
            return 0f;
        }

        HealthComponent hp = _simulation.Entities.GetHealth(targetEntity);
        float monsterDamage = rawDamage;
        if (victim is not null)
        {
            int attackerLevel = _actorsByNetworkId.TryGetValue(attackerNetId, out NpcActorMeta attackerMeta) ? attackerMeta.Level : victim.Level;
            monsterDamage = _progressionService.ResolveIncomingDamage(victim, rawDamage, kind, attackerLevel, out bool avoided);
            if (avoided)
            {
                // A dodged (or refused) hit deals nothing and does not count as a hit; clients show it as a miss.
                this.QueueCombatHitLocked(defPos, attackerNetId, targetNetId, 0f, hp.Current, false, false);
                return 0f;
            }

            victim.LastCombatDamageTick = _currentTick;
            victim.IsStatsDirty = true;
            _actions.WearArmor(victim, 0.5f);
            this.InterruptMealOnDamageLocked(victim);
        }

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
            if (victim is not null && _actorsByNetworkId.TryGetValue(attackerNetId, out NpcActorMeta hitter) &&
                _simulation.TryGetEntityByNetworkId(attackerNetId, out Entity attackerEntity))
            {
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
                    MonsterRankPolicy.GetStatusProcLevelBonus(hitter.Rank),
                    attackProcEffectKey,
                    attackProcChance,
                    attackProcLevel,
                    StatusDurationWard.Of(in victim.Enchants));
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
