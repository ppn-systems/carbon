// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Common;
using Carbon.Contracts.Config.S2C;
using Carbon.Contracts.Entities.S2C;
using Carbon.Contracts.Items.S2C;
using Carbon.Contracts.Maps.S2C;
using Carbon.Contracts.Social;
using Carbon.Contracts.Social.S2C;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.StatusEffects;
using Carbon.Desktop.Networking.Replication;
using Nalix.Codec.ProtocolFrames;
using Nalix.Abstractions.Networking.Datagrams;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Codec.DataFrames;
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
        tcpSubs.Add(tcp.On<PlayerStatsSync>(_stats.OnPlayerStatsSync));
        tcpSubs.Add(tcp.On<StatusEffectSync>(this.OnStatusEffectSync));
        tcpSubs.Add(tcp.On<StaminaStatusSync>(_locomotion.OnStaminaStatusSync));
        tcpSubs.Add(tcp.On<ItemDurabilityAlert>(_inventory.OnDurabilityAlert));
        tcpSubs.Add(tcp.On<WalletSync>(_stats.OnWalletSync));
        tcpSubs.Add(tcp.On<TraderStock>(_trading.OnStock));
        tcpSubs.Add(tcp.On<FurnaceStatus>(_furnace.OnStatus));
        tcpSubs.Add(tcp.On<MutationResult>(_refusals.OnResult));
        tcpSubs.Add(tcp.On<Directive>(_refusals.OnDirective));
        tcpSubs.Add(tcp.On<ChestStatus>(_chest.OnStatus));
        tcpSubs.Add(tcp.On<NearbyStorage>(_chest.OnNearbyStorage));
        tcpSubs.Add(tcp.On<QuickStackResult>(_chest.OnQuickStack));
        tcpSubs.Add(tcp.On<BountyStatusSync>(_bounties.OnStatus));
        tcpSubs.Add(tcp.On<CodexStatusSync>(_codex.OnStatus));
        tcpSubs.Add(tcp.On<CodexProgressSync>(_codex.OnProgress));
        tcpSubs.Add(tcp.On<PlayerTradeInvite>(_playerTrade.OnInvite));
        tcpSubs.Add(tcp.On<PlayerTradeStatus>(_playerTrade.OnStatus));
        tcpSubs.Add(tcp.On<DuelStatus>(_duels.OnStatus));
        tcpSubs.Add(tcp.On<GuildWarStatus>(_guildWars.OnStatus));
        tcpSubs.Add(tcp.On<PartyStatus>(_party.OnStatus));
        tcpSubs.Add(tcp.On<PartyVitals>(_party.OnVitals));
        tcpSubs.Add(tcp.On<PartyPingShown>(_party.OnPing));
        tcpSubs.Add(tcp.On<PetStatus>(_pets.OnStatus));
        tcpSubs.Add(tcp.On<ChatMessage>(_chat.OnChatMessage));
        tcpSubs.Add(tcp.On<SystemNotice>(_chat.OnSystemNotice));
        tcpSubs.Add(tcp.On<SystemNotice>(_achievements.OnNotice));
        tcpSubs.Add(tcp.On<SystemNotice>(_bounties.OnNotice));
        tcpSubs.Add(tcp.On<SystemNotice>(this.OnEnteredElsewhere));
        tcpSubs.Add(tcp.On<AchievementStatus>(_achievements.OnStatus));
        tcpSubs.Add(tcp.On<PlayerTitleSync>(_achievements.OnTitles));
        tcpSubs.Add(tcp.On<ChatSettings>(_chat.OnChatSettings));
        tcpSubs.Add(tcp.On<CommandTreeSync>(_chat.OnCommandTreeSync));
        tcpSubs.Add(tcp.On<CommandFeedback>(_chat.OnCommandFeedback));
        tcpSubs.Add(tcp.On<WorldEnvironmentSync>(_sky.OnWorldEnvironmentSync));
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
        tcpSubs.Add(tcp.On<WaystoneList>(_travel.OnWaystoneList));
        tcpSubs.Add(tcp.On<ShrineStatus>(_travel.OnShrineStatus));
        tcpSubs.Add(tcp.On<DefenceStatus>(_defence.OnStatus));
        tcpSubs.Add(tcp.On<LightningWarning>(this.OnLightningWarning));
        tcpSubs.Add(tcp.On<SeasonStatus>(_season.OnStatus));
        tcpSubs.Add(tcp.On<PlayerOxygenSync>(_locomotion.Oxygen.OnPlayerOxygenSync));
        tcpSubs.Add(tcp.On<EnhancementAnnouncement>(_stats.OnEnhancementAnnouncement));
        tcpSubs.Add(tcp.On<SkillCastBroadcast>(_remotes.OnSkillCastBroadcast));
        tcpSubs.Add(tcp.On<EntityAttackPhase>(_remotes.OnEntityAttackPhase));
        tcpSubs.Add(tcp.On<MapPropChanged>(_zone.OnMapPropChanged));
        tcpSubs.Add(tcp.On<MapStructureChanged>(_zone.OnMapStructureChanged));
        tcpSubs.Add(tcp.On<MapConstructionChanged>(_building.OnMapConstructionChanged));
        tcpSubs.Add(tcp.On<WorldZoneTransfer>(this.OnWorldZoneTransfer));
    }

    // The server closes the connection right after this notice. Reconnecting would throw the newer client out in turn,
    // so this one stays down until the player leaves for the title screen. The remembered sign-in is kept.
    private void OnEnteredElsewhere(SystemNotice pkt)
    {
        if (pkt.Kind != SystemNoticeKind.EnteredElsewhere)
        {
            return;
        }

        _connection.DisableAutoReconnect();
        Volatile.Write(ref _playedElsewhereFlag, 1);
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
        this.DropServerViews();
        _mail.Close(); // the unread count is polled again
        lock (_world.Gate)
        {
            _world.ClearEntities();
            _remotes.ResetLocked();
            _feedback.Notices.Add(HudNotice.Error(GameText.Get("net.connection_lost")));
        }
    }

    // What the server showed of a session that is over, dropped on a lost connection and on leaving. The server sends
    // again what still holds: a character comes back alive, out of any duel or trade, and with its own party and guild.
    private void DropServerViews()
    {
        _death.Reset();
        _fishing.Reset();
        _farming.Reset();
        _treasure.Reset();
        _worldBoss.Reset();
        _season.Reset();
        _tower.Reset();
        _rift.Reset();
        _travel.Reset();
        _defence.Reset();
        _lightning.Reset();
        _quests.Reset();
        _duels.Reset();
        _playerTrade.Reset();
        _party.Reset();
        _pets.Reset();
        _guildWars.Reset();
        _social.Reset();
        _trading.Reset();
        _chest.Reset();
        _codex.Reset();
        _bounties.Reset();
        _achievements.Reset();
        _furnace.Close();
        _auction.Close();
        lock (_world.Gate)
        {
            _action.Reset();
            _action.ResetCombo();
            _statusEffects.Effects = [];
            _anvil.Forge.ResetLocked();
            _anvil.LuckyWheel.ResetLocked();
            _locomotion.Oxygen.Reset();
            _sky.Reset();
        }
    }

    internal void OnWorldZoneTransfer(WorldZoneTransfer transfer) => _entry.OnWorldZoneTransfer(transfer);

    void IWorldInboxSink.RebuildWorldForRejoin(in WorldInboxEvent evt) => _entry.RebuildWorldForRejoin(in evt);

    void IWorldInboxSink.ApplyZoneTransfer(in WorldInboxEvent evt) => _entry.ApplyZoneTransfer(in evt);

    // What a feature shows of the world just left, dropped on a zone transfer.
    private void ResetZoneFeatures()
    {
        _death.Reset(); // whoever changes world arrives standing
        _fishing.Reset();
        _farming.Reset();
        _treasure.Reset();
        _worldBoss.Reset();
        _season.Reset();
        _defence.Reset();
        _lightning.Reset();
        _party.ClearPings();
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

    /// <summary>Replaces the local status effect list (ADR-029 D9); sent by the server only when it changes.</summary>
    private void OnStatusEffectSync(StatusEffectSync pkt)
    {
        LocalStatusEffect[] effects = CombatPacketViews.ToLocalStatusEffects(pkt);
        _movement.ApplyStatusEffects(effects);
    }
}
