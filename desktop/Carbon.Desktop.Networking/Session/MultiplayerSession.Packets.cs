// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Nalix.Abstractions.Networking.Datagrams;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Networking.Protocols;
using Nalix.Codec.DataFrames;
using Nalix.Codec.Pooling;
using Nalix.SDK.Options;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;
using Carbon.Combat.Statuses.Config;
using Carbon.Contracts.Common;
using Carbon.Contracts.Config.S2C;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Entities.S2C;
using Carbon.Contracts.Identity;
using Carbon.Contracts.Identity.C2S;
using Carbon.Contracts.Identity.S2C;
using Carbon.Contracts.Items.S2C;
using Carbon.Contracts.Social.S2C;
using Carbon.Contracts.Maps.C2S;
using Carbon.Contracts.Maps.S2C;
using Carbon.Desktop.Abstractions.Events;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.StatusEffects;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Networking.Player;
using Carbon.Desktop.Networking.Replication;
using Carbon.Desktop.Networking.World;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Enchanting;
using Carbon.Items.Definitions;
using Carbon.Items.Progression;
using Carbon.Maps.Data;
using Carbon.Maps.Networking;
using Carbon.Maps.Props;
using Carbon.Maps.Streaming;
using Carbon.Prediction.Remote;
using Carbon.Simulation.World;

namespace Carbon.Desktop.Networking.Session;

