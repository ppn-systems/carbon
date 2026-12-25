// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps;
using Carbon.Contracts.Items;
using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Social;
using Carbon.Progression.Characters;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Abstractions.World.Sinks;
using Carbon.Abstractions.World.Commerce;
using Carbon.Progression.Skills;
using Carbon.Progression.Serialization;

namespace Carbon.Host.Tests;

/// <summary>The sink of most world tests: it keeps what the world sent, by kind.</summary>
internal sealed class RecordingOutboundSink : IWorldOutboundSink
{
    public List<(ulong ConnectionId, EntitySpawnSnapshot Snapshot)> Spawns { get; } = [];
    public List<string> DispatchOrder { get; } = [];

    /// <summary>Every spawn and despawn in the order it was sent.</summary>
    public List<(ulong ConnectionId, ulong NetworkId, bool IsSpawn)> Visibility { get; } = [];

    public List<(ulong ConnectionId, ulong NetworkId)> Despawns { get; } = [];
    public List<(ulong ConnectionId, uint LastProcessedClientTick)> DeltaBatches { get; } = [];
    public List<(int TileX, int TileY, byte StructureType, byte DoorState)> StructureChanges { get; } = [];

    /// <summary>Gets who each of <see cref="StructureChanges"/> was sent to, in the same order.</summary>
    public List<ulong[]> StructureChangeRecipients { get; } = [];
    public List<(ulong AttackerNetworkId, ulong DefenderNetworkId, float Damage, bool IsKilled)> CombatHits { get; } = [];
    public List<(ulong ConnectionId, ushort SlotIndex, uint ItemId, int Quantity)> SlotChanges { get; } = [];
    public List<(ulong EntityNetworkId, ushort ChestId, ushort WeaponId, ulong Power)> EquipmentChanges { get; } = [];

    public List<(ulong[] Recipients, ulong EntityNetworkId, float MaxHealth)> MaxHealthChanges { get; } = [];

    public List<(ulong EntityNetworkId, ArmorVfxSnapshot ArmorFx)> ArmorFxChanges { get; } = [];
    public List<(ulong ConnectionId, ulong Power, ulong Potential, float Defense, ushort VitPoints, byte Skill1Rank)> StatsSyncs { get; } = [];
    public List<(ulong CasterNetworkId, byte AbilitySlot)> SkillCasts { get; } = [];

    public List<(ulong[] Recipients, ulong NetworkId, PlayerAct Act, ushort ItemId, float AimX, float AimY)> PlayerActs { get; } = [];
    public List<(ulong ConnectionId, AttackPhaseSnapshot Snapshot)> AttackPhases { get; } = [];
    public Dictionary<ulong, PlayerStatsSnapshot> LatestStats { get; } = [];
    public List<(ulong ConnectionId, long Gold, long Diamonds, ulong Sequence)> WalletSyncs { get; } = [];
    public List<(ulong[] Recipients, string PlayerName, ushort ItemId, EnhancementOutcome Outcome, byte Level)> Announcements { get; } = [];

    public void SendEnhancementAnnouncement(ReadOnlySpan<ulong> recipientConnectionIds, string playerName, ushort itemId, EnhancementOutcome outcome, byte level) =>
        this.Announcements.Add((recipientConnectionIds.ToArray(), playerName, itemId, outcome, level));

    public void SendWalletSync(ulong connectionId, long gold, long diamonds, ulong sequence) =>
        this.WalletSyncs.Add((connectionId, gold, diamonds, sequence));

    public List<(ulong ConnectionId, TraderStockSnapshot Stock)> TraderStocks { get; } = [];

    public List<(ulong ConnectionId, FurnaceStatusSnapshot Status)> FurnaceStatuses { get; } = [];

    public void SendFurnaceStatus(ulong connectionId, in FurnaceStatusSnapshot status) => this.FurnaceStatuses.Add((connectionId, status));

    public List<(ulong ConnectionId, int Moved)> QuickStacks { get; } = [];

    public List<(ulong ConnectionId, ushort[] ItemIds, int[] Totals)> NearbyStorages { get; } = [];

