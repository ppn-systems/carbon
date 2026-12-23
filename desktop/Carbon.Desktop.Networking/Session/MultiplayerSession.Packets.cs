// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Combat.Statuses.Config;
using Carbon.Contracts.Common;
using Carbon.Contracts.Config.S2C;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Entities.S2C;
using Carbon.Contracts.Identity;
using Carbon.Contracts.Identity.C2S;
using Carbon.Contracts.Identity.S2C;
using Carbon.Contracts.Items.S2C;
using Carbon.Contracts.Maps.C2S;
using Carbon.Contracts.Maps.S2C;
using Carbon.Contracts.Social.S2C;
using Carbon.Desktop.Abstractions.Events;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.StatusEffects;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Networking.Player;
using Carbon.Desktop.Networking.Replication;
using Carbon.Desktop.Networking.World;
using Carbon.Items.Definitions;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Networking;
using Carbon.Maps.Props.Growth;
using Carbon.Maps.Streaming;
using Carbon.Progression.Actors;
using Carbon.Progression.Characters;
using Carbon.Progression.Skills;
using Carbon.Simulation.World;
using Nalix.Abstractions.Networking.Datagrams;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Codec.DataFrames;
using Nalix.Codec.Pooling;
using Nalix.SDK.Options;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.Session;

public sealed partial class MultiplayerSession : IGameplayPacketTransport
{
    private void SubscribeTcp(TcpSession tcp, CompositeSubscription tcpSubs)
    {
        _config.ResetForNewConnection();
        _modAssets.ResetForNewConnection();
        tcpSubs.Add(tcp.On<ConfigManifest>(_config.OnConfigManifest));
        tcpSubs.Add(tcp.On<ModAssetManifest>(_modAssets.OnAssetManifest));
        tcpSubs.Add(tcp.On<EntitySpawn>(this.OnEntitySpawn));
        tcpSubs.Add(tcp.On<EntityDespawn>(this.OnEntityDespawn));
        tcpSubs.Add(tcp.On<EntityDeltaBatch>(this.OnEntityDeltaBatch));
        tcpSubs.Add(tcp.On<CombatHit>(this.OnCombatHit));
        tcpSubs.Add(tcp.On<InventorySlotChanged>(this.OnInventorySlotChanged));
        tcpSubs.Add(tcp.On<EntityEquipmentChanged>(this.OnEntityEquipmentChanged));
        tcpSubs.Add(tcp.On<PlayerStatsSync>(this.OnPlayerStatsSync));
        tcpSubs.Add(tcp.On<StatusEffectSync>(this.OnStatusEffectSync));
        tcpSubs.Add(tcp.On<StaminaStatusSync>(this.OnStaminaStatusSync));
        tcpSubs.Add(tcp.On<ItemDurabilityAlert>(this.OnItemDurabilityAlert));
        tcpSubs.Add(tcp.On<WalletSync>(this.OnWalletSync));
        tcpSubs.Add(tcp.On<TraderStock>(_trading.OnStock));
        tcpSubs.Add(tcp.On<FurnaceStatus>(_furnace.OnStatus));
        tcpSubs.Add(tcp.On<ChestStatus>(_chest.OnStatus));
        tcpSubs.Add(tcp.On<BountyStatusSync>(_bounties.OnStatus));
        tcpSubs.Add(tcp.On<CodexStatusSync>(_codex.OnStatus));
        tcpSubs.Add(tcp.On<CodexProgressSync>(_codex.OnProgress));
        tcpSubs.Add(tcp.On<PlayerTradeInvite>(_playerTrade.OnInvite));
        tcpSubs.Add(tcp.On<PlayerTradeStatus>(_playerTrade.OnStatus));
        tcpSubs.Add(tcp.On<DuelStatus>(_duels.OnStatus));
        tcpSubs.Add(tcp.On<GuildWarStatus>(_guildWars.OnStatus));
        tcpSubs.Add(tcp.On<PartyStatus>(_party.OnStatus));
        tcpSubs.Add(tcp.On<PartyVitals>(_party.OnVitals));
        tcpSubs.Add(tcp.On<PetStatus>(_pets.OnStatus));
        tcpSubs.Add(tcp.On<ChatMessage>(_chat.OnChatMessage));
        tcpSubs.Add(tcp.On<SystemNotice>(_chat.OnSystemNotice));
        tcpSubs.Add(tcp.On<SystemNotice>(_achievements.OnNotice));
        tcpSubs.Add(tcp.On<AchievementStatus>(_achievements.OnStatus));
        tcpSubs.Add(tcp.On<PlayerTitleSync>(_achievements.OnTitles));
        tcpSubs.Add(tcp.On<ChatSettings>(_chat.OnChatSettings));
        tcpSubs.Add(tcp.On<CommandTreeSync>(_chat.OnCommandTreeSync));
        tcpSubs.Add(tcp.On<CommandFeedback>(_chat.OnCommandFeedback));
        tcpSubs.Add(tcp.On<WorldEnvironmentSync>(this.OnWorldEnvironmentSync));
        tcpSubs.Add(tcp.On<FriendList>(_social.OnFriendList));
        tcpSubs.Add(tcp.On<FriendPresence>(_social.OnFriendPresence));
        tcpSubs.Add(tcp.On<GuildInfo>(_social.OnGuildInfo));
        tcpSubs.Add(tcp.On<GuildVaultStatus>(_social.VaultPushes.OnStatus));
        tcpSubs.Add(tcp.On<GuildVaultLog>(_social.VaultPushes.OnLog));
        tcpSubs.Add(tcp.On<AuctionPage>(_auction.OnPage));
        tcpSubs.Add(tcp.On<AuctionOwnStatus>(_auction.OnOwnStatus));
        tcpSubs.Add(tcp.On<AuctionResult>(_auction.OnResult));
        tcpSubs.Add(tcp.On<MailPage>(_mail.OnPage));
        tcpSubs.Add(tcp.On<MailNotice>(_mail.OnNotice));
        tcpSubs.Add(tcp.On<GuildTagSync>(_social.OnGuildTagSync));
        tcpSubs.Add(tcp.On<BlockedList>(_social.OnBlockedList));
        tcpSubs.Add(tcp.On<GuildDirectorySync>(_social.OnGuildDirectorySync));
        tcpSubs.Add(tcp.On<GuildApplicationsSync>(_social.OnGuildApplicationsSync));
        tcpSubs.Add(tcp.On<PlayerDeath>(_death.OnPlayerDeath));
        tcpSubs.Add(tcp.On<FishingStatus>(_fishing.OnStatus));
        tcpSubs.Add(tcp.On<Carbon.Contracts.Maps.S2C.FarmPlotSync>(this.OnFarmPlotSync));
        tcpSubs.Add(tcp.On<QuestStatus>(this.OnQuestStatus));
        tcpSubs.Add(tcp.On<TreasureStatus>(_treasure.OnStatus));
        tcpSubs.Add(tcp.On<WorldBossStatus>(_worldBoss.OnStatus));
        tcpSubs.Add(tcp.On<TowerStatus>(this.OnTowerStatus));
        tcpSubs.Add(tcp.On<RiftStatus>(this.OnRiftStatus));
        tcpSubs.Add(tcp.On<DefenceStatus>(_defence.OnStatus));
        tcpSubs.Add(tcp.On<LightningWarning>(this.OnLightningWarning));
        tcpSubs.Add(tcp.On<SeasonStatus>(this.OnSeasonStatus));
        tcpSubs.Add(tcp.On<PlayerOxygenSync>(_water.OnPlayerOxygenSync));
        tcpSubs.Add(tcp.On<EnhancementAnnouncement>(this.OnEnhancementAnnouncement));
        tcpSubs.Add(tcp.On<SkillCastBroadcast>(this.OnSkillCastBroadcast));
        tcpSubs.Add(tcp.On<EntityAttackPhase>(this.OnEntityAttackPhase));
        tcpSubs.Add(tcp.On<MapPropChanged>(this.OnMapPropChanged));
        tcpSubs.Add(tcp.On<MapStructureChanged>(this.OnMapStructureChanged));
        tcpSubs.Add(tcp.On<MapConstructionChanged>(this.OnMapConstructionChanged));
        tcpSubs.Add(tcp.On<WorldZoneTransfer>(this.OnWorldZoneTransfer));
    }

