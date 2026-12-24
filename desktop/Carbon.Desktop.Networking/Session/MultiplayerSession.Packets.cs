// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Common;
using Carbon.Contracts.Config.S2C;
using Carbon.Contracts.Entities.S2C;
using Carbon.Contracts.Identity;
using Carbon.Contracts.Identity.C2S;
using Carbon.Contracts.Identity.S2C;
using Carbon.Contracts.Items.S2C;
using Carbon.Contracts.Maps.S2C;
using Carbon.Contracts.Social.S2C;
using Carbon.Desktop.Abstractions.Events;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.StatusEffects;
using Carbon.Desktop.Networking.Identity;
using Carbon.Desktop.Networking.Replication;
using Carbon.Maps.Generators;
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
        _gameData.Config.ResetForNewConnection();
        _gameData.ModAssets.ResetForNewConnection();
        tcpSubs.Add(tcp.On<ConfigManifest>(_gameData.Config.OnConfigManifest));
        tcpSubs.Add(tcp.On<ModAssetManifest>(_gameData.ModAssets.OnAssetManifest));
        tcpSubs.Add(tcp.On<EntitySpawn>(_remotes.OnEntitySpawn));
        tcpSubs.Add(tcp.On<EntityDespawn>(_remotes.OnEntityDespawn));
        tcpSubs.Add(tcp.On<EntityDeltaBatch>(_remotes.OnEntityDeltaBatch));
        tcpSubs.Add(tcp.On<CombatHit>(_remotes.OnCombatHit));
        tcpSubs.Add(tcp.On<InventorySlotChanged>(_inventory.OnSlotChanged));
        tcpSubs.Add(tcp.On<EntityEquipmentChanged>(_remotes.OnEntityEquipmentChanged));
        tcpSubs.Add(tcp.On<PlayerStatsSync>(this.OnPlayerStatsSync));
        tcpSubs.Add(tcp.On<StatusEffectSync>(this.OnStatusEffectSync));
        tcpSubs.Add(tcp.On<StaminaStatusSync>(_locomotion.OnStaminaStatusSync));
        tcpSubs.Add(tcp.On<ItemDurabilityAlert>(_inventory.OnDurabilityAlert));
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
        tcpSubs.Add(tcp.On<Carbon.Contracts.Maps.S2C.FarmPlotSync>(_farming.OnPlotSync));
        tcpSubs.Add(tcp.On<QuestStatus>(_quests.OnStatus));
        tcpSubs.Add(tcp.On<TreasureStatus>(_treasure.OnStatus));
        tcpSubs.Add(tcp.On<WorldBossStatus>(_worldBoss.OnStatus));
        tcpSubs.Add(tcp.On<TowerStatus>(this.OnTowerStatus));
        tcpSubs.Add(tcp.On<RiftStatus>(this.OnRiftStatus));
        tcpSubs.Add(tcp.On<DefenceStatus>(_defence.OnStatus));
        tcpSubs.Add(tcp.On<LightningWarning>(this.OnLightningWarning));
        tcpSubs.Add(tcp.On<SeasonStatus>(_season.OnStatus));
        tcpSubs.Add(tcp.On<PlayerOxygenSync>(_locomotion.Oxygen.OnPlayerOxygenSync));
        tcpSubs.Add(tcp.On<EnhancementAnnouncement>(this.OnEnhancementAnnouncement));
        tcpSubs.Add(tcp.On<SkillCastBroadcast>(_remotes.OnSkillCastBroadcast));
        tcpSubs.Add(tcp.On<EntityAttackPhase>(_remotes.OnEntityAttackPhase));
        tcpSubs.Add(tcp.On<MapPropChanged>(_zone.OnMapPropChanged));
        tcpSubs.Add(tcp.On<MapStructureChanged>(_zone.OnMapStructureChanged));
        tcpSubs.Add(tcp.On<MapConstructionChanged>(_building.OnMapConstructionChanged));
        tcpSubs.Add(tcp.On<WorldZoneTransfer>(this.OnWorldZoneTransfer));
    }

    private void SubscribeUdp(DatagramSession udp, CompositeSubscription udpSubs)
    {
        udpSubs.Add(udp.On<EntityDeltaBatch>(_remotes.OnEntityDeltaBatch));
        udpSubs.Add(udp.On<CombatHit>(_remotes.OnCombatHit));
        udpSubs.Add(udp.On<EntitySpawn>(_remotes.OnEntitySpawn));
        udpSubs.Add(udp.On<EntityDespawn>(_remotes.OnEntityDespawn));
        udpSubs.Add(udp.On<EntityEquipmentChanged>(_remotes.OnEntityEquipmentChanged));
        udpSubs.Add(udp.On<SkillCastBroadcast>(_remotes.OnSkillCastBroadcast));
        udpSubs.Add(udp.On<EntityAttackPhase>(_remotes.OnEntityAttackPhase));
    }

    private void MonitorConnectionHealth(float frameDt)
    {
        if (!this.IsReady)
        {
            return;
        }

        _connection.MonitorHealth(frameDt, _avatar.CharacterId != Guid.Empty, _onConnectionLost, _fullReconnect);
    }

    private void OnConnectionLost()
    {
        _fishing.Reset();
        _farming.Reset();
        _treasure.Reset();
        _worldBoss.Reset();
        _season.Reset();
        _tower.Reset();
        _rift.Reset();
        _defence.Reset();
        _lightning.Reset();
        lock (_world.Gate)
        {
            _world.ClearEntities();
            _remotes.ResetLocked();
            _feedback.Notices.Add(HudNotice.Error(GameText.Get("net.connection_lost")));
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
                    _avatar.CharacterId == Guid.Empty ||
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
                        ? await SignInSession.RequestTokenSignInAsync(tcp, reqOpts, _connection.LastToken, opCts.Token).ConfigureAwait(false)
                        : await SignInSession.RequestPasswordSignInAsync(tcp, reqOpts, _connection.LastUsername, _connection.LastPassword, opCts.Token).ConfigureAwait(false);

                    if (authRes.Status is AuthStatus.InvalidCredentials or AuthStatus.Locked or AuthStatus.ProtocolMismatch)
                    {
                        _connection.DisableAutoReconnect();
                        Volatile.Write(ref _signedOutFlag, 1);
                        _feedback.Notify(HudNotice.Error(GameText.Get("net.reconnect_auth_rejected")));

                        return;
                    }

                    if (authRes.Status != AuthStatus.Ok)
                    {
                        return;
                    }

                    using PacketScope<CharacterSelect> selectLease = PacketFactory<CharacterSelect>.Acquire();
                    selectLease.Value.CharacterId = _avatar.CharacterId;

                    lock (_world.Gate)
                    {
                        _world.ClearEntities();
                        _remotes.InvalidateLocked();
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
                        await _inventory.FetchSnapshotAsync(tcp, reqOpts, opCts.Token).ConfigureAwait(false);
                    }
                    catch (Exception ex) when (ex is not OutOfMemoryException)
                    {
                        // Inventory snapshot sync will retry on next mutation if needed.
                    }

                    _zone.RequestMissingChunkDeltasAround(rejoinPos);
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
                _feedback.Notify(HudNotice.Success(GameText.Get("net.reconnected")));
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
        _zone.ResetRequests();
        _world.DirtyChunks.Clear();
        _reconciler.Clear();
        _clientTick = 0U;
        _clock.Time = enter.TickRate > 0 ? enter.ServerTick / (double)enter.TickRate : 0.0;
        _correction.Consume();
        _avatar.VisualOffset = Vector2.Zero;
        _inventory.SelectedSlot = enter.SelectedHotbarSlot < 9 ? enter.SelectedHotbarSlot : (byte)0;
        _locomotion.Stamina.Reset(enter.CurrentStamina);
        _local.ApplyEnterWorld(enter, resetNeedsAndWallet);
        _remotes.ResetLocked();
        _wasMovingLastTick = false;
        _idleKeepAliveTimer = 0f;
        _avatar.TileSize = enter.TileSize > 0f ? enter.TileSize : 32f;
        _clock.TickRate = enter.TickRate > 0 ? enter.TickRate : (ushort)30;
        _avatar.NetworkId = enter.PlayerNetworkId;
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
                _world.Simulation.Entities.IsAlive(_avatar.Entity) &&
                _world.Seed == worldSeed)
            {
                _world.Simulation.BindNetworkIdentity(_avatar.Entity, _avatar.NetworkId);
                _world.Simulation.Entities.GetTransform(_avatar.Entity).Position = rejoinPos;
                _world.Simulation.EnqueueCommand(SimulationCommand.Teleport(_avatar.Entity, rejoinPos));
                _zone.RecentreLocked(rejoinPos);
            }
            else
            {
                _zone.InitializeZoneWorldLocked(_world.Id, _world.Kind, _world.GeneratorKind, worldSeed, frequency, rejoinPos);
            }
        }
    }

    private void OnWorldEnvironmentSync(WorldEnvironmentSync pkt)
    {
        if (pkt.ServerTick > 0UL && _clock.TickRate > 0)
        {
            double pktTime = pkt.ServerTick / (double)_clock.TickRate;
            _clock.Time = pktTime;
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
        _farming.OnWeather(pkt.Weather);
    }

    internal void OnWorldZoneTransfer(WorldZoneTransfer transfer)
    {
        _fishing.Reset();
        _farming.Reset();
        _treasure.Reset();
        _worldBoss.Reset();
        _season.Reset();
        _defence.Reset();
        _lightning.Reset();
        if (!string.Equals(transfer.WorldId, WorldGeneratorFactory.TowerKind, StringComparison.Ordinal))
        {
            _tower.LeaveArena();
        }

        int generation;
        lock (_world.Gate)
        {
            _avatar.NetworkId = transfer.PlayerNetworkId;
            _world.ClearEntities();
            _remotes.InvalidateLocked();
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
            _avatar.NetworkId = evt.PlayerNetworkId;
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

            _remotes.InvalidateLocked();
            _zone.ResetRequests();
            _world.DirtyChunks.Clear();
            _correction.Discard();
            if (evt.ServerTick > 0UL && _clock.TickRate > 0)
            {
                _clock.Time = evt.ServerTick / (double)_clock.TickRate;
            }

            if (_environment is { } env && env.ServerTick < evt.ServerTick)
            {
                _environment = null;
            }

            _zone.InitializeZoneWorldLocked(
                evt.WorldId ?? "skyhaven",
                evt.WorldKind,
                evt.GeneratorKind ?? "skyhaven",
                evt.WorldSeed,
                evt.Frequency,
                evt.RejoinPosition);
        }

        _chest.Close();
        _zone.RequestMissingChunkDeltasAround(evt.RejoinPosition);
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

    private void OnEnhancementAnnouncement(EnhancementAnnouncement pkt)
    {
        lock (_world.Gate)
        {
            string item = _gameData.Items.GetDisplayName(pkt.ItemId);
            string who = string.IsNullOrWhiteSpace(pkt.PlayerName) ? GameText.Get("forge.announce.someone") : pkt.PlayerName;
            if (pkt.Outcome is EnhancementOutcome.Success or EnhancementOutcome.Destroyed)
            {
                _feedback.Notices.Add(HudNotice.Info(GameText.Format(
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
            _locomotion.Stamina.SyncCurrent(pkt.CurrentStamina);
            _locomotion.SyncCreativePhysicsLocked();

            Vector2 localPos = _avatar.PositionLocked;

            if (powerGain > 0UL && _inventory.Loaded)
            {
                _feedback.Combat.Add(new CombatFeedbackEvent(
                    localPos + new Vector2(0f, -24f),
                    powerGain,
                    IsCritical: false,
                    IsHeal: true,
                    Label: GameText.Format("hud.xp_gain", new TextArg("amount", Carbon.Desktop.Abstractions.Formatting.PowerNumberFormatter.FormatCompact(powerGain))),
                    IsExperience: true));
            }
        }
    }

    /// <summary>Replaces the local status effect list (ADR-029 D9); sent by the server only when it changes.</summary>
    private void OnStatusEffectSync(StatusEffectSync pkt)
    {
        LocalStatusEffect[] effects = CombatPacketViews.ToLocalStatusEffects(pkt);
        lock (_world.Gate)
        {
            bool unsaddled = _statusEffects.HasUnsaddled(effects);
            if (unsaddled != _statusEffects.IsUnsaddled)
            {
                _reconciler.SetUnsaddled(unsaddled); // ADR-105 D4: replay the unacknowledged ticks at the new speed
            }

            _statusEffects.Effects = effects;
        }
    }
}