    public void SendQuickStack(ulong connectionId, int moved) => this.QuickStacks.Add((connectionId, moved));

    public void SendNearbyStorage(ulong connectionId, ushort[] itemIds, int[] totals) => this.NearbyStorages.Add((connectionId, itemIds, totals));

    public List<(ulong ConnectionId, ChestStatusSnapshot Status)> ChestStatuses { get; } = [];

    public void SendChestStatus(ulong connectionId, in ChestStatusSnapshot status) => this.ChestStatuses.Add((connectionId, status));

    public List<(ulong ConnectionId, PlayerTradeInviteSnapshot Invite)> PlayerTradeInvites { get; } = [];

    public List<(ulong ConnectionId, PlayerTradeStatusSnapshot Status)> PlayerTradeStatuses { get; } = [];

    public void SendPlayerTradeInvite(ulong connectionId, in PlayerTradeInviteSnapshot invite) => this.PlayerTradeInvites.Add((connectionId, invite));

    public List<(ulong ConnectionId, DuelStatusSnapshot Status)> DuelStatuses { get; } = [];

    public List<(ulong ConnectionId, Carbon.Abstractions.World.Snapshots.PetStatusSnapshot Status)> PetStatuses { get; } = [];

    public void SendPetStatus(ulong connectionId, in Carbon.Abstractions.World.Snapshots.PetStatusSnapshot status) => this.PetStatuses.Add((connectionId, status));

    public void SendDuelStatus(ulong connectionId, in DuelStatusSnapshot status) => this.DuelStatuses.Add((connectionId, status));

    public void SendPlayerTradeStatus(ulong connectionId, in PlayerTradeStatusSnapshot status) => this.PlayerTradeStatuses.Add((connectionId, status));

    public List<(ulong[] Recipients, SystemNoticeKind Kind, string[] Args)> SystemNotices { get; } = [];

    public void SendChatMessage(ReadOnlySpan<ulong> recipientConnectionIds, ChatChannel channel, ulong senderId, string senderName, string text, ulong serverTick, bool isOutgoing)
    {
    }

    public void SendSystemNotice(ReadOnlySpan<ulong> recipientConnectionIds, SystemNoticeKind kind, string[] args, uint noticeId, ulong serverTick) =>
        this.SystemNotices.Add((recipientConnectionIds.ToArray(), kind, args));

    public List<(ulong Connection, SeasonKind Season, long EndsAt)> SeasonStatuses { get; } = [];

    public void SendSeasonStatus(ulong connectionId, SeasonKind season, long endsAtUnixSeconds) =>
        this.SeasonStatuses.Add((connectionId, season, endsAtUnixSeconds));

    public void SendChatSettings(ulong connectionId, ushort worldFeeDiamonds)
    {
    }

    public void SendBlockedList(ulong connectionId, string[] names)
    {
    }

    public void SendTraderStock(ulong connectionId, in TraderStockSnapshot stock) =>
        this.TraderStocks.Add((connectionId, stock with
        {
            ItemIds = stock.ItemIds.ToArray(),
            UnitPrices = stock.UnitPrices.ToArray(),
            Stocked = stock.Stocked.ToArray(),
            Remaining = stock.Remaining.ToArray(),
            SellItemIds = stock.SellItemIds.ToArray(),
            SellPrices = stock.SellPrices.ToArray(),
        }));

    public List<(ulong ConnectionId, ushort RequestOpCode, OpStatus Status)> ActionRefusals { get; } = [];

    public void SendActionRefused(ulong connectionId, ushort requestOpCode, OpStatus status) =>
        this.ActionRefusals.Add((connectionId, requestOpCode, status));

    public List<(ulong ConnectionId, PlayerDeathSnapshot Death)> PlayerDeaths { get; } = [];

    public void SendPlayerDeath(ulong connectionId, in PlayerDeathSnapshot death) =>
        this.PlayerDeaths.Add((connectionId, death));