    private void SubscribeUdp(DatagramSession udp, CompositeSubscription udpSubs)
    {
        udpSubs.Add(udp.On<EntityDeltaBatch>(this.OnEntityDeltaBatch));
        udpSubs.Add(udp.On<CombatHit>(this.OnCombatHit));
        udpSubs.Add(udp.On<EntitySpawn>(this.OnEntitySpawn));
        udpSubs.Add(udp.On<EntityDespawn>(this.OnEntityDespawn));
        udpSubs.Add(udp.On<EntityEquipmentChanged>(this.OnEntityEquipmentChanged));
        udpSubs.Add(udp.On<SkillCastBroadcast>(this.OnSkillCastBroadcast));
        udpSubs.Add(udp.On<EntityAttackPhase>(this.OnEntityAttackPhase));
    }

    private void MonitorConnectionHealth(float frameDt)
    {
        if (!this.IsReady)
        {
            return;
        }

        _connection.MonitorHealth(frameDt, _activeCharacterId != Guid.Empty, _onConnectionLost, _fullReconnect);
    }

    private void OnConnectionLost()
    {
        _fishing.Reset();
        _farmPlots.Reset();
        _treasure.Reset();
        _worldBoss.Reset();
        this.ResetSeason();
        _tower.Reset();
        _rift.Reset();
        _defence.Reset();
        _lightning.Reset();
        lock (_world.Gate)
        {
            _world.ClearEntities();
            _cachedRemoteViews = [];
            _remoteViewsDirty = true;
            _lockedTargetNetworkId = 0UL;
            _hudNotifications.Add(HudNotice.Error(GameText.Get("net.connection_lost")));
        }
    }