public sealed partial class MultiplayerSession
{
    private async Task<TcpSession> EnsureTcpConnectedAsync(string host, ushort tcpPort, CancellationToken ct)
    {
        await _connectGate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (_tcpSession is { IsConnected: true } existing &&
                existing.State.EncryptionEnabled &&
                string.Equals(_connectedHost, host, StringComparison.OrdinalIgnoreCase) &&
                _connectedPort == tcpPort)
            {
                _sessionCts ??= new CancellationTokenSource();
                return existing;
            }

            await this.TearDownTransportsAsync().ConfigureAwait(false);
            this.ClearWorldState();
            _isAuthenticated = false;

            return await this.OpenFreshTcpTransportLockedAsync(host, tcpPort, ct).ConfigureAwait(false);
        }
        finally
        {
            _ = _connectGate.Release();
        }
    }

    private async Task<TcpSession> OpenFreshTcpTransportLockedAsync(
        string host,
        ushort tcpPort,
        CancellationToken ct,
        bool allowResume = false)
    {
        await this.TearDownTransportsAsync(clearResumeState: !allowResume).ConfigureAwait(false);

        SessionState? sharedState = allowResume && _resumeState is { } savedState && HasResumeState(savedState)
            ? CloneResumeState(savedState)
            : null;
        if (!allowResume)
        {
            _resumeState = null;
        }

        bool hasPinnedKey = !string.IsNullOrWhiteSpace(_options.ServerPublicKeyHex);
        TcpSession tcp = new(
            new TransportOptions
            {
                Address = host,
                Port = tcpPort,
                ServerPublicKey = _options.ServerPublicKeyHex ?? string.Empty,
                AllowTofu = !hasPinnedKey,
                PersistTofuKey = false,
                EncryptRequestsByDefault = true,
                KeepAliveIntervalMillis = 15_000,
                KeepAliveTimeoutMillis = 5_000,
                KeepAliveMissThreshold = 3,
                ResumeEnabled = true,
                ResumeTimeoutMillis = 3_000,
                ResumeFallbackToHandshake = true,
                TimeSyncEnabled = true,
            },
            sharedState);

        _config.ResetForNewConnection();
        CompositeSubscription tcpSubs = new();
        _tcpSubscriptions = tcpSubs;
        tcpSubs.Add(tcp.On<ConfigManifest>(_config.OnConfigManifest));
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
        tcpSubs.Add(tcp.On<PlayerTradeInvite>(_playerTrade.OnInvite));
        tcpSubs.Add(tcp.On<PlayerTradeStatus>(_playerTrade.OnStatus));
        tcpSubs.Add(tcp.On<ChatMessage>(_chat.OnChatMessage));
        tcpSubs.Add(tcp.On<SystemNotice>(_chat.OnSystemNotice));
        tcpSubs.Add(tcp.On<ChatSettings>(_chat.OnChatSettings));
        tcpSubs.Add(tcp.On<FriendList>(_social.OnFriendList));
        tcpSubs.Add(tcp.On<FriendPresence>(_social.OnFriendPresence));
        tcpSubs.Add(tcp.On<GuildInfo>(_social.OnGuildInfo));
        tcpSubs.Add(tcp.On<GuildTagSync>(_social.OnGuildTagSync));
        tcpSubs.Add(tcp.On<PlayerDeath>(_death.OnPlayerDeath));
        tcpSubs.Add(tcp.On<PlayerOxygenSync>(_water.OnPlayerOxygenSync));
        tcpSubs.Add(tcp.On<EnhancementAnnouncement>(this.OnEnhancementAnnouncement));
        tcpSubs.Add(tcp.On<SkillCastBroadcast>(this.OnSkillCastBroadcast));
        tcpSubs.Add(tcp.On<EntityAttackPhase>(this.OnEntityAttackPhase));
        tcpSubs.Add(tcp.On<MapPropChanged>(this.OnMapPropChanged));
        tcpSubs.Add(tcp.On<MapStructureChanged>(this.OnMapStructureChanged));
        tcpSubs.Add(tcp.On<MapConstructionChanged>(this.OnMapConstructionChanged));
        tcpSubs.Add(tcp.On<WorldZoneTransfer>(this.OnWorldZoneTransfer));

        _tcpSession = tcp;
        _ = await tcp.ConnectWithResumeAsync(host, tcpPort, ct).ConfigureAwait(false);
        if (HasResumeState(tcp.State))
        {
            _resumeState = CloneResumeState(tcp.State);
        }

        try
        {
            _ = await tcp.SyncTimeAsync(timeoutMs: 2_000, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException and not OperationCanceledException)
        {
            // Best-effort clock sync; session continues even if TimeSync is unavailable or times out.
        }

        _connectedHost = host;
        _connectedPort = tcpPort;
        _sessionCts = new CancellationTokenSource();
        return tcp;
    }

    private static bool HasResumeState(SessionState state) => state.SessionToken != 0 && !state.Secret.IsZero;

    private static SessionState CloneResumeState(SessionState source) => new()
    {
        SessionToken = source.SessionToken,
        Secret = source.Secret,
    };

    private async Task TryOpenAuthenticatedUdpAsync(TcpSession tcp, CancellationToken ct)
    {
        await _udpGate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            await this.TearDownUdpLockedAsync().ConfigureAwait(false);
            if (ct.IsCancellationRequested || !tcp.IsConnected || !tcp.State.EncryptionEnabled)
            {
                return;
            }

            DatagramSession udp = new(tcp);
            try
            {
                CompositeSubscription udpSubs = new();
                _udpSubscriptions = udpSubs;
                udpSubs.Add(udp.On<EntityDeltaBatch>(this.OnEntityDeltaBatch));
                udpSubs.Add(udp.On<CombatHit>(this.OnCombatHit));
                udpSubs.Add(udp.On<EntitySpawn>(this.OnEntitySpawn));
                udpSubs.Add(udp.On<EntityDespawn>(this.OnEntityDespawn));
                udpSubs.Add(udp.On<EntityEquipmentChanged>(this.OnEntityEquipmentChanged));
                udpSubs.Add(udp.On<SkillCastBroadcast>(this.OnSkillCastBroadcast));
                udpSubs.Add(udp.On<EntityAttackPhase>(this.OnEntityAttackPhase));

                using CancellationTokenSource timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                timeoutCts.CancelAfter(3000);
                await udp.ConnectAsync(_connectedHost, null, timeoutCts.Token).ConfigureAwait(false);
                _udpSession = udp;
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                await this.TearDownUdpLockedAsync().ConfigureAwait(false);
                await udp.DisposeAsync().ConfigureAwait(false);
                throw;
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                await this.TearDownUdpLockedAsync().ConfigureAwait(false);
                await udp.DisposeAsync().ConfigureAwait(false);
            }
        }
        finally
        {
            _ = _udpGate.Release();
        }
    }

    private void MonitorConnectionHealth(float frameDt)
    {
        if (!this.IsReady)
        {
            return;
        }

        if (_tcpSession is { IsConnected: true } tcp && this.IsAuthenticated)
        {
            _wasTcpConnectedLastFrame = true;
            _tcpReconnectAttempt = 0;
            _tcpReconnectTimer = 0f;

            if (this.IsUdpActive)
            {
                _udpReconnectAttempt = 0;
                _udpReconnectTimer = 0f;
                return;
            }

            if (Volatile.Read(ref _udpReconnectInFlight) != 0)
            {
                return;
            }

            _udpReconnectTimer -= frameDt;
            if (_udpReconnectTimer > 0f)
            {
                return;
            }

            int udpAttempt = _udpReconnectAttempt;
            float nextUdpBackoff = udpAttempt switch
            {
                0 => 1.5f,
                1 => 3.0f,
                2 => 6.0f,
                _ => 8.0f,
            };
            _udpReconnectAttempt = Math.Min(udpAttempt + 1, 8);
            _udpReconnectTimer = nextUdpBackoff;

            if (Interlocked.CompareExchange(ref _udpReconnectInFlight, 1, 0) == 0)
            {
                _ = this.ReconnectUdpBackgroundAsync(tcp);
            }

            return;
        }

        if (!_autoReconnectEnabled || _activeCharacterId == Guid.Empty)
        {
            return;
        }

        if (_wasTcpConnectedLastFrame)
        {
            _wasTcpConnectedLastFrame = false;
            lock (_worldGate)
            {
                _remoteEntities.Clear();
                _cachedRemoteViews = [];
                _remoteViewsDirty = true;
                _lockedTargetNetworkId = 0UL;
                _hudNotifications.Add(GameText.Get("net.connection_lost"));
            }

            _tcpReconnectAttempt = 0;
            _tcpReconnectTimer = 1.0f;
        }

        if (Volatile.Read(ref _tcpReconnectInFlight) != 0)
        {
            return;
        }

        _tcpReconnectTimer -= frameDt;
        if (_tcpReconnectTimer > 0f)
        {
            return;
        }

        int attempt = _tcpReconnectAttempt;
        float nextBackoff = attempt switch
        {
            0 => 1.5f,
            1 => 3.0f,
            2 => 5.0f,
            _ => 8.0f,
        };
        _tcpReconnectAttempt = Math.Min(attempt + 1, 8);
        _tcpReconnectTimer = nextBackoff;

        if (Interlocked.CompareExchange(ref _tcpReconnectInFlight, 1, 0) == 0)
        {
            _ = this.ReconnectFullSessionBackgroundAsync();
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

            await _connectGate.WaitAsync(_disposeCts.Token).ConfigureAwait(false);
            try
            {
                if (Volatile.Read(ref _disposedFlag) != 0 ||
                    !_autoReconnectEnabled ||
                    !this.IsReady ||
                    _activeCharacterId == Guid.Empty ||
                    string.IsNullOrWhiteSpace(_reconnectHost) ||
                    _reconnectPort == 0 ||
                    ((string.IsNullOrEmpty(_lastUsername) || string.IsNullOrEmpty(_lastPassword)) && _lastToken.IsZero))
                {
                    return;
                }

                if (_tcpSession is { IsConnected: true } && this.IsAuthenticated)
                {
                    return;
                }

                bool enteredWorld = false;
                try
                {
                    using CancellationTokenSource opCts = new(TimeSpan.FromSeconds(6));
                    TcpSession tcp = await this.OpenFreshTcpTransportLockedAsync(_reconnectHost, _reconnectPort, opCts.Token, allowResume: true).ConfigureAwait(false);
                    RequestOptions reqOpts = RequestOptions.Default.WithTimeout(5000).WithEncrypt(tcp.State.EncryptionEnabled);

                    // A remembered sign-in reconnects with its token; a typed one with the password kept in memory.
                    using AuthResult authRes = string.IsNullOrEmpty(_lastPassword)
                        ? await RequestTokenSignInAsync(tcp, reqOpts, _lastToken, opCts.Token).ConfigureAwait(false)
                        : await RequestPasswordSignInAsync(tcp, reqOpts, _lastUsername, _lastPassword, opCts.Token).ConfigureAwait(false);

                    if (authRes.Status is AuthStatus.InvalidCredentials or AuthStatus.Locked or AuthStatus.ProtocolMismatch)
                    {
                        _autoReconnectEnabled = false;
                        lock (_worldGate)
                        {
                            _hudNotifications.Add(GameText.Get("net.reconnect_auth_rejected"));
                        }

                        return;
                    }

                    if (authRes.Status != AuthStatus.Ok)
                    {
                        return;
                    }

                    using PacketScope<CharacterSelect> selectLease = PacketFactory<CharacterSelect>.Acquire();
                    selectLease.Value.CharacterId = _activeCharacterId;

                    using CharacterEnterWorld enter = await tcp.RequestAsync<CharacterEnterWorld>(
                        selectLease.Value,
                        reqOpts,
                        predicate: null,
                        opCts.Token).ConfigureAwait(false);

                    if (enter.Status != OpStatus.Ok)
                    {
                        return;
                    }

                    _isAuthenticated = true;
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
                    _udpReconnectAttempt = 0;
                    _udpReconnectTimer = 1.5f;
                }
                finally
                {
                    if (!enteredWorld)
                    {
                        _isAuthenticated = false;
                        await this.TearDownTransportsAsync(clearResumeState: false).ConfigureAwait(false);
                    }
                }
            }
            finally
            {
                _ = _connectGate.Release();
            }

            if (restoredTcp is not null)
            {
                CancellationToken sessionToken = _sessionCts?.Token ?? CancellationToken.None;
                await this.TryOpenAuthenticatedUdpAsync(restoredTcp, sessionToken).ConfigureAwait(false);
                _tcpReconnectAttempt = 0;
                _tcpReconnectTimer = 0f;
                _wasTcpConnectedLastFrame = true;
                lock (_worldGate)
                {
                    _hudNotifications.Add(GameText.Get("net.reconnected"));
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
        finally
        {
            _ = Interlocked.Exchange(ref _tcpReconnectInFlight, 0);
        }
    }

    private void ApplyLocalCharacterEntryLocked(CharacterEnterWorld enter, bool resetNeedsAndWallet)
    {
        _remoteEntities.Clear();
        _chunkRequests.Reset();
        _dirtyChunks.Clear();
        _reconciler.Clear();
        _clientTick = 0U;
        _latestServerTime = enter.TickRate > 0 ? enter.ServerTick / (double)enter.TickRate : 0.0;
        _hasServerReconcile = false;
        _visualOffset = Vector2.Zero;
        _selectedSlot = enter.SelectedHotbarSlot < 9 ? enter.SelectedHotbarSlot : (byte)0;
        this.ResetStaminaPrediction(enter.CurrentStamina);
        Carbon.Items.Progression.ProgressionConfig? progression = _progression.Current;
        _local.ApplyEnterWorld(
            enter,
            (level, prog) => (
                progression?.GetUnspentStatPoints(level, prog) ?? 0,
                CharacterProgressionPolicy.GetUnspentSkillPoints(level, prog)),
            resetNeedsAndWallet);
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
    public bool CanUpgradeSkill(SkillDefinition skill, byte currentRank, out int cost) =>
        CharacterProgressionPolicy.CanUpgradeSkill(skill, currentRank, this.LocalPlayerLevel, this.LocalUnspentSkillPoints, out cost);

    private void ApplyReconnectedWorldState(CharacterEnterWorld enter)
    {
        lock (_worldGate)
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

    private void RebuildWorldForRejoin(Vector2 rejoinPos, ulong worldSeed, float frequency)
    {
        lock (_worldGate)
        {
            if (_chunkWorld is not null &&
                _simulation is not null &&
                _simulation.Entities.IsAlive(_localPlayer) &&
                _worldSeed == worldSeed)
            {
                _simulation.BindNetworkIdentity(_localPlayer, _localNetworkId);
                _simulation.Entities.GetTransform(_localPlayer).Position = rejoinPos;
                _simulation.EnqueueCommand(SimulationCommand.Teleport(_localPlayer, rejoinPos));
                _chunkWorld.UpdateAroundPosition(rejoinPos, chunkRadius: 4, evictionRadius: 8);
            }
            else
            {
                this.InitializeZoneWorldLocked(_worldId, _worldKind, _generatorKind, worldSeed, frequency, rejoinPos);
            }
        }
    }

    private void OnWorldZoneTransfer(WorldZoneTransfer transfer)
    {
        Vector2 pos = new(transfer.PositionX, transfer.PositionY);
        this.PostWorldMutation(WorldInboxEvent.ForZoneTransfer(
            transfer.PlayerNetworkId,
            transfer.WorldId,
            transfer.WorldKind,
            transfer.GeneratorKind,
            transfer.WorldSeed,
            transfer.Frequency,
            pos));
    }

    private void ApplyZoneTransfer(in WorldInboxEvent evt)
    {
        lock (_worldGate)
        {
            _localNetworkId = evt.PlayerNetworkId;
            _remoteEntities.Clear();
            _pendingServerReconcile = Vector2.Zero;
            _pendingServerVelocity = Vector2.Zero;
            this.InitializeZoneWorldLocked(
                evt.WorldId ?? "skyhaven",
                evt.WorldKind,
                evt.GeneratorKind ?? "skyhaven",
                evt.WorldSeed,
                evt.Frequency,
                evt.RejoinPosition);
        }

        this.RequestMissingChunkDeltasAround(evt.RejoinPosition);
    }

    private async Task HandleTcpFaultAsync(TcpSession faultedTcp)
    {
        try
        {
            if (Volatile.Read(ref _disposedFlag) != 0)
            {
                return;
            }

            await _connectGate.WaitAsync(_disposeCts.Token).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException)
        {
            return;
        }

        try
        {
            if (Volatile.Read(ref _disposedFlag) == 0 && ReferenceEquals(_tcpSession, faultedTcp))
            {
                _isAuthenticated = false;
                await this.TearDownTransportsAsync(clearResumeState: false).ConfigureAwait(false);
            }
        }
        finally
        {
            _ = _connectGate.Release();
        }
    }

    private async Task ReconnectUdpBackgroundAsync(TcpSession tcp)
    {
        try
        {
            if (Volatile.Read(ref _disposedFlag) != 0)
            {
                return;
            }

            CancellationToken sessionToken = _sessionCts?.Token ?? CancellationToken.None;
            if (sessionToken.IsCancellationRequested || !this.IsReady || !this.IsAuthenticated || !tcp.IsConnected)
            {
                return;
            }

            await this.TryOpenAuthenticatedUdpAsync(tcp, sessionToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException)
        {
            // Session torn down or disposed during UDP reconnect.
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Next interval on MonitorUdpHealth will retry with backoff.
        }
        finally
        {
            _ = Interlocked.Exchange(ref _udpReconnectInFlight, 0);
        }
    }

    private async Task HandleUdpFaultAsync(DatagramSession faultedUdp)
    {
        try
        {
            if (Volatile.Read(ref _disposedFlag) != 0)
            {
                return;
            }

            await _udpGate.WaitAsync(_disposeCts.Token).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException)
        {
            return;
        }

        try
        {
            if (Volatile.Read(ref _disposedFlag) == 0 && ReferenceEquals(_udpSession, faultedUdp))
            {
                await this.TearDownUdpLockedAsync().ConfigureAwait(false);
                if (_udpReconnectTimer <= 0f)
                {
                    _udpReconnectTimer = 1.5f;
                }
            }
        }
        finally
        {
            _ = _udpGate.Release();
        }
    }

    private void CancelSessionOperations()
    {
        CancellationTokenSource? cts = Interlocked.Exchange(ref _sessionCts, null);
        if (cts is not null)
        {
            try
            {
                cts.Cancel();
            }
            catch (ObjectDisposedException)
            {
                // Already disposed.
            }

            cts.Dispose();
        }
    }

    private async Task TearDownTransportsAsync(bool clearResumeState = true)
    {
        this.CancelSessionOperations();
        await this.TearDownUdpAsync().ConfigureAwait(false);
        _udpReconnectAttempt = 0;
        _udpReconnectTimer = 0f;

        _tcpSubscriptions?.Dispose();
        _tcpSubscriptions = null;

        if (clearResumeState)
        {
            _resumeState = null;
        }
        else if (_tcpSession is { } existingTcp && HasResumeState(existingTcp.State))
        {
            _resumeState = CloneResumeState(existingTcp.State);
        }

        if (_tcpSession is not null)
        {
            try
            {
                if (_tcpSession.IsConnected)
                {
                    await _tcpSession.DisconnectGracefullyAsync(ProtocolReason.NONE).ConfigureAwait(false);
                }
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                // Best-effort graceful disconnect.
            }

            await _tcpSession.DisposeAsync().ConfigureAwait(false);
            _tcpSession = null;
        }

        _connectedHost = string.Empty;
        _connectedPort = 0;
    }

    private async Task TearDownUdpAsync()
    {
        await _udpGate.WaitAsync().ConfigureAwait(false);
        try
        {
            await this.TearDownUdpLockedAsync().ConfigureAwait(false);
        }
        finally
        {
            _ = _udpGate.Release();
        }
    }

    private async Task TearDownUdpLockedAsync()
    {
        _udpSubscriptions?.Dispose();
        _udpSubscriptions = null;

        if (_udpSession is not null)
        {
            try
            {
                if (_udpSession.IsConnected)
                {
                    await _udpSession.DisconnectAsync().ConfigureAwait(false);
                }
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                // Best-effort datagram teardown.
            }

            await _udpSession.DisposeAsync().ConfigureAwait(false);
            _udpSession = null;
        }
    }

    private async ValueTask SendGameplayPacketAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TPacket>(
        TPacket packet,
        DeliveryMethod deliveryMethod,
        byte channel)
        where TPacket : PacketBase<TPacket>, IPacketStaticOpcode, new()
    {
        DatagramSession? udp = _udpSession;
        if (udp is { IsConnected: true })
        {
            try
            {
                await udp.SendAsync(packet, deliveryMethod, channel, CancellationToken.None).ConfigureAwait(false);
                return;
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                _ = this.HandleUdpFaultAsync(udp);
            }
        }

        await this.SendTcpPacketAsync(packet).ConfigureAwait(false);
    }

    private async ValueTask SendTcpPacketAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TPacket>(TPacket packet)
        where TPacket : PacketBase<TPacket>, IPacketStaticOpcode, new()
    {
        TcpSession? tcp = _tcpSession;
        if (tcp is null || !tcp.IsConnected)
        {
            return;
        }

        try
        {
            await tcp.SendAsync(packet, tcp.State.EncryptionEnabled, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _ = this.HandleTcpFaultAsync(tcp);
        }
    }

    private void RequestMissingChunkDeltasAround(Vector2 pos)
    {
        if (_tcpSession is not { IsConnected: true } || _chunkWorld is null)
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
        bool gateAcquired = false;
        try
        {
            await _chunkSyncGate.WaitAsync(_disposeCts.Token).ConfigureAwait(false);
            gateAcquired = true;

            TcpSession? tcp = _tcpSession;
            if (tcp is null || !tcp.IsConnected)
            {
                _chunkRequests.Completed(key, ChunkRequestOutcome.Failed, NowSeconds());
                return;
            }

            bool receivedDelta = false;
            RequestOptions reqOpts = RequestOptions.Default.WithTimeout(5000).WithEncrypt(tcp.State.EncryptionEnabled);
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

                ChunkDelta domainDelta = ChunkDeltaPacketMapper.FromPacket(packet);
                receivedDelta = true;

                // Imported on the main thread so the renderer never reads a chunk mid-import (audit TS-2).
                this.PostWorldMutation(WorldInboxEvent.ForChunkDelta(cx, cy, domainDelta));
            }

            _chunkRequests.Completed(key, receivedDelta ? ChunkRequestOutcome.Delta : ChunkRequestOutcome.NoDelta, NowSeconds());
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _chunkRequests.Completed(key, ChunkRequestOutcome.Failed, NowSeconds());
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
            lock (_worldGate)
            {
                _local.ApplyLocalSpawn(pkt);
            }

            return;
        }

        RemoteEntityState state = RemoteEntityState.FromSpawn(
            pkt,
            _entityNames.Resolve(pkt.Kind, pkt.ArchetypeId, pkt.LootCurrency, pkt.Kind == EntityKind.Npc ? WorldActorCatalog.GetNpcSpec(pkt.ArchetypeId).Name : null));

        lock (_worldGate)
        {
            _ = state.Interpolation.PushSnapshot(new TransformSnapshot(
                _latestServerTime,
                state.Position,
                state.Velocity));
            // Only the first spawn starts the fade-in; a re-sent spawn for an entity already in view keeps its age.
            if (_remoteEntities.TryGetValue(pkt.NetworkId, out RemoteEntityState? existing))
            {
                state.SpawnAgeSeconds = existing.SpawnAgeSeconds;
            }

            _remoteEntities[pkt.NetworkId] = state;
            _remoteViewsDirty = true;
        }
    }

    /// <summary>
    /// A monster that despawns at or below 2% of its max health counts as killed. Health 0 is the normal kill;
    /// the 2% threshold covers the case where the final health update is ordered after the despawn and the
    /// client only saw a near-zero value. A monster that merely left the Area of Interest keeps its health and vanishes at once.
    /// </summary>
    private static bool IsKilledMonster(RemoteEntityState s) =>
        s.Kind == EntityKind.Monster && s.MaxHealth > 0f && s.CurrentHealth <= s.MaxHealth * 0.02f;

    internal void OnEntityDespawn(EntityDespawn pkt)
    {
        lock (_worldGate)
        {
            if (_remoteEntities.TryRemove(pkt.NetworkId, out RemoteEntityState? removed) && IsKilledMonster(removed))
            {
                double renderTime = Math.Max(0.0, _latestServerTime - InterpolationDelaySeconds);
                _dyingMonsters.Add(this.BuildRemoteView(removed, GameText.Current, renderTime));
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
        lock (_worldGate)
        {
            if (pkt.NetworkId == _localNetworkId)
            {
                _local.Level = Math.Max((ushort)1, pkt.Level);
                if (pkt.MaxHealth > 0f)
                {
                    _local.MaxHealth = MathF.Max(1f, pkt.MaxHealth);
                }

                return;
            }

            if (_remoteEntities.TryGetValue(pkt.NetworkId, out RemoteEntityState? state))
            {
                state.ApplyEquipment(pkt);

                _remoteViewsDirty = true;
            }
        }
    }

    private void OnEnhancementAnnouncement(EnhancementAnnouncement pkt)
    {
        lock (_worldGate)
        {
            string item = _items.GetDisplayName(pkt.ItemId);
            string who = string.IsNullOrWhiteSpace(pkt.PlayerName) ? GameText.Get("forge.announce.someone") : pkt.PlayerName;
            if (pkt.Outcome is EnhancementOutcome.Success or EnhancementOutcome.Destroyed)
            {
                _hudNotifications.Add(GameText.Format(
                    pkt.Outcome == EnhancementOutcome.Success ? "forge.announce.success" : "forge.announce.destroyed",
                    new TextArg("player", who),
                    new TextArg("item", item),
                    new TextArg("level", pkt.Level)));
            }
        }
    }

    private void OnWalletSync(WalletSync pkt)
    {
        lock (_worldGate)
        {
            // Pushes can be reordered; only apply a newer server sequence (ADR-012).
            _ = _local.ApplyWalletSync(pkt);
        }
    }

    private void OnPlayerStatsSync(PlayerStatsSync pkt)
    {
        lock (_worldGate)
        {
            uint xpGain = _local.ApplyStatsSync(pkt);
            _stamina.SyncCurrent(pkt.CurrentStamina);

            Vector2 localPos = _simulation is not null && _simulation.Entities.IsAlive(_localPlayer)
                ? _simulation.GetInterpolatedPosition(_localPlayer) + _visualOffset
                : Vector2.Zero;

            if (xpGain > 0U && _inventoryLoaded)
            {
                _combatEvents.Add(new CombatFeedbackEvent(
                    localPos + new Vector2(0f, -24f),
                    xpGain,
                    IsCritical: false,
                    IsHeal: true,
                    Label: GameText.Format("hud.xp_gain", new TextArg("amount", xpGain))));
            }

            if (pkt.LeveledUp)
            {
                string msg = GameText.Format("hud.level_up", new TextArg("level", _local.Level));
                _combatEvents.Add(new CombatFeedbackEvent(
                    localPos + new Vector2(0f, -34f),
                    _local.Level,
                    IsCritical: true,
                    IsHeal: true,
                    Label: msg));
                _hudNotifications.Add(msg);
            }
        }
    }

    private void OnSkillCastBroadcast(SkillCastBroadcast pkt)
    {
        lock (_worldGate)
        {
            if (pkt.CasterNetworkId != _localNetworkId &&
                _remoteEntities.TryGetValue(pkt.CasterNetworkId, out RemoteEntityState? caster))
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
                else if (SkillCatalog.Skills.TryGet(pkt.AbilitySlot, out SkillDefinition? skillDef))
                {
                    caster.ActiveActionKind = MapSkillAnimKind(skillDef.AnimArchetype);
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
        lock (_worldGate)
        {
            if (!_remoteEntities.TryGetValue(pkt.NetworkId, out RemoteEntityState? attacker))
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
        lock (_worldGate)
        {
            _latestServerTime = Math.Max(_latestServerTime, snapshotTime);
            _pendingServerAckTick = pkt.LastProcessedClientTick;
            _pendingServerReconcile = new Vector2(pkt.SelfPositionX, pkt.SelfPositionY);
            _pendingServerVelocity = Vector2.Zero;
            _hasServerReconcile = true;

            ReadOnlySpan<ulong> networkIds = pkt.NetworkIds.Span;
            ReadOnlySpan<float> healths = pkt.CurrentHealths.Span;
            int count = networkIds.Length;
            for (int i = 0; i < count; i++)
            {
                ulong netId = networkIds[i];
                if (netId == _localNetworkId)
                {
                    if (i < healths.Length)
                    {
                        _local.Health = healths[i];
                    }

                    continue;
                }

                if (_remoteEntities.TryGetValue(netId, out RemoteEntityState? state))
                {
                    state.ApplyDelta(pkt, i, snapshotTime);
                }
            }

            _remoteViewsDirty = true;
        }
    }

    /// <summary>Seconds the red hit vignette fades over (visual only) after the local player is hit.</summary>
    private const float HitVignetteFadeSeconds = 0.45f;

    /// <summary>
    /// Gets whether the session flashes a hit's defender as soon as the hit arrives. The local player's own hits are left
    /// to the impact presentation, which flashes the target when the swing makes contact (docs/art/combat-animation.md §3.1).
    /// </summary>
    internal static bool FlashesDefenderOnArrival(ulong attackerNetworkId, ulong localNetworkId) => attackerNetworkId != localNetworkId;

    /// <summary>Gets the impact-presentation event for a <c>CombatHit</c>, or <see langword="null"/> when it dealt no damage (a dodge or a heal).</summary>
    internal static StrikeImpactEvent? ToStrikeImpact(
        ulong attackerNetworkId,
        ulong defenderNetworkId,
        ulong localNetworkId,
        Vector2 worldPosition,
        float damage,
        float defenderMaxHealth,
        bool isCritical,
        bool isKilled) =>
        damage > 0f
            ? new StrikeImpactEvent(
                attackerNetworkId,
                defenderNetworkId,
                worldPosition,
                damage,
                defenderMaxHealth,
                isCritical,
                isKilled,
                attackerNetworkId == localNetworkId,
                defenderNetworkId == localNetworkId)
            : null;

    private void OnCombatHit(CombatHit pkt)
    {
        lock (_worldGate)
        {
            _remoteViewsDirty = true;
            Vector2 worldPos = _simulation is not null && _simulation.Entities.IsAlive(_localPlayer)
                ? _simulation.GetInterpolatedPosition(_localPlayer) + _visualOffset
                : Vector2.Zero;

            if (pkt.DefenderNetworkId == _localNetworkId)
            {
                _local.Health = pkt.RemainingHealth;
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
            else if (_remoteEntities.TryGetValue(pkt.DefenderNetworkId, out RemoteEntityState? defenderState))
            {
                defenderState.CurrentHealth = pkt.RemainingHealth;
                worldPos = defenderState.Position;
                if (pkt.Damage > 0f && FlashesDefenderOnArrival(pkt.AttackerNetworkId, _localNetworkId))
                {
                    defenderState.HitFlashTimer = 0.16f;
                }

                if (pkt.IsKilled && pkt.DefenderNetworkId == _lockedTargetNetworkId)
                {
                    _lockedTargetNetworkId = 0UL;
                }
            }

            if (pkt.AttackerNetworkId != _localNetworkId &&
                _remoteEntities.TryGetValue(pkt.AttackerNetworkId, out RemoteEntityState? attackerState))
            {
                Vector2 aimDelta = worldPos - attackerState.Position;
                if (aimDelta.LengthSquared() > 1e-4f)
                {
                    attackerState.FacingDir = Vector2.Normalize(aimDelta);
                }

                ActionAnimationKind attackerKind = attackerState.Kind == EntityKind.Monster
                    ? ActionAnimationKind.MonsterStrike
                    : ResolveActionKind(_items.Rules.Items.TryGet(attackerState.EquippedWeaponId, out ItemArchetype? attackerWeapon) ? attackerWeapon : null);
                attackerState.StartSwing(attackerKind, 0.30f, _comboClock);
            }

            float defenderMax = pkt.DefenderNetworkId == _localNetworkId
                ? _local.MaxHealth
                : _remoteEntities.TryGetValue(pkt.DefenderNetworkId, out RemoteEntityState? hitState) ? hitState.MaxHealth : 0f;
            if (ToStrikeImpact(pkt.AttackerNetworkId, pkt.DefenderNetworkId, _localNetworkId, worldPos, pkt.Damage, defenderMax, pkt.IsCritical, pkt.IsKilled) is StrikeImpactEvent strike)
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
    }

    /// <summary>
    /// Converts a <c>StatusEffectSync</c> into local entries (ADR-029 D9). A missing or zero level reads as I (ADR-036 D4).
    /// </summary>
    internal static LocalStatusEffect[] ToLocalStatusEffects(StatusEffectSync pkt)
    {
        ReadOnlySpan<ushort> effectIds = pkt.EffectIds.Span;
        ReadOnlySpan<byte> stacks = pkt.Stacks.Span;
        ReadOnlySpan<uint> remainingMs = pkt.RemainingMs.Span;
        ReadOnlySpan<uint> durationMs = pkt.DurationMs.Span;
        ReadOnlySpan<float> magnitudes = pkt.Magnitudes.Span;
        ReadOnlySpan<byte> sourceKinds = pkt.SourceKinds.Span;
        ReadOnlySpan<ushort> sourceIds = pkt.SourceIds.Span;
        ReadOnlySpan<byte> levels = pkt.Levels.Span;

        int count = Math.Min(
            effectIds.Length,
            Math.Min(Math.Min(stacks.Length, remainingMs.Length), Math.Min(Math.Min(durationMs.Length, magnitudes.Length), Math.Min(sourceKinds.Length, sourceIds.Length))));
        LocalStatusEffect[] effects = new LocalStatusEffect[count];
        for (int i = 0; i < count; i++)
        {
            effects[i] = new LocalStatusEffect(
                effectIds[i],
                stacks[i],
                remainingMs[i] / 1000f,
                durationMs[i] / 1000f,
                magnitudes[i],
                sourceKinds[i],
                sourceIds[i],
                i < levels.Length && levels[i] > 0 ? levels[i] : (byte)1);
        }

        return effects;
    }

    /// <summary>Replaces the local status effect list (ADR-029 D9); sent by the server only when it changes.</summary>
    private void OnStatusEffectSync(StatusEffectSync pkt)
    {
        LocalStatusEffect[] effects = ToLocalStatusEffects(pkt);
        lock (_worldGate)
        {
            _localStatusEffects = effects;
        }
    }

    private void OnInventorySlotChanged(InventorySlotChanged pkt)
    {
        lock (_worldGate)
        {
            if (pkt.SlotIndex >= _inventory.Capacity)
            {
                return;
            }

            ItemSlot previous = _inventory.GetSlot(pkt.SlotIndex);
            ItemSlot rawNext = pkt.ItemId == 0 || pkt.Count <= 0
                ? ItemSlot.Empty
                : new ItemSlot(
                    pkt.ItemId,
                    pkt.Count,
                    0UL,
                    pkt.Durability,
                    FreshnessSeconds: pkt.FreshnessSeconds,
                    Enchantments: new ItemEnchantments(pkt.EnchantLines, pkt.EnchantCount));
            ItemSlot next = rawNext.IsEmpty
                ? ItemSlot.Empty
                : ItemEnhancementPolicy.WithUpgradeLevel(in rawNext, pkt.UpgradeLevel);
            _inventory.SetSlot(pkt.SlotIndex, in next);

            Vector2 localPos = _simulation is not null && _simulation.Entities.IsAlive(_localPlayer)
                ? _simulation.GetInterpolatedPosition(_localPlayer) + _visualOffset
                : Vector2.Zero;

            if (_inventoryLoaded && next.ItemId != 0 && next.Quantity > 0)
            {
                byte prevUpg = ItemEnhancementPolicy.GetUpgradeLevel(in previous);
                if (previous.ItemId == next.ItemId && pkt.UpgradeLevel > prevUpg)
                {
                    string forgeMsg = GameText.Format("hud.item_forged", new TextArg("level", pkt.UpgradeLevel), new TextArg("item", _items.GetDisplayName(next.ItemId)));
                    _combatEvents.Add(new CombatFeedbackEvent(
                        localPos + new Vector2(0f, -14f),
                        pkt.UpgradeLevel,
                        IsCritical: true,
                        IsHeal: true,
                        Label: forgeMsg));
                    _hudNotifications.Add(forgeMsg);
                    return;
                }

                int gained = previous.ItemId == next.ItemId
                    ? Math.Max(0, next.Quantity - previous.Quantity)
                    : next.Quantity;

                if (gained > 0)
                {
                    string popup = $"+{gained} {_items.GetDisplayName(next.ItemId)}";
                    _combatEvents.Add(new CombatFeedbackEvent(
                        localPos + new Vector2(0f, -12f),
                        gained,
                        IsCritical: false,
                        IsHeal: true,
                        Label: popup));
                    _hudNotifications.Add(popup);
                }
            }
        }
    }

    // ADR-035: an item about to break, or broken and destroyed. The slot itself arrives in InventorySlotChanged.
    private void OnItemDurabilityAlert(ItemDurabilityAlert pkt)
    {
        lock (_worldGate)
        {
            Vector2 localPos = _simulation is not null && _simulation.Entities.IsAlive(_localPlayer)
                ? _simulation.GetInterpolatedPosition(_localPlayer) + _visualOffset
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

    private void ApplyMapPropChanged(int tileX, int tileY, float durability, bool isDestroyed, TreeGrowthStage stage)
    {
        lock (_worldGate)
        {
            if (_chunkWorld is null)
            {
                return;
            }

            if (!_chunkWorld.TryGetPropAt(tileX, tileY, out _))
            {
                // A prop the client does not have yet: a tree a player just planted (ADR-040). Its chunk delta carries it.
                _ = this.SyncChunkDeltaAsync(Chunk2D.ToChunkCoord(tileX), Chunk2D.ToChunkCoord(tileY));
                return;
            }

            _mapMutations.ApplyPropChanged(_chunkWorld, tileX, tileY, durability, isDestroyed, stage, _inventory, _selectedSlot, _items);
        }
    }

    private void OnMapStructureChanged(MapStructureChanged pkt)
    {
        // Copy out of the (possibly pooled) packet; the mutation runs later on the main thread (audit TS-2).
        int tileX = pkt.TileX;
        int tileY = pkt.TileY;
        byte structureType = pkt.StructureType;
        byte doorState = pkt.DoorState;
        this.PostWorldMutation(WorldInboxEvent.ForStructureChanged(tileX, tileY, structureType, doorState));
    }

    private void ApplyMapStructureChanged(int tileX, int tileY, byte structureType, byte doorState)
    {
        lock (_worldGate)
        {
            if (_chunkWorld is null)
            {
                return;
            }

            _mapMutations.ApplyStructureChanged(_chunkWorld, tileX, tileY, structureType, doorState);
        }
    }

    /// <summary>Gets whether ground loot <paramref name="s"/> is still reserved for another player (ADR-019); the server decides.</summary>
    private bool IsLootLockedForLocalPlayer(RemoteEntityState s) =>
        s.LootOwnerNetworkId != 0UL && s.LootOwnerNetworkId != _localNetworkId && s.LootProtectionRemaining > 0f;
}
