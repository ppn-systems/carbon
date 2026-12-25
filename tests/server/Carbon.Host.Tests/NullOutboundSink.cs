// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities;
using Carbon.Contracts.Maps;
using Carbon.Abstractions.Persistence;
using Carbon.Contracts.Items;
using System;
using Carbon.Abstractions.World;
using Carbon.Contracts.Common;
using Carbon.Contracts.Social;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Abstractions.World.Sinks;
using Carbon.Abstractions.World.Commerce;

namespace Carbon.Host.Tests;

/// <summary>An outbound sink that drops every message without allocating, for tick cost measurements.</summary>
internal sealed class NullOutboundSink : IWorldOutboundSink
{
    public void SendEntitySpawn(ulong connectionId, in EntitySpawnSnapshot spawn)
    {
    }

    public void SendGuildWarStatus(ulong connectionId, in GuildWarStatusSnapshot status)
    {
    }

    public void SendEntityDespawn(ulong connectionId, ulong networkId)
    {
    }

    public void SendEntityDeltaBatch(ulong connectionId, ulong serverTick, uint lastProcessedClientTick, float selfX, float selfY, ReadOnlySpan<EntityDeltaEntry> entries)
    {
    }

    public void SendPropChanged(ReadOnlySpan<ulong> recipientConnectionIds, int tileX, int tileY, float durability, bool isDestroyed, byte growthStage)
    {
    }

    public void SendBuildRefusal(ulong connectionId, OpStatus status)
    {
    }

    public void SendStructureChanged(ReadOnlySpan<ulong> recipientConnectionIds, int tileX, int tileY, byte structureType, byte doorState, bool isDamaged, bool noRoof)
    {
    }

    public void SendConstructionChanged(ReadOnlySpan<ulong> recipientConnectionIds, int tileX, int tileY, byte structureType, byte rotation, byte stage, byte size, float progress, bool isDeconstruction)
    {
    }

    public void SendCombatHit(ReadOnlySpan<ulong> recipientConnectionIds, ulong attackerNetworkId, ulong defenderNetworkId, float damage, float remainingHealth, bool isCritical, bool isKilled)
    {
    }

    public void SendInventorySlotChanged(ulong connectionId, ushort slotIndex, uint itemId, int quantity, float durability, byte upgradeLevel = 0, float freshnessSeconds = 0f, ulong enchantLines = 0UL, byte enchantCount = 0, ushort sockets = 0)
    {
    }

    public void SendEntityEquipmentChanged(ReadOnlySpan<ulong> recipientConnectionIds, ulong entityNetworkId, ushort headId, ushort chestId, ushort legsId, ushort feetId, ushort weaponId, byte weaponUpgrade, ulong power, float maxHealth = 0f, byte weaponEnchantLines = 0, ArmorVfxSnapshot armorFx = default)
    {
    }

    public void SendPlayerStatsSync(ulong connectionId, in PlayerStatsSnapshot snapshot, ReadOnlySpan<CooldownEntry> cooldowns = default)
    {
    }

    public void SendWalletSync(ulong connectionId, long gold, long diamonds, ulong sequence)
    {
    }

    public void SendPlayerActed(ReadOnlySpan<ulong> recipientConnectionIds, ulong networkId, PlayerAct act, ushort itemId, float aimX, float aimY)
    {
    }

    public void SendSkillCastBroadcast(ReadOnlySpan<ulong> recipientConnectionIds, ulong casterNetworkId, byte abilitySlot, float aimX, float aimY)
    {
    }

    public void SendEntityAttackPhase(ReadOnlySpan<ulong> recipientConnectionIds, in AttackPhaseSnapshot snapshot)
    {
    }

    public void SendStatusEffects(ulong connectionId, ReadOnlySpan<StatusEffectEntry> entries)
    {
    }

    public void SendItemDurabilityAlert(ulong connectionId, DurabilityAlertKind kind, uint itemId, byte upgradeLevel)
    {
    }

    public void SendDefenceStatus(ulong connectionId, in DefenceSnapshot status)
    {
    }