    public List<(ulong ConnectionId, PlayerNeedsSnapshot Needs)> NeedsSyncs { get; } = [];
    public List<(ulong ConnectionId, ushort SlotIndex, uint ItemId, float FreshnessSeconds)> SlotFreshness { get; } = [];

    public void SendEntitySpawn(ulong connectionId, in EntitySpawnSnapshot spawn)
    {
        this.Spawns.Add((connectionId, spawn));
        this.Visibility.Add((connectionId, spawn.NetworkId, true));
    }

    public void SendGuildWarStatus(ulong connectionId, in Carbon.Abstractions.World.Snapshots.GuildWarStatusSnapshot status)
    {
    }

    public void SendEntityDespawn(ulong connectionId, ulong networkId)
    {
        this.Despawns.Add((connectionId, networkId));
        this.Visibility.Add((connectionId, networkId, false));
        this.DispatchOrder.Add($"despawn:{networkId}");
    }

    public void SendEntityDeltaBatch(
        ulong connectionId,
        ulong serverTick,
        uint lastProcessedClientTick,
        float selfX,
        float selfY,
        ReadOnlySpan<EntityDeltaEntry> entries)
    {
        this.DeltaBatches.Add((connectionId, lastProcessedClientTick));
        this.SelfPositions[connectionId] = new Vector2(selfX, selfY);
        foreach (EntityDeltaEntry entry in entries)
        {
            this.LastPositions[entry.NetworkId] = new Vector2(entry.PositionX, entry.PositionY);
            this.DeltaEntityIds.Add((connectionId, entry.NetworkId));
            this.LastHealth[entry.NetworkId] = entry.CurrentHealth;
            this.LastVisualEffects[entry.NetworkId] = entry.VisualEffects;
        }
    }

    /// <summary>Gets the visual effects of the last delta of each entity.</summary>
    public Dictionary<ulong, ushort> LastVisualEffects { get; } = [];

    public Dictionary<ulong, float> LastHealth { get; } = [];

    /// <summary>Gets every (recipient, entity) pair delivered in a delta batch, in send order.</summary>
    public List<(ulong ConnectionId, ulong NetworkId)> DeltaEntityIds { get; } = [];

    public Dictionary<ulong, Vector2> LastPositions { get; } = [];

    public Dictionary<ulong, Vector2> SelfPositions { get; } = [];

    public List<(int TileX, int TileY, float Durability)> PropChanges { get; } = [];

    public void SendPropChanged(ReadOnlySpan<ulong> recipientConnectionIds, int tileX, int tileY, float durability, bool isDestroyed, byte growthStage) =>
        this.PropChanges.Add((tileX, tileY, durability));

    public List<(ulong ConnectionId, bool Exhausted, uint RefusalCount)> StaminaStatuses { get; } = [];

    public void SendStaminaStatus(ulong connectionId, bool exhausted, uint refusalCount) =>
        this.StaminaStatuses.Add((connectionId, exhausted, refusalCount));

    public List<(int X, int Y, bool NoRoof, ulong[] Recipients)> RoofMarkChanges { get; } = [];

    public List<(ulong ConnectionId, OpStatus Status)> BuildRefusals { get; } = [];

    public void SendBuildRefusal(ulong connectionId, OpStatus status) => this.BuildRefusals.Add((connectionId, status));

    public void SendStructureChanged(ReadOnlySpan<ulong> recipientConnectionIds, int tileX, int tileY, byte structureType, byte doorState, bool isDamaged, bool noRoof)
    {
        this.StructureChanges.Add((tileX, tileY, structureType, doorState));
        this.StructureChangeRecipients.Add(recipientConnectionIds.ToArray());
        this.StructureDamageChanges.Add((tileX, tileY, structureType, doorState, isDamaged));
        this.RoofMarkChanges.Add((tileX, tileY, noRoof, recipientConnectionIds.ToArray()));
    }

    public List<(int TileX, int TileY, byte StructureType, byte DoorState, bool IsDamaged)> StructureDamageChanges { get; } = [];

    public List<(int TileX, int TileY, byte Stage, float Progress, bool IsDeconstruction)> ConstructionChanges { get; } = [];

