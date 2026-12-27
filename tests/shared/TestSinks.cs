// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.Chat;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Commerce;
using Carbon.Abstractions.World.Sinks;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Contracts.Adventures.Fishing;
using Carbon.Contracts.Adventures.Treasure;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Seasons;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Items.Forge;
using Carbon.Contracts.Items.Inventory;
using Carbon.Contracts.Maps.Shrines;
using Carbon.Contracts.Maps.Travel;
using Carbon.Contracts.Social.Chat;
using Carbon.Contracts.Social.Commands;
using Carbon.Contracts.Social.Notices;
using Carbon.Progression.Quests;

namespace Carbon.Testing;

/// <summary>
/// Every sink of a world in one object that drops what it is given. A test that records or watches what a world sends
/// derives from it and overrides the messages it is about; <see cref="OnSend"/> hears all the others.
/// </summary>
internal class TestSinks :
    IEntityReplicationSink,
    IWorldMutationSink,
    ICombatEventSink,
    IStatusEffectSink,
    IPlayerStateSink,
    IFishingOutboundSink,
    IQuestOutboundSink,
    ITreasureOutboundSink,
    IDefenceOutboundSink,
    IRiftOutboundSink,
    ITowerOutboundSink,
    ISeasonOutboundSink,
    IShrineOutboundSink,
    ILightningOutboundSink,
    ICommerceOutboundSink,
    IFurnaceOutboundSink,
    IChestOutboundSink,
    IPlayerTradeOutboundSink,
    IDuelOutboundSink,
    IPetOutboundSink,
    IGuildWarOutboundSink,
    IWorldBossOutboundSink,
    IChatOutboundSink,
    ICommandOutboundSink,
    IWorldEnvironmentSink,
    ICodexOutboundSink
{
    public static implicit operator WorldSinks(TestSinks sinks) => sinks.ToWorldSinks();

    /// <summary>Gets the record a world is built with, every sink of it this object.</summary>
    public WorldSinks ToWorldSinks() => new()
    {
        Entities = this,
        Mutations = this,
        Combat = this,
        Statuses = this,
        Players = this,
        Fishing = this,
        Quests = this,
        Treasure = this,
        Defences = this,
        Rifts = this,
        Towers = this,
        Seasons = this,
        Shrines = this,
        Lightning = this,
        Commerce = this,
        Furnaces = this,
        Chests = this,
        Trades = this,
        Duels = this,
        Pets = this,
        GuildWars = this,
        WorldBoss = this,
        Chat = this,
        Commands = this,
        Environment = this,
        Codex = this,
    };

    public virtual void SendEntitySpawn(ulong connectionId, in EntitySpawnSnapshot spawn) => this.OnSend();

    public virtual void SendGuildWarStatus(ulong connectionId, in GuildWarStatusSnapshot status) => this.OnSend();

    public virtual void SendTreasureStatus(ulong connectionId, TreasureEvent treasureEvent, byte tier, int centreX, int centreY, ushort radiusTiles) => this.OnSend();

    public virtual void SendCombatHit(ReadOnlySpan<ulong> recipientConnectionIds, ulong attackerNetworkId, ulong defenderNetworkId, float damage, float remainingHealth, bool isCritical, bool isKilled, ushort statusEffectId, byte statusEffectLevel) => this.OnSend();

    public virtual void SendSkillCastBroadcast(ReadOnlySpan<ulong> recipientConnectionIds, ulong casterNetworkId, byte abilitySlot, float aimX, float aimY, byte skillRank) => this.OnSend();

    public virtual void SendPlayerActed(ReadOnlySpan<ulong> recipientConnectionIds, ulong networkId, PlayerAct act, ushort itemId, float aimX, float aimY) => this.OnSend();

    public virtual void SendEntityDespawn(ulong connectionId, ulong networkId) => this.OnSend();

    public virtual void SendEntityDeltaBatch(ulong connectionId, ulong serverTick, uint lastProcessedClientTick, float selfX, float selfY, ReadOnlySpan<EntityDeltaEntry> entries) => this.OnSend();

    public virtual void SendPropChanged(ReadOnlySpan<ulong> recipientConnectionIds, int tileX, int tileY, float durability, bool isDestroyed, byte growthStage) => this.OnSend();

    public virtual void SendBuildRefusal(ulong connectionId, OpStatus status) => this.OnSend();

    public virtual void SendStructureChanged(ReadOnlySpan<ulong> recipientConnectionIds, int tileX, int tileY, byte structureType, byte doorState, bool isDamaged, bool noRoof) => this.OnSend();

    public virtual void SendConstructionChanged(ReadOnlySpan<ulong> recipientConnectionIds, int tileX, int tileY, byte structureType, byte rotation, byte stage, byte size, float progress, bool isDeconstruction) => this.OnSend();

    public virtual void SendInventorySlotChanged(ulong connectionId, ushort slotIndex, uint itemId, int quantity, float durability, byte upgradeLevel = 0, float freshnessSeconds = 0f, ulong enchantLines = 0UL, byte enchantCount = 0, ushort sockets = 0) => this.OnSend();

    public virtual void SendEntityEquipmentChanged(ReadOnlySpan<ulong> recipientConnectionIds, ulong entityNetworkId, ushort headId, ushort chestId, ushort legsId, ushort feetId, ushort weaponId, byte weaponUpgrade, ulong power, float maxHealth = 0f, byte weaponEnchantLines = 0, ArmorVfxSnapshot armorFx = default) => this.OnSend();

    public virtual void SendPlayerStatsSync(ulong connectionId, in PlayerStatsSnapshot snapshot, ReadOnlySpan<CooldownEntry> cooldowns = default) => this.OnSend();

    public virtual void SendWalletSync(ulong connectionId, long gold, long diamonds, ulong sequence) => this.OnSend();

    public virtual void SendEntityAttackPhase(ReadOnlySpan<ulong> recipientConnectionIds, in AttackPhaseSnapshot snapshot) => this.OnSend();

    public virtual void SendStatusEffects(ulong connectionId, ReadOnlySpan<StatusEffectEntry> entries) => this.OnSend();

    public virtual void SendItemDurabilityAlert(ulong connectionId, DurabilityAlertKind kind, uint itemId, byte upgradeLevel) => this.OnSend();

    public virtual void SendDefenceStatus(ulong connectionId, in DefenceSnapshot status) => this.OnSend();

    public virtual void SendFarmPlot(ReadOnlySpan<ulong> recipientConnectionIds, Carbon.Abstractions.World.Snapshots.FarmPlotSnapshot plot) => this.OnSend();

    public virtual void SendJourneyStatus(ulong connectionId, JourneyPhase phase, JourneyKind kind, JourneyStop reason, JourneyGoal goal, ulong goalId, uint milliseconds) => this.OnSend();

    public virtual void SendShrineStatus(ulong connectionId, ShrinePhase phase, ushort blessingId, int[] tileXs, int[] tileYs) => this.OnSend();

    public virtual void SendQuestStatus(ulong connectionId, CharacterQuest quest) => this.OnSend();

    public virtual void SendFishingStatus(ulong connectionId, FishingPhase phase, int tileX, int tileY, uint itemId) => this.OnSend();

    public virtual void SendAnglerSeen(ReadOnlySpan<ulong> recipientConnectionIds, ulong networkId, SeenCast cast, int tileX, int tileY, ushort itemId) => this.OnSend();

    public virtual void SendRiftStatus(ulong connectionId, in RiftStatusSnapshot status) => this.OnSend();

    public virtual void SendTowerStatus(ulong connectionId, in TowerStatusSnapshot status) => this.OnSend();

    public virtual void SendWorldBossStatus(ulong connectionId, in Carbon.Abstractions.World.Snapshots.WorldBossStatusSnapshot status) => this.OnSend();

    public virtual void SendLightningWarning(ulong connectionId, float x, float y, ulong strikeTick) => this.OnSend();

    public virtual void SendStaminaStatus(ulong connectionId, bool exhausted, uint refusalCount) => this.OnSend();

    public virtual void SendTraderStock(ulong connectionId, in TraderStockSnapshot stock) => this.OnSend();

    public virtual void SendFurnaceStatus(ulong connectionId, in FurnaceStatusSnapshot status) => this.OnSend();

    public virtual void SendQuickStack(ulong connectionId, int moved) => this.OnSend();

    public virtual void SendNearbyStorage(ulong connectionId, ushort[] itemIds, int[] totals) => this.OnSend();

    public virtual void SendChestStatus(ulong connectionId, in ChestStatusSnapshot status) => this.OnSend();

    public virtual void SendPlayerTradeInvite(ulong connectionId, in PlayerTradeInviteSnapshot invite) => this.OnSend();

    public virtual void SendPetStatus(ulong connectionId, in Carbon.Abstractions.World.Snapshots.PetStatusSnapshot status) => this.OnSend();

    public virtual void SendDuelStatus(ulong connectionId, in DuelStatusSnapshot status) => this.OnSend();

    public virtual void SendPlayerTradeStatus(ulong connectionId, in PlayerTradeStatusSnapshot status) => this.OnSend();

    public virtual void SendChatMessage(ReadOnlySpan<ulong> recipientConnectionIds, ChatChannel channel, ulong senderId, string senderName, string text, ulong serverTick, bool isOutgoing) => this.OnSend();

    public virtual void SendSystemNotice(ReadOnlySpan<ulong> recipientConnectionIds, SystemNoticeKind kind, string[] args, uint noticeId, ulong serverTick) => this.OnSend();

    public virtual void SendSeasonStatus(ulong connectionId, SeasonKind season, long endsAtUnixSeconds) => this.OnSend();

    public virtual void SendChatSettings(ulong connectionId, ushort worldFeeDiamonds) => this.OnSend();

    public virtual void SendBlockedList(ulong connectionId, string[] names) => this.OnSend();

    public virtual void SendActionRefused(ulong connectionId, ushort requestOpCode, OpStatus status) => this.OnSend();

    public virtual void SendPlayerDeath(ulong connectionId, in PlayerDeathSnapshot death) => this.OnSend();

    public virtual void SendPlayerOxygen(ulong connectionId, in PlayerOxygenSnapshot oxygen) => this.OnSend();

    public virtual void SendCodexStatus(ulong connectionId, in Carbon.Abstractions.World.Codex.WorldCodexOutcome snapshot) => this.OnSend();

    public virtual void SendCodexProgress(ulong connectionId, Carbon.Contracts.Adventures.Codex.CodexProgressKind kind, ushort targetId, uint newCount, ushort[] unlockedDropItemIds) => this.OnSend();

    public virtual void SendEnhancementAnnouncement(ReadOnlySpan<ulong> recipientConnectionIds, string playerName, ushort itemId, EnhancementOutcome outcome, byte level) => this.OnSend();

    public virtual void SendCommandTree(ulong connectionId, string[] entries) => this.OnSend();

    public virtual void SendCommandFeedback(ulong connectionId, CommandFeedbackCode code, bool isError, string[] args, ulong serverTick) => this.OnSend();

    public virtual void SendWorldEnvironment(ulong connectionId, in WorldEnvironmentSnapshot environment) => this.OnSend();

    public virtual void SendWorldZoneTransfer(ulong connectionId, in WorldTransferOutcome transfer) => this.OnSend();

    /// <summary>Hears every message that no override takes.</summary>
    protected virtual void OnSend()
    {
    }
}