    public void SendFarmPlot(ReadOnlySpan<ulong> recipientConnectionIds, Carbon.Abstractions.World.Snapshots.FarmPlotSnapshot plot)
    {
    }

    public void SendShrineStatus(ulong connectionId, ShrinePhase phase, ushort blessingId, int[] tileXs, int[] tileYs)
    {
    }

    public void SendQuestStatus(ulong connectionId, CharacterQuest quest)
    {
    }

    public void SendFishingStatus(ulong connectionId, FishingPhase phase, int tileX, int tileY, uint itemId)
    {
    }

    public void SendRiftStatus(ulong connectionId, in RiftStatusSnapshot status)
    {
    }

    public void SendTowerStatus(ulong connectionId, in TowerStatusSnapshot status)
    {
    }

    public void SendWorldBossStatus(ulong connectionId, in Carbon.Abstractions.World.Snapshots.WorldBossStatusSnapshot status)
    {
    }

    public void SendLightningWarning(ulong connectionId, float x, float y, ulong strikeTick)
    {
    }

    public void SendStaminaStatus(ulong connectionId, bool exhausted, uint refusalCount)
    {
    }

    public void SendTraderStock(ulong connectionId, in TraderStockSnapshot stock)
    {
    }

    public void SendFurnaceStatus(ulong connectionId, in FurnaceStatusSnapshot status)
    {
    }

    public void SendQuickStack(ulong connectionId, int moved)
    {
    }

    public void SendNearbyStorage(ulong connectionId, ushort[] itemIds, int[] totals)
    {
    }

    public void SendChestStatus(ulong connectionId, in ChestStatusSnapshot status)
    {
    }

    public void SendPlayerTradeInvite(ulong connectionId, in PlayerTradeInviteSnapshot invite)
    {
    }

    public void SendPetStatus(ulong connectionId, in Carbon.Abstractions.World.Snapshots.PetStatusSnapshot status)
    {
    }

    public void SendDuelStatus(ulong connectionId, in DuelStatusSnapshot status)
    {
    }

    public void SendPlayerTradeStatus(ulong connectionId, in PlayerTradeStatusSnapshot status)
    {
    }

    public void SendChatMessage(ReadOnlySpan<ulong> recipientConnectionIds, ChatChannel channel, ulong senderId, string senderName, string text, ulong serverTick, bool isOutgoing)
    {
    }

    public void SendSystemNotice(ReadOnlySpan<ulong> recipientConnectionIds, SystemNoticeKind kind, string[] args, uint noticeId, ulong serverTick)
    {
    }

    public void SendSeasonStatus(ulong connectionId, SeasonKind season, long endsAtUnixSeconds)
    {
    }

    public void SendChatSettings(ulong connectionId, ushort worldFeeDiamonds)
    {
    }

    public void SendBlockedList(ulong connectionId, string[] names)
    {
    }

    public void SendActionRefused(ulong connectionId, ushort requestOpCode, OpStatus status)
    {
    }

    public void SendPlayerDeath(ulong connectionId, in PlayerDeathSnapshot death)
    {
    }

    public void SendPlayerOxygen(ulong connectionId, in PlayerOxygenSnapshot oxygen)
    {
    }

    public void SendCodexStatus(ulong connectionId, in Carbon.Abstractions.World.Codex.WorldCodexOutcome snapshot)
    {
    }

    public void SendCodexProgress(ulong connectionId, Carbon.Contracts.Items.CodexProgressKind kind, ushort targetId, uint newCount, ushort[] unlockedDropItemIds)
    {
    }

    public void SendEnhancementAnnouncement(ReadOnlySpan<ulong> recipientConnectionIds, string playerName, ushort itemId, EnhancementOutcome outcome, byte level)
    {
    }

    public void SendCommandTree(ulong connectionId, string[] entries)
    {
    }

    public void SendCommandFeedback(ulong connectionId, CommandFeedbackCode code, bool isError, string[] args, ulong serverTick)
    {
    }

    public void SendWorldEnvironment(ulong connectionId, in WorldEnvironmentSnapshot environment)
    {
    }

    public void SendWorldZoneTransfer(ulong connectionId, in WorldTransferOutcome transfer)
    {
    }
}