    public void SendConstructionChanged(
        ReadOnlySpan<ulong> recipientConnectionIds,
        int tileX,
        int tileY,
        byte structureType,
        byte rotation,
        byte stage,
        byte size,
        float progress,
        bool isDeconstruction) =>
        this.ConstructionChanges.Add((tileX, tileY, stage, progress, isDeconstruction));

    public void SendCombatHit(ReadOnlySpan<ulong> recipientConnectionIds, ulong attackerNetworkId, ulong defenderNetworkId, float damage, float remainingHealth, bool isCritical, bool isKilled)
    {
        this.CombatHits.Add((attackerNetworkId, defenderNetworkId, damage, isKilled));
        this.DispatchOrder.Add($"hit:{defenderNetworkId}");
    }

    public List<(ulong ConnectionId, DurabilityAlertKind Kind, uint ItemId, byte UpgradeLevel)> DurabilityAlerts { get; } = [];

    public void SendItemDurabilityAlert(ulong connectionId, DurabilityAlertKind kind, uint itemId, byte upgradeLevel) =>
        this.DurabilityAlerts.Add((connectionId, kind, itemId, upgradeLevel));

    public List<(ulong ConnectionId, FishingPhase Phase, int TileX, int TileY, uint ItemId)> FishingStatuses { get; } = [];

    public List<(ulong ConnectionId, TowerStatusSnapshot Status)> TowerStatuses { get; } = [];

    public List<(ulong ConnectionId, RiftStatusSnapshot Status)> RiftStatuses { get; } = [];
    public void SendRiftStatus(ulong connectionId, in RiftStatusSnapshot status) => this.RiftStatuses.Add((connectionId, status));
    public void SendTowerStatus(ulong connectionId, in TowerStatusSnapshot status) =>
        this.TowerStatuses.Add((connectionId, status));
    public List<(ulong ConnectionId, DefenceSnapshot Status)> DefenceStatuses { get; } = [];

    public void SendDefenceStatus(ulong connectionId, in DefenceSnapshot status) => this.DefenceStatuses.Add((connectionId, status));

    public List<(ulong ConnectionId, float X, float Y, ulong StrikeTick)> LightningWarnings { get; } = [];

    public List<(ulong ConnectionId, Carbon.Abstractions.World.Snapshots.WorldBossStatusSnapshot Status)> WorldBossStatuses { get; } = [];

    public void SendWorldBossStatus(ulong connectionId, in Carbon.Abstractions.World.Snapshots.WorldBossStatusSnapshot status) =>
        this.WorldBossStatuses.Add((connectionId, status));

    public void SendLightningWarning(ulong connectionId, float x, float y, ulong strikeTick) =>
        this.LightningWarnings.Add((connectionId, x, y, strikeTick));

    public List<(ulong ConnectionId, CharacterQuest Quest)> QuestStatuses { get; } = [];

    public List<(ulong ConnectionId, ShrinePhase Phase, ushort BlessingId, int[] TileXs, int[] TileYs)> ShrineStatuses { get; } = [];

    public void SendShrineStatus(ulong connectionId, ShrinePhase phase, ushort blessingId, int[] tileXs, int[] tileYs) =>
        this.ShrineStatuses.Add((connectionId, phase, blessingId, tileXs, tileYs));

    public void SendQuestStatus(ulong connectionId, CharacterQuest quest) => this.QuestStatuses.Add((connectionId, quest));

    public void SendFishingStatus(ulong connectionId, FishingPhase phase, int tileX, int tileY, uint itemId) =>
        this.FishingStatuses.Add((connectionId, phase, tileX, tileY, itemId));

    public List<(ulong ConnectionId, TreasureEvent Event, byte Tier, int CentreX, int CentreY, ushort Radius)> TreasureStatuses { get; } = [];

    public void SendFarmPlot(ReadOnlySpan<ulong> recipientConnectionIds, Carbon.Abstractions.World.Snapshots.FarmPlotSnapshot plot)
    {
    }