    private async Task ReconnectFullSessionBackgroundAsync()
    {
        try
        {
            TcpSession? restoredTcp = null;
            Vector2 rejoinPos = Vector2.Zero;

            if (Volatile.Read(ref _disposedFlag) != 0)
            {
                return;
            }

            await _connection.AcquireConnectGateAsync(_disposeCts.Token).ConfigureAwait(false);
            try
            {
                if (Volatile.Read(ref _disposedFlag) != 0 ||
                    !_connection.IsAutoReconnectEnabled ||
                    !this.IsReady ||
                    _activeCharacterId == Guid.Empty ||
                    string.IsNullOrWhiteSpace(_connection.ReconnectHost) ||
                    _connection.ReconnectPort == 0 ||
                    ((string.IsNullOrEmpty(_connection.LastUsername) || string.IsNullOrEmpty(_connection.LastPassword)) && _connection.LastToken.IsZero))
                {
                    return;
                }

                if (_connection.IsAuthenticated)
                {
                    return;
                }

                bool enteredWorld = false;
                try
                {
                    using CancellationTokenSource opCts = new(TimeSpan.FromSeconds(6));
                    TcpSession tcp = await _connection.OpenFreshTcpTransportLockedAsync(_connection.ReconnectHost, _connection.ReconnectPort, opCts.Token, allowResume: true).ConfigureAwait(false);
                    RequestOptions reqOpts = RequestOptions.Default.WithTimeout(5000).WithEncrypt(tcp.State.EncryptionEnabled);

                    // A remembered sign-in reconnects with its token; a typed one with the password kept in memory.
                    using AuthResult authRes = string.IsNullOrEmpty(_connection.LastPassword)
                        ? await RequestTokenSignInAsync(tcp, reqOpts, _connection.LastToken, opCts.Token).ConfigureAwait(false)
                        : await RequestPasswordSignInAsync(tcp, reqOpts, _connection.LastUsername, _connection.LastPassword, opCts.Token).ConfigureAwait(false);

                    if (authRes.Status is AuthStatus.InvalidCredentials or AuthStatus.Locked or AuthStatus.ProtocolMismatch)
                    {
                        _connection.DisableAutoReconnect();
                        Volatile.Write(ref _signedOutFlag, 1);
                        lock (_world.Gate)
                        {
                            _hudNotifications.Add(HudNotice.Error(GameText.Get("net.reconnect_auth_rejected")));
                        }

                        return;
                    }

                    if (authRes.Status != AuthStatus.Ok)
                    {
                        return;
                    }

                    using PacketScope<CharacterSelect> selectLease = PacketFactory<CharacterSelect>.Acquire();
                    selectLease.Value.CharacterId = _activeCharacterId;

                    lock (_world.Gate)
                    {
                        _world.ClearEntities();
                        _cachedRemoteViews = [];
                        _remoteViewsDirty = true;
                    }

                    using CharacterEnterWorld enter = await tcp.RequestAsync<CharacterEnterWorld>(
                        selectLease.Value,
                        reqOpts,
                        predicate: null,
                        opCts.Token).ConfigureAwait(false);

                    if (enter.Status != OpStatus.Ok)
                    {
                        return;
                    }

                    _connection.IsSignedIn = true;
                    enteredWorld = true;
                    restoredTcp = tcp;
                    rejoinPos = new Vector2(enter.PositionX, enter.PositionY);

                    this.ApplyReconnectedWorldState(enter);
                    try
                    {
                        await this.FetchInventorySnapshotAsync(tcp, reqOpts, opCts.Token).ConfigureAwait(false);
                    }
                    catch (Exception ex) when (ex is not OutOfMemoryException)
                    {
                        // Inventory snapshot sync will retry on next mutation if needed.
                    }

                    this.RequestMissingChunkDeltasAround(rejoinPos);
                    _ = _bounties.TryQuery();
                    _connection.ScheduleUdpReconnect(1.5f);
                }
                finally
                {
                    if (!enteredWorld)
                    {
                        _connection.IsSignedIn = false;
                        await _connection.TearDownTransportsAsync(clearResumeState: false).ConfigureAwait(false);
                    }
                }
            }
            finally
            {
                _connection.ReleaseConnectGate();
            }

            if (restoredTcp is not null)
            {
                CancellationToken sessionToken = _connection.SessionToken;
                await _connection.TryOpenAuthenticatedUdpAsync(restoredTcp, sessionToken).ConfigureAwait(false);
                _connection.MarkTcpRestored();
                lock (_world.Gate)
                {
                    _hudNotifications.Add(HudNotice.Success(GameText.Get("net.reconnected")));
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Session disposed or timed out during reconnect.
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Next tick backoff will retry automatically.
        }
    }

    private void ApplyLocalCharacterEntryLocked(CharacterEnterWorld enter, bool resetNeedsAndWallet)
    {
        _ = _world.RemoteEntities.TryRemove(enter.PlayerNetworkId, out _);
        _world.MonsterDeaths.Clear();
        _ = _world.AdvanceGeneration();
        _chunkRequests.Reset();
        _world.DirtyChunks.Clear();
        _reconciler.Clear();
        _clientTick = 0U;
        Volatile.Write(ref _latestServerTime, enter.TickRate > 0 ? enter.ServerTick / (double)enter.TickRate : 0.0);
        _hasServerReconcile = false;
        _visualOffset = Vector2.Zero;
        _selectedSlot = enter.SelectedHotbarSlot < 9 ? enter.SelectedHotbarSlot : (byte)0;
        this.ResetStaminaPrediction(enter.CurrentStamina);
        _local.ApplyEnterWorld(enter, resetNeedsAndWallet);
        _remoteViewsDirty = true;
        _cachedRemoteViews = [];
        _lockedTargetNetworkId = 0UL;
        _wasMovingLastTick = false;
        _idleKeepAliveTimer = 0f;
        _tileSize = enter.TileSize > 0f ? enter.TileSize : 32f;
        _tickRate = enter.TickRate > 0 ? enter.TickRate : (ushort)30;
        _localNetworkId = enter.PlayerNetworkId;
    }

    /// <inheritdoc />
    public int GetSkillUpgradeCost(byte currentRank, bool isPassive = false) => CharacterProgressionPolicy.GetUpgradeCost(currentRank, isPassive);

    /// <inheritdoc/>
    public bool CanUpgradeSkill(SkillDefinition skill, byte currentRank, out int cost)
    {
        cost = 0;
        return false;
    }

    private void ApplyReconnectedWorldState(CharacterEnterWorld enter)
    {
        lock (_world.Gate)
        {
            this.ApplyLocalCharacterEntryLocked(enter, resetNeedsAndWallet: false);

            // The world swap runs on the main thread, before the chunk deltas requested next (same FIFO inbox), so the
            // renderer never sees ChunkWorld2D/WorldSimulation replaced mid-frame (audit TS-2). Only plain values are
            // captured: `enter` is a pooled packet disposed when the reconnect returns.
            Vector2 rejoinPos = new(enter.PositionX, enter.PositionY);
            ulong worldSeed = enter.WorldSeed;
            float frequency = enter.Frequency;
            this.PostWorldMutation(WorldInboxEvent.ForRejoin(rejoinPos, worldSeed, frequency));
        }
    }

    void IWorldInboxSink.RebuildWorldForRejoin(Vector2 rejoinPos, ulong worldSeed, float frequency)
    {
        lock (_world.Gate)
        {
            if (_world.ChunkWorld is not null &&
                _world.Simulation is not null &&
                _world.Simulation.Entities.IsAlive(_localPlayer) &&
                _world.Seed == worldSeed)
            {
                _world.Simulation.BindNetworkIdentity(_localPlayer, _localNetworkId);
                _world.Simulation.Entities.GetTransform(_localPlayer).Position = rejoinPos;
                _world.Simulation.EnqueueCommand(SimulationCommand.Teleport(_localPlayer, rejoinPos));
                this.StreamAndMaterializeAroundLocked(_world.ChunkWorld, rejoinPos, chunkRadius: 4, evictionRadius: 8);
            }
            else
            {
                this.InitializeZoneWorldLocked(_world.Id, _world.Kind, _world.GeneratorKind, worldSeed, frequency, rejoinPos);
            }
        }
    }

    private void OnWorldEnvironmentSync(WorldEnvironmentSync pkt)
    {
        if (pkt.ServerTick > 0UL && _tickRate > 0)
        {
            double pktTime = pkt.ServerTick / (double)_tickRate;
            Volatile.Write(ref _latestServerTime, pktTime);
        }

        _environment = new ReplicatedEnvironmentState(
            pkt.TimeOffsetTicks,
            pkt.IsTimeFrozen,
            pkt.FrozenHour,
            pkt.Weather,
            pkt.RainIntensity,
            pkt.ServerTick,
            pkt.ActiveNightEvent,
            pkt.NightEventPhase,
            pkt.MoonPhaseOverride);
        _farmPlots.SetRaining(pkt.Weather != Carbon.Contracts.Maps.WeatherKind.Clear, Stopwatch.GetElapsedTime(0).TotalSeconds);
    }

    internal void OnWorldZoneTransfer(WorldZoneTransfer transfer)
    {
        _fishing.Reset();
        _farmPlots.Reset();
        _treasure.Reset();
        _worldBoss.Reset();
        this.ResetSeason();
        _defence.Reset();
        _lightning.Reset();
        if (!string.Equals(transfer.WorldId, WorldGeneratorFactory.TowerKind, StringComparison.Ordinal))
        {
            _tower.LeaveArena();
        }

        int generation;
        lock (_world.Gate)
        {
            _localNetworkId = transfer.PlayerNetworkId;
            _world.ClearEntities();
            _cachedRemoteViews = [];
            _remoteViewsDirty = true;
            generation = _world.AdvanceGeneration();
        }

        Vector2 pos = new(transfer.PositionX, transfer.PositionY);
        this.PostWorldMutation(WorldInboxEvent.ForZoneTransfer(
            transfer.PlayerNetworkId,
            transfer.WorldId,
            transfer.WorldKind,
            transfer.GeneratorKind,
            transfer.WorldSeed,
            transfer.Frequency,
            pos,
            transfer.ServerTick,
            generation));
    }

    void IWorldInboxSink.ApplyZoneTransfer(in WorldInboxEvent evt)
    {
        lock (_world.Gate)
        {
            _localNetworkId = evt.PlayerNetworkId;
            if (evt.WorldGeneration == 0)
            {
                _world.ClearEntities();
                _ = _world.AdvanceGeneration();
            }
            else
            {
                _ = _world.RemoteEntities.TryRemove(evt.PlayerNetworkId, out _);
                _world.MonsterDeaths.Clear();
            }

            _cachedRemoteViews = [];
            _remoteViewsDirty = true;
            _chunkRequests.Reset();
            _world.DirtyChunks.Clear();
            _pendingServerReconcile = Vector2.Zero;
            _pendingServerVelocity = Vector2.Zero;
            if (evt.ServerTick > 0UL && _tickRate > 0)
            {
                Volatile.Write(ref _latestServerTime, evt.ServerTick / (double)_tickRate);
            }

            if (_environment is { } env && env.ServerTick < evt.ServerTick)
            {
                _environment = null;
            }

            this.InitializeZoneWorldLocked(
                evt.WorldId ?? "skyhaven",
                evt.WorldKind,
                evt.GeneratorKind ?? "skyhaven",
                evt.WorldSeed,
                evt.Frequency,
                evt.RejoinPosition);
        }

        _chest.Close();
        this.RequestMissingChunkDeltasAround(evt.RejoinPosition);
    }

    private ValueTask SendGameplayPacketAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TPacket>(
        TPacket packet,
        DeliveryMethod deliveryMethod,
        byte channel)
        where TPacket : PacketBase<TPacket>, IPacketStaticOpcode, new() =>
        _connection.SendGameplayPacketAsync(packet, deliveryMethod, channel);

    private ValueTask SendTcpPacketAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TPacket>(TPacket packet)
        where TPacket : PacketBase<TPacket>, IPacketStaticOpcode, new() =>
        _connection.SendTcpPacketAsync(packet);

    /// <inheritdoc/>
    ValueTask IGameplayPacketTransport.SendTcpAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TPacket>(TPacket packet) => this.SendTcpPacketAsync(packet);

    /// <inheritdoc/>
    ValueTask IGameplayPacketTransport.SendGameplayAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TPacket>(TPacket packet, DeliveryMethod deliveryMethod, byte channel) =>
        this.SendGameplayPacketAsync(packet, deliveryMethod, channel);

    private void RequestMissingChunkDeltasAround(Vector2 pos)
    {
        if (_connection.Tcp is not { IsConnected: true } || _world.ChunkWorld is null)
        {
            return;
        }

        int cx0 = Chunk2D.ToChunkCoord((int)MathF.Floor(pos.X / _tileSize));
        int cy0 = Chunk2D.ToChunkCoord((int)MathF.Floor(pos.Y / _tileSize));
        Span<long> keys = stackalloc long[ChunkDeltaRequests.MaxPerCollect];
        int count = _chunkRequests.Collect(cx0, cy0, NowSeconds(), keys);
        for (int i = 0; i < count; i++)
        {
            (int cx, int cy) = Chunk2D.UnpackKey(keys[i]);
            _ = this.SyncChunkDeltaAsync(cx, cy);
        }
    }

    private static double NowSeconds() => Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;

    private async Task SyncChunkDeltaAsync(int cx, int cy)
    {
        long key = Chunk2D.PackKey(cx, cy);
        int generation = _world.Generation;
        bool gateAcquired = false;
        try
        {
            await _chunkSyncGate.WaitAsync(_disposeCts.Token).ConfigureAwait(false);
            gateAcquired = true;
            if (_world.Generation != generation)
            {
                return;
            }

            if (ReferenceEquals(_lastStreamedChunkWorld, _world.ChunkWorld))
            {
                int curCx = Volatile.Read(ref _lastStreamedChunkX);
                int curCy = Volatile.Read(ref _lastStreamedChunkY);
                if (Math.Abs(cx - curCx) > ChunkDeltaRequests.Radius || Math.Abs(cy - curCy) > ChunkDeltaRequests.Radius)
                {
                    _chunkRequests.Completed(key, ChunkRequestOutcome.NoDelta, NowSeconds());
                    return;
                }
            }

            TcpSession? tcp = _connection.Tcp;
            if (tcp is null || !tcp.IsConnected)
            {
                if (_world.Generation == generation)
                {
                    _chunkRequests.Completed(key, ChunkRequestOutcome.Failed, NowSeconds());
                }

                return;
            }

            bool receivedDelta = false;
            RequestOptions reqOpts = RequestOptions.Default.WithTimeout(1500).WithEncrypt(tcp.State.EncryptionEnabled);
            using PacketScope<MapChunkRequest> reqLease = PacketFactory<MapChunkRequest>.Acquire();
            reqLease.Value.ChunkX = cx;
            reqLease.Value.ChunkY = cy;
            reqLease.Value.KnownRevision = 0U;

            await foreach (MapChunkDelta packet in tcp.StreamAsync<MapChunkDelta>(
                reqLease.Value,
                reqOpts,
                _disposeCts.Token).ConfigureAwait(false))
            {
                if (packet.IsTerminator)
                {
                    continue;
                }

                if (_world.Generation != generation)
                {
                    return;
                }

                ChunkDelta domainDelta = ChunkDeltaPacketMapper.FromPacket(packet);
                receivedDelta = true;

                // Imported on the main thread so the renderer never reads a chunk mid-import (audit TS-2).
                this.PostWorldMutation(WorldInboxEvent.ForChunkDelta(cx, cy, domainDelta, generation));
            }

            if (_world.Generation == generation)
            {
                _chunkRequests.Completed(key, receivedDelta ? ChunkRequestOutcome.Delta : ChunkRequestOutcome.NoDelta, NowSeconds());
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            if (_world.Generation == generation)
            {
                _chunkRequests.Completed(key, ChunkRequestOutcome.Failed, NowSeconds());
            }
        }
        finally
        {
            if (gateAcquired)
            {
                try
                {
                    _ = _chunkSyncGate.Release();
                }
                catch (ObjectDisposedException)
                {
                }
            }
        }
    }

    internal void OnEntitySpawn(EntitySpawn pkt)
    {
        if (pkt.NetworkId == _localNetworkId)
        {
            lock (_world.Gate)
            {
                _local.ApplyLocalSpawn(pkt);
            }

            return;
        }

        RemoteEntityState state = RemoteEntityState.FromSpawn(
            pkt,
            _entityNames.Resolve(pkt.Kind, pkt.ArchetypeId, pkt.LootCurrency, pkt.Kind == EntityKind.Npc ? _npcs.Current.GetSpec(pkt.ArchetypeId).Name : null));

        lock (_world.Gate)
        {
            EntitySnapshotApplier.ApplySpawn(state, _latestServerTime, _world.RemoteEntities);
            _remoteViewsDirty = true;
        }
    }

    /// <summary>
    /// A monster that despawns at or below 2% of its max health counts as killed. Health 0 is the normal kill;
    /// the 2% threshold covers the case where the final health update is ordered after the despawn and the
    /// client only saw a near-zero value. A monster that merely left the Area of Interest keeps its health and vanishes at once.
    /// </summary>
    private static bool IsKilledMonster(RemoteEntityState s) =>
        s.Kind == EntityKind.Monster && (s.IsKilled || (s.MaxHealth > 0f && s.CurrentHealth <= s.MaxHealth * 0.02f));

    internal void OnEntityDespawn(EntityDespawn pkt)
    {
        lock (_world.Gate)
        {
            if (_world.RemoteEntities.TryRemove(pkt.NetworkId, out RemoteEntityState? removed))
            {
                double renderTime = Math.Max(0.0, _latestServerTime - InterpolationDelaySeconds);
                RemoteEntityView view = this.BuildRemoteView(removed, GameText.Current, renderTime);
                if (IsKilledMonster(removed))
                {
                    _world.MonsterDeaths.RecordKilled(in view);
                }
                else if (removed.Kind == EntityKind.Monster)
                {
                    _world.MonsterDeaths.StashRecentDespawn(in view);
                }
            }

            _remoteViewsDirty = true;
            if (pkt.NetworkId == _lockedTargetNetworkId)
            {
                _lockedTargetNetworkId = 0UL;
            }
        }
    }

    private void OnEntityEquipmentChanged(EntityEquipmentChanged pkt)
    {
        lock (_world.Gate)
        {
            if (pkt.NetworkId == _localNetworkId)
            {
                _local.Power = Math.Max(100UL, pkt.Power);
                if (pkt.MaxHealth > 0f)
                {
                    _local.MaxHealth = MathF.Max(1f, pkt.MaxHealth);
                }

                return;
            }

            if (_world.RemoteEntities.TryGetValue(pkt.NetworkId, out RemoteEntityState? state))
            {
                state.ApplyEquipment(pkt);

                _remoteViewsDirty = true;
            }
        }
    }

    private void OnEnhancementAnnouncement(EnhancementAnnouncement pkt)
    {
        lock (_world.Gate)
        {
            string item = _items.GetDisplayName(pkt.ItemId);
            string who = string.IsNullOrWhiteSpace(pkt.PlayerName) ? GameText.Get("forge.announce.someone") : pkt.PlayerName;
            if (pkt.Outcome is EnhancementOutcome.Success or EnhancementOutcome.Destroyed)
            {
                _hudNotifications.Add(HudNotice.Info(GameText.Format(
                    pkt.Outcome == EnhancementOutcome.Success ? "forge.announce.success" : "forge.announce.destroyed",
                    new TextArg("player", who),
                    new TextArg("item", item),
                    new TextArg("level", pkt.Level))));
            }
        }
    }

    private void OnWalletSync(WalletSync pkt)
    {
        lock (_world.Gate)
        {
            // Pushes can be reordered; only apply a newer server sequence (ADR-012).
            _ = _local.ApplyWalletSync(pkt);
        }
    }

    private void OnPlayerStatsSync(PlayerStatsSync pkt)
    {
        lock (_world.Gate)
        {
            ulong powerGain = _local.ApplyStatsSync(pkt);
            _stamina.SyncCurrent(pkt.CurrentStamina);
            this.SyncLocalPlayerCreativePhysicsLocked();

            Vector2 localPos = _world.Simulation is not null && _world.Simulation.Entities.IsAlive(_localPlayer)
                ? _world.Simulation.GetInterpolatedPosition(_localPlayer) + _visualOffset
                : Vector2.Zero;

            if (powerGain > 0UL && _inventoryLoaded)
            {
                _combatEvents.Add(new CombatFeedbackEvent(
                    localPos + new Vector2(0f, -24f),
                    powerGain,
                    IsCritical: false,
                    IsHeal: true,
                    Label: GameText.Format("hud.xp_gain", new TextArg("amount", Carbon.Desktop.Abstractions.Formatting.PowerNumberFormatter.FormatCompact(powerGain))),
                    IsExperience: true));
            }
        }
    }

    private void OnSkillCastBroadcast(SkillCastBroadcast pkt)
    {
        // A firework is seen by everyone near, its own lighter included. The aim point is 64 units above where it was lit.
        if (AbilityInputEncoding.TryDecodeFireworkCast(pkt.AbilitySlot, out byte firework))
        {
            _fireworks.Add(new Vector2(pkt.AimX, pkt.AimY + 64f), firework);
            return;
        }

        lock (_world.Gate)
        {
            if (pkt.CasterNetworkId != _localNetworkId &&
                _world.RemoteEntities.TryGetValue(pkt.CasterNetworkId, out RemoteEntityState? caster))
            {
                Vector2 delta = new(pkt.AimX - caster.Position.X, pkt.AimY - caster.Position.Y);
                if (delta.LengthSquared() > 1e-4f)
                {
                    caster.FacingDir = Vector2.Normalize(delta);
                }

                bool isProjectile = false;
                if (AbilityInputEncoding.TryDecodePlayerProjectileCast(pkt.AbilitySlot, out byte projArch))
                {
                    isProjectile = true;
                    caster.ActiveActionKind = projArch is 2 or 6 ? ActionAnimationKind.StaffCast : ActionAnimationKind.BowShot;
                }
                else if (AbilityInputEncoding.TryDecodeMonsterProjectileCast(pkt.AbilitySlot, out byte mProjArch))
                {
                    isProjectile = true;
                    caster.ActiveActionKind = mProjArch == 5
                        ? ActionAnimationKind.MonsterBowShot
                        : ActionAnimationKind.MonsterSpellCast;
                }
                else if (AbilityInputEncoding.TryDecodeMonsterMeleeCast(pkt.AbilitySlot, out _))
                {
                    caster.ActiveActionKind = caster.ArchetypeId is WorldActorCatalog.RockGolem or WorldActorCatalog.CrimsonDemon
                        ? ActionAnimationKind.MonsterHeavySlam
                        : ActionAnimationKind.MonsterStrike;
                }
                else if (_skills.Current.TryGet(pkt.AbilitySlot, out SkillDefinition? skillDef) && skillDef is not null)
                {
                    caster.ActiveActionKind = ActionAnimationRules.MapSkillAnimKind(skillDef.AnimArchetype);
                    Vector2 aimDir = delta.LengthSquared() > 1e-4f ? Vector2.Normalize(delta) : caster.FacingDir;
                    SkillSpec remoteSpec = skillDef.EvaluateRank(Math.Max((byte)1, pkt.SkillRank));
                    this.EmitSkillVfxLocked(
                        caster.Position,
                        new Vector2(pkt.AimX, pkt.AimY),
                        aimDir,
                        skillDef,
                        in remoteSpec,
                        caster.NetworkId,
                        followLocal: false);
                }
                else
                {
                    caster.ActiveActionKind = ActionAnimationKind.SwordSlash;
                }

                caster.StartSwing(caster.ActiveActionKind, isProjectile ? 0.28f : 0.45f, _comboClock);
                _remoteViewsDirty = true;
            }
        }
    }

    private void OnEntityAttackPhase(EntityAttackPhase pkt)
    {
        lock (_world.Gate)
        {
            if (!_world.RemoteEntities.TryGetValue(pkt.NetworkId, out RemoteEntityState? attacker))
            {
                return;
            }

            attacker.ApplyAttackPhase(pkt, _tickRate);
            if (pkt.Phase == AttackPhase.Active && pkt.VisualVfxId != 0 && Enum.IsDefined((VfxClipId)pkt.VisualVfxId))
            {
                Vector2 vfxPos = pkt.AttackKind is AttackKind.Spell or AttackKind.Leap
                    ? attacker.AttackTarget
                    : attacker.Position + (attacker.AttackDirection * 22f);
                float rotation = MathF.Atan2(attacker.AttackDirection.Y, attacker.AttackDirection.X);
                float vfxScale = pkt.AreaRadius > 1f ? Math.Clamp(pkt.AreaRadius / 46f, 0.85f, 2.5f) : 1.0f;
                _vfxEvents.Add(new WorldVfxEvent((VfxClipId)pkt.VisualVfxId, vfxPos, rotation, vfxScale));
            }
            else if (pkt.Phase == AttackPhase.Windup &&
                     attacker.Rank >= MonsterRank.Elite &&
                     pkt.AttackKind is AttackKind.Spell or AttackKind.Leap)
            {
                _vfxEvents.Add(new WorldVfxEvent(
                    VfxClipId.SymbolWarningSmall,
                    attacker.Position + new Vector2(0f, -26f),
                    0f,
                    0.95f));
                float windupSecs = pkt.PhaseDurationTicks / (float)Math.Max(1, (int)_tickRate);
                float ringScale = pkt.AreaRadius > 1f ? Math.Clamp(pkt.AreaRadius / 48f, 0.75f, 2.0f) : 1.0f;
                _vfxEvents.Add(new WorldVfxEvent(
                    VfxClipId.ChargeUpSmall,
                    attacker.AttackTarget,
                    0f,
                    ringScale,
                    DurationOverrideSeconds: windupSecs > 0.1f ? windupSecs : 0.65f));
            }

            _remoteViewsDirty = true;
        }
    }

    private void OnEntityDeltaBatch(EntityDeltaBatch pkt)
    {
        double snapshotTime = pkt.ServerTick / (double)_tickRate;
        lock (_world.Gate)
        {
            Volatile.Write(ref _latestServerTime, Math.Max(_latestServerTime, snapshotTime));
            _pendingServerAckTick = pkt.LastProcessedClientTick;
            _pendingServerReconcile = new Vector2(pkt.SelfPositionX, pkt.SelfPositionY);
            _pendingServerVelocity = Vector2.Zero;
            _hasServerReconcile = true;

            EntitySnapshotApplier.ApplyDeltaBatch(pkt, snapshotTime, _localNetworkId, _local, _world.RemoteEntities);
            _remoteViewsDirty = true;
        }
    }

    /// <summary>Seconds the red hit vignette fades over (visual only) after the local player is hit.</summary>
    private const float HitVignetteFadeSeconds = 0.45f;

    internal void OnCombatHit(CombatHit pkt)
    {
        lock (_world.Gate)
        {
            _remoteViewsDirty = true;
            Vector2 worldPos = _world.Simulation is not null && _world.Simulation.Entities.IsAlive(_localPlayer)
                ? _world.Simulation.GetInterpolatedPosition(_localPlayer) + _visualOffset
                : Vector2.Zero;
            float defenderMax = 0f;

            if (pkt.DefenderNetworkId == _localNetworkId)
            {
                _local.Health = pkt.RemainingHealth;
                defenderMax = _local.MaxHealth;
                if (pkt.Damage > 0f)
                {
                    _localHitFlashTimer = 0.16f;
                    _damageVignetteTimer = HitVignetteFadeSeconds;
                }

                if (pkt.IsKilled)
                {
                    _lockedTargetNetworkId = 0UL;
                    _combatEvents.Add(new CombatFeedbackEvent(
                        worldPos + new Vector2(0f, -20f),
                        0f,
                        IsCritical: true,
                        IsHeal: false,
                        Label: GameText.Get("hud.slain_short")));
                }
            }
            else if (_world.RemoteEntities.TryGetValue(pkt.DefenderNetworkId, out RemoteEntityState? defenderState))
            {
                defenderState.CurrentHealth = pkt.RemainingHealth;
                defenderMax = defenderState.MaxHealth;
                worldPos = defenderState.Position;
                if (pkt.Damage > 0f && CombatPacketViews.FlashesDefenderOnArrival(pkt.AttackerNetworkId, _localNetworkId))
                {
                    defenderState.HitFlashTimer = 0.16f;
                }

                if (pkt.IsKilled)
                {
                    defenderState.IsKilled = true;
                    defenderState.CurrentHealth = 0f;
                    if (pkt.DefenderNetworkId == _lockedTargetNetworkId)
                    {
                        _lockedTargetNetworkId = 0UL;
                    }

                    // Promote killed monsters immediately instead of waiting for TCP EntityDespawn so moving
                    // targets cannot have health overwritten by an older in-flight delta or vanish silently.
                    if (defenderState.Kind == EntityKind.Monster)
                    {
                        double renderTime = Math.Max(0.0, _latestServerTime - InterpolationDelaySeconds);
                        RemoteEntityView dyingView = this.BuildRemoteView(defenderState, GameText.Current, renderTime);
                        _ = _world.RemoteEntities.TryRemove(pkt.DefenderNetworkId, out _);
                        _world.MonsterDeaths.RecordKilled(in dyingView);
                    }
                }
            }
            else if (pkt.IsKilled && _world.MonsterDeaths.TryPromoteRecentDespawnToKilled(pkt.DefenderNetworkId, out RemoteEntityView killedStashed))
            {
                worldPos = killedStashed.Position;
                defenderMax = killedStashed.MaxHealth;
                if (pkt.DefenderNetworkId == _lockedTargetNetworkId)
                {
                    _lockedTargetNetworkId = 0UL;
                }
            }
            else if (!pkt.IsKilled && _world.MonsterDeaths.TryPeekRecentDespawn(pkt.DefenderNetworkId, out RemoteEntityView peeked))
            {
                worldPos = peeked.Position;
                defenderMax = peeked.MaxHealth;
            }

            if (pkt.AttackerNetworkId != _localNetworkId &&
                _world.RemoteEntities.TryGetValue(pkt.AttackerNetworkId, out RemoteEntityState? attackerState))
            {
                Vector2 aimDelta = worldPos - attackerState.Position;
                if (aimDelta.LengthSquared() > 1e-4f)
                {
                    attackerState.FacingDir = Vector2.Normalize(aimDelta);
                }

                ActionAnimationKind attackerKind = attackerState.Kind is EntityKind.Monster or EntityKind.Pet
                    ? ActionAnimationKind.MonsterStrike
                    : ActionAnimationRules.ResolveActionKind(_items.Rules.Items.TryGet(attackerState.EquippedWeaponId, out ItemArchetype? attackerWeapon) ? attackerWeapon : null);
                attackerState.StartSwing(attackerKind, 0.30f, _comboClock);
            }

            if (CombatPacketViews.ToStrikeImpact(pkt.AttackerNetworkId, pkt.DefenderNetworkId, _localNetworkId, worldPos, pkt.Damage, defenderMax, pkt.IsCritical, pkt.IsKilled) is StrikeImpactEvent strike)
            {
                _strikeImpactEvents.Add(strike);
            }

            if (pkt.StatusEffectId > 0 &&
                !pkt.IsKilled &&
                _statusEffectDefinitions.TryGet(pkt.StatusEffectId, out StatusEffectDefinition stunDef) &&
                stunDef.Stun)
            {
                _vfxEvents.Add(new WorldVfxEvent(
                    VfxClipId.StunnedStars,
                    worldPos + new Vector2(0f, -22f),
                    0f,
                    0.95f,
                    DurationOverrideSeconds: MathF.Max(0.45f, stunDef.DurationSeconds)));
            }

            bool isHeal = pkt.Damage < 0f;
            float mag = MathF.Abs(pkt.Damage);
            _combatEvents.Add(new CombatFeedbackEvent(
                worldPos,
                mag,
                pkt.IsCritical,
                isHeal,
                pkt.Damage == 0f && !pkt.IsKilled ? GameText.Get("character.miss") : null, // 0-damage non-kill = dodge (ADR-021)
                pkt.StatusEffectId,
                pkt.DefenderNetworkId == _localNetworkId,
                pkt.StatusEffectLevel));
        }

        if (pkt.IsKilled && pkt.AttackerNetworkId == _localNetworkId && _bounties.CurrentView.HasActiveContract)
        {
            _ = _bounties.TryQuery();
        }
    }

    /// <summary>Replaces the local status effect list (ADR-029 D9); sent by the server only when it changes.</summary>
    private void OnStatusEffectSync(StatusEffectSync pkt)
    {
        LocalStatusEffect[] effects = CombatPacketViews.ToLocalStatusEffects(pkt);
        lock (_world.Gate)
        {
            bool unsaddled = this.HasUnsaddled(effects);
            if (unsaddled != this.IsLocalUnsaddled())
            {
                _reconciler.SetUnsaddled(unsaddled); // ADR-105 D4: replay the unacknowledged ticks at the new speed
            }

            _localStatusEffects = effects;
        }
    }

    private void OnInventorySlotChanged(InventorySlotChanged pkt)
    {
        lock (_world.Gate)
        {
            Vector2 localPos = _world.Simulation is not null && _world.Simulation.Entities.IsAlive(_localPlayer)
                ? _world.Simulation.GetInterpolatedPosition(_localPlayer) + _visualOffset
                : Vector2.Zero;
            InventorySlotApplier.Apply(pkt, _inventory, _inventoryLoaded, _items, localPos, _combatEvents, _hudNotifications);
            this.PublishInventorySlotsLocked();
        }
    }

    // ADR-035: an item about to break, or broken and destroyed. The slot itself arrives in InventorySlotChanged.
    private void OnItemDurabilityAlert(ItemDurabilityAlert pkt)
    {
        lock (_world.Gate)
        {
            Vector2 localPos = _world.Simulation is not null && _world.Simulation.Entities.IsAlive(_localPlayer)
                ? _world.Simulation.GetInterpolatedPosition(_localPlayer) + _visualOffset
                : Vector2.Zero;
            DurabilityAlertFeedback.Apply(
                pkt.Kind,
                pkt.ItemId,
                pkt.UpgradeLevel,
                _items.GetDisplayName(pkt.ItemId),
                localPos,
                _hudNotifications,
                _combatEvents,
                _itemBreakEvents);
        }
    }

    private void OnMapPropChanged(MapPropChanged pkt)
    {
        // Copy out of the (possibly pooled) packet; the mutation runs later on the main thread (audit TS-2).
        int tileX = pkt.TileX;
        int tileY = pkt.TileY;
        float durability = pkt.Durability;
        bool isDestroyed = pkt.IsDestroyed;
        TreeGrowthStage stage = pkt.GrowthStage <= (byte)TreeGrowthStage.Young ? (TreeGrowthStage)pkt.GrowthStage : TreeGrowthStage.Mature;
        this.PostWorldMutation(WorldInboxEvent.ForPropChanged(tileX, tileY, durability, isDestroyed, stage));
    }

    void IWorldInboxSink.ApplyMapPropChanged(int tileX, int tileY, float durability, bool isDestroyed, TreeGrowthStage stage)
    {
        lock (_world.Gate)
        {
            if (_world.ChunkWorld is null)
            {
                return;
            }

            if (!_world.ChunkWorld.TryGetPropAt(tileX, tileY, out _))
            {
                // A prop the client does not have yet: a tree a player just planted (ADR-040). Its chunk delta carries it.
                _ = this.SyncChunkDeltaAsync(Chunk2D.ToChunkCoord(tileX), Chunk2D.ToChunkCoord(tileY));
                return;
            }

            _mapMutations.ApplyPropChanged(_world.ChunkWorld, tileX, tileY, durability, isDestroyed, stage, _inventory, _selectedSlot, _items);
        }
    }

    private void OnMapStructureChanged(MapStructureChanged pkt)
    {
        // Copy out of the (possibly pooled) packet; the mutation runs later on the main thread (audit TS-2).
        int tileX = pkt.TileX;
        int tileY = pkt.TileY;
        byte structureType = pkt.StructureType;
        byte doorState = pkt.DoorState;
        bool isDamaged = pkt.IsDamaged;
        this.PostWorldMutation(WorldInboxEvent.ForStructureChanged(tileX, tileY, structureType, doorState, isDamaged));
    }

    void IWorldInboxSink.ApplyMapStructureChanged(int tileX, int tileY, byte structureType, byte doorState, bool isDamaged)
    {
        lock (_world.Gate)
        {
            if (_world.ChunkWorld is null)
            {
                return;
            }

            _mapMutations.ApplyStructureChanged(_world.ChunkWorld, tileX, tileY, structureType, doorState, isDamaged);
        }
    }

    /// <summary>Gets whether ground loot <paramref name="s"/> is still reserved for another player (ADR-019); the server decides.</summary>
    private bool IsLootLockedForLocalPlayer(RemoteEntityState s) =>
        s.LootOwnerNetworkId != 0UL && s.LootOwnerNetworkId != _localNetworkId && s.LootProtectionRemaining > 0f;
}
