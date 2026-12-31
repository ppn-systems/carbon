// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.Chat;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.World.Commerce.Trading;
using Carbon.Abstractions.World.Sinks;
using Carbon.Abstractions.World.Sinks.Combat;
using Carbon.Abstractions.World.Sinks.Economy;
using Carbon.Abstractions.World.Sinks.Environment;
using Carbon.Abstractions.World.Snapshots.Combat;
using Carbon.Abstractions.World.Snapshots.Entities;
using Carbon.Abstractions.World.Snapshots.Environment;
using Carbon.Abstractions.World.Snapshots.Player;
using Carbon.Abstractions.World.Travel;
using Carbon.Contracts.Adventures.Fishing;
using Carbon.Contracts.Adventures.Treasure;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Seasons;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Entities.Vitals;
using Carbon.Contracts.Items.Forge;
using Carbon.Contracts.Items.Inventory;
using Carbon.Contracts.Items.Storage;
using Carbon.Contracts.Maps.Days;
using Carbon.Contracts.Maps.Farming;
using Carbon.Contracts.Maps.Shrines;
using Carbon.Contracts.Maps.Travel;
using Carbon.Contracts.Social.Chat;
using Carbon.Contracts.Social.Commands;
using Carbon.Contracts.Social.Notices;
using Carbon.Progression.Quests;
using Carbon.Simulation.Fishing;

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

    public virtual void SendEntityEnteredViewEvent(ulong connectionId, in EntitySpawnSnapshot spawn) => this.OnSend();

    public virtual void SendGuildWarChangedEvent(ulong connectionId, in GuildWarStatusSnapshot status) => this.OnSend();

    public virtual void SendTreasureChangedEvent(ulong connectionId, TreasureEvent treasureEvent, byte tier, int centreX, int centreY, ushort radiusTiles) => this.OnSend();

    public virtual void SendCombatHitEvent(ReadOnlySpan<ulong> recipientConnectionIds, ulong attackerNetworkId, ulong defenderNetworkId, float damage, float remainingHealth, bool isCritical, bool isKilled, ushort statusEffectId, byte statusEffectLevel) => this.OnSend();

    public virtual void SendSkillCastEvent(ReadOnlySpan<ulong> recipientConnectionIds, ulong casterNetworkId, byte abilitySlot, float aimX, float aimY, byte skillRank) => this.OnSend();

    public virtual void SendPlayerActedEvent(ReadOnlySpan<ulong> recipientConnectionIds, ulong networkId, PlayerAct act, ushort itemId, float aimX, float aimY) => this.OnSend();

    public virtual void SendEntityLeftViewEvent(ulong connectionId, ulong networkId) => this.OnSend();

    public virtual void SendRestChangedEvent(ReadOnlySpan<ulong> recipientConnectionIds, ulong networkId, RestMode mode, int bedTileX, int bedTileY) => this.OnSend();

    public virtual void SendEntityDeltaBatchEvent(ulong connectionId, ulong serverTick, uint lastProcessedClientTick, float selfX, float selfY, ReadOnlySpan<EntityDeltaEntry> entries) => this.OnSend();

    public virtual void SendPropChanged(ReadOnlySpan<ulong> recipientConnectionIds, int tileX, int tileY, float durability, bool isDestroyed, byte growthStage) => this.OnSend();

    public virtual void SendBuildRefusal(ulong connectionId, OpStatus status) => this.OnSend();

    public virtual void SendStructureChanged(ReadOnlySpan<ulong> recipientConnectionIds, int tileX, int tileY, byte structureType, byte doorState, bool isDamaged, bool noRoof) => this.OnSend();

    public virtual void SendConstructionChanged(ReadOnlySpan<ulong> recipientConnectionIds, int tileX, int tileY, byte structureType, byte rotation, byte stage, byte size, float progress, bool isDeconstruction) => this.OnSend();

    public virtual void SendInventorySlotChangedEvent(ulong connectionId, ushort slotIndex, uint itemId, int quantity, float durability, byte upgradeLevel = 0, float freshnessSeconds = 0f, ulong enchantLines = 0UL, byte enchantCount = 0, ushort sockets = 0) => this.OnSend();

    public virtual void SendEntityEquipmentChangedEvent(ReadOnlySpan<ulong> recipientConnectionIds, ulong entityNetworkId, ushort headId, ushort chestId, ushort legsId, ushort feetId, ushort weaponId, byte weaponUpgrade, ulong power, float maxHealth = 0f, byte weaponEnchantLines = 0, ArmorVfxSnapshot armorFx = default) => this.OnSend();

    public virtual void SendPlayerStatsChangedEvent(ulong connectionId, in PlayerStatsSnapshot snapshot, ReadOnlySpan<CooldownEntry> cooldowns = default) => this.OnSend();

    public virtual void SendWalletChangedEvent(ulong connectionId, long gold, long diamonds, ulong sequence) => this.OnSend();

    public virtual void SendEntityAttackPhaseEvent(ReadOnlySpan<ulong> recipientConnectionIds, in AttackPhaseSnapshot snapshot) => this.OnSend();

    public virtual void SendStatusEffects(ulong connectionId, ReadOnlySpan<StatusEffectEntry> entries) => this.OnSend();

    public virtual void SendItemDurabilityAlertEvent(ulong connectionId, DurabilityAlertKind kind, uint itemId, byte upgradeLevel) => this.OnSend();

    public virtual void SendDefenceChangedEvent(ulong connectionId, in DefenceSnapshot status) => this.OnSend();

    public virtual void SendFarmPlot(ReadOnlySpan<ulong> recipientConnectionIds, FarmPlotWire plot) => this.OnSend();

    public virtual void SendJourneyChangedEvent(ulong connectionId, JourneyPhase phase, JourneyKind kind, JourneyStop reason, JourneyGoal goal, ulong goalId, uint milliseconds) => this.OnSend();

    public virtual void SendNightSleepChangedEvent(ulong connectionId, NightSleepState state) => this.OnSend();

    public virtual void SendShrineChangedEvent(ulong connectionId, ShrinePhase phase, ShrineTileWire[] used) => this.OnSend();

    public virtual void SendQuestChangedEvent(ulong connectionId, CharacterQuest quest) => this.OnSend();

    public virtual void SendFishingChangedEvent(ulong connectionId, FishingPhase phase, int tileX, int tileY, uint itemId, bool isPerfect,
        uint grams, FishSize size, bool isRecord, uint baitId) => this.OnSend();

    public virtual void SendFishFightStartedEvent(ulong connectionId, FishFightSetup setup) => this.OnSend();

    public virtual void SendAnglerSeenEvent(ReadOnlySpan<ulong> recipientConnectionIds, ulong networkId, SeenCast cast, int tileX, int tileY, ushort itemId, FishSize size) => this.OnSend();

    public virtual void SendRiftChangedEvent(ulong connectionId, in RiftStatusSnapshot status) => this.OnSend();

    public virtual void SendTowerChangedEvent(ulong connectionId, in TowerStatusSnapshot status) => this.OnSend();

    public virtual void SendWorldBossChangedEvent(ulong connectionId, in Carbon.Abstractions.World.Snapshots.Combat.WorldBossStatusSnapshot status) => this.OnSend();

    public virtual void SendLightningWarningEvent(ulong connectionId, float x, float y, ulong strikeTick) => this.OnSend();

    public virtual void SendStaminaStatus(ulong connectionId, bool exhausted, uint refusalCount) => this.OnSend();

    public virtual void SendSoakChangedEvent(ulong connectionId, uint milliseconds) => this.OnSend();

    public virtual void SendOpenTraderReply(ulong connectionId, in TraderStockSnapshot stock) => this.OnSend();

    public virtual void SendFurnaceChangedEvent(ulong connectionId, in FurnaceStatusSnapshot status) => this.OnSend();

    public virtual void SendQuickStack(ulong connectionId, int moved) => this.OnSend();

    public virtual void SendNearbyStorageChangedEvent(ulong connectionId, NearbyItemWire[] items) => this.OnSend();

    public virtual void SendChestChangedEvent(ulong connectionId, in ChestStatusSnapshot status) => this.OnSend();

    public virtual void SendPlayerTradeInvitedEvent(ulong connectionId, in PlayerTradeInviteSnapshot invite) => this.OnSend();

    public virtual void SendPetsChangedEvent(ulong connectionId, in Carbon.Abstractions.World.Snapshots.Entities.PetStatusSnapshot status) => this.OnSend();

    public virtual void SendDuelChangedEvent(ulong connectionId, in DuelStatusSnapshot status) => this.OnSend();

    public virtual void SendPlayerTradeChangedEvent(ulong connectionId, in PlayerTradeStatusSnapshot status) => this.OnSend();

    public virtual void SendChatMessageEvent(ReadOnlySpan<ulong> recipientConnectionIds, ChatChannel channel, ulong senderId, string senderName, string text, bool isOutgoing) => this.OnSend();

    public virtual void SendSystemNoticeEvent(ReadOnlySpan<ulong> recipientConnectionIds, SystemNoticeKind kind, string[] args, uint noticeId) => this.OnSend();

    public virtual void SendSeasonChangedEvent(ulong connectionId, SeasonKind season, long endsAtUnixSeconds) => this.OnSend();

    public virtual void SendChatSettingsChangedEvent(ulong connectionId, ushort worldFeeDiamonds) => this.OnSend();

    public virtual void SendBlockedListChangedEvent(ulong connectionId, string[] names) => this.OnSend();

    public virtual void SendActionRefused(ulong connectionId, ushort requestOpCode, OpStatus status) => this.OnSend();

    public virtual void SendPlayerDiedEvent(ulong connectionId, in PlayerDeathSnapshot death) => this.OnSend();

    public virtual void SendPlayerOxygen(ulong connectionId, in PlayerOxygenSnapshot oxygen) => this.OnSend();

    public virtual void SendCodexStatus(ulong connectionId, in Carbon.Abstractions.World.Codex.WorldCodexOutcome snapshot) => this.OnSend();

    public virtual void SendCodexProgress(ulong connectionId, Carbon.Contracts.Adventures.Codex.CodexProgressKind kind, ushort targetId, uint newCount, ushort[] unlockedDropItemIds) => this.OnSend();

    public virtual void SendEnhancementAnnouncedEvent(ReadOnlySpan<ulong> recipientConnectionIds, string playerName, ushort itemId, EnhancementOutcome outcome, byte level) => this.OnSend();

    public virtual void SendCommandTree(ulong connectionId, string[] entries) => this.OnSend();

    public virtual void SendCommandFeedbackEvent(ulong connectionId, CommandFeedbackCode code, bool isError, string[] args) => this.OnSend();

    public virtual void SendWorldEnvironment(ulong connectionId, in WorldEnvironmentSnapshot environment) => this.OnSend();

    public virtual void SendWorldZoneTransferredEvent(ulong connectionId, in WorldTransferOutcome transfer) => this.OnSend();

    /// <summary>Hears every message that no override takes.</summary>
    protected virtual void OnSend()
    {
    }
}