    public void SendTreasureStatus(ulong connectionId, TreasureEvent treasureEvent, byte tier, int centreX, int centreY, ushort radiusTiles) =>
        this.TreasureStatuses.Add((connectionId, treasureEvent, tier, centreX, centreY, radiusTiles));

    public void SendInventorySlotChanged(ulong connectionId, ushort slotIndex, uint itemId, int quantity, float durability, byte upgradeLevel = 0, float freshnessSeconds = 0f, ulong enchantLines = 0UL, byte enchantCount = 0, ushort sockets = 0)
    {
        this.SlotChanges.Add((connectionId, slotIndex, itemId, quantity));
        this.SlotFreshness.Add((connectionId, slotIndex, itemId, freshnessSeconds));
    }

    public void SendEntityEquipmentChanged(ReadOnlySpan<ulong> recipientConnectionIds, ulong entityNetworkId, ushort headId, ushort chestId, ushort legsId, ushort feetId, ushort weaponId, byte weaponUpgrade, ulong power, float maxHealth = 0f, byte weaponEnchantLines = 0, ArmorVfxSnapshot armorFx = default)
    {
        this.EquipmentChanges.Add((entityNetworkId, chestId, weaponId, power));
        this.MaxHealthChanges.Add((recipientConnectionIds.ToArray(), entityNetworkId, maxHealth));
        this.ArmorFxChanges.Add((entityNetworkId, armorFx));
    }

    public void SendPlayerStatsSync(ulong connectionId, in PlayerStatsSnapshot snapshot, ReadOnlySpan<CooldownEntry> cooldowns = default)
    {
        this.LatestStats[connectionId] = snapshot;
        this.NeedsSyncs.Add((connectionId, snapshot.Needs));
        CharacterProgressionState prog = new();
        _ = CharacterProgressionBinaryCodec.TryDeserializeInto(snapshot.ProgressionBlob.Span, prog);
        this.StatsSyncs.Add((
            connectionId,
            snapshot.Power,
            snapshot.Potential,
            snapshot.Defense,
            (ushort)prog.GetAttribute(PrimaryAttributeId.MaxHealth),
            prog.GetSkillRank(SkillCatalog.WhirlwindId)));
    }

    public void SendPlayerActed(ReadOnlySpan<ulong> recipientConnectionIds, ulong networkId, PlayerAct act, ushort itemId, float aimX, float aimY)
    {
        this.PlayerActs.Add((recipientConnectionIds.ToArray(), networkId, act, itemId, aimX, aimY));
        this.DispatchOrder.Add($"act:{networkId}");
    }

    public void SendSkillCastBroadcast(ReadOnlySpan<ulong> recipientConnectionIds, ulong casterNetworkId, byte abilitySlot, float aimX, float aimY)
    {
        this.SkillCasts.Add((casterNetworkId, abilitySlot));
        this.DispatchOrder.Add($"cast:{casterNetworkId}");
    }

    public void SendEntityAttackPhase(ReadOnlySpan<ulong> recipientConnectionIds, in AttackPhaseSnapshot snapshot)
    {
        for (int i = 0; i < recipientConnectionIds.Length; i++)
        {
            this.AttackPhases.Add((recipientConnectionIds[i], snapshot));
        }
    }

    public void SendStatusEffects(ulong connectionId, ReadOnlySpan<StatusEffectEntry> entries)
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

    public void SendCommandTree(ulong connectionId, string[] entries)
    {
    }

    public void SendCommandFeedback(ulong connectionId, CommandFeedbackCode code, bool isError, string[] args, ulong serverTick)
    {
    }

    public List<(ulong ConnectionId, WorldEnvironmentSnapshot Environment)> EnvironmentSyncs { get; } = [];

    public void SendWorldEnvironment(ulong connectionId, in WorldEnvironmentSnapshot environment) =>
        this.EnvironmentSyncs.Add((connectionId, environment));

    public List<(ulong ConnectionId, WorldTransferOutcome Transfer)> ZoneTransfers { get; } = [];

    public void SendWorldZoneTransfer(ulong connectionId, in WorldTransferOutcome transfer) =>
        this.ZoneTransfers.Add((connectionId, transfer));
}
