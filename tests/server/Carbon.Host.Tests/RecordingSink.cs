// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Items.Bags;
using Carbon.Abstractions.World.Commerce.Trading;
using Carbon.Abstractions.World.Snapshots.Combat;
using Carbon.Abstractions.World.Snapshots.Entities;
using Carbon.Abstractions.World.Snapshots.Environment;
using Carbon.Abstractions.World.Snapshots.Player;
using Carbon.Abstractions.World.Travel;
using Carbon.Contracts.Adventures.Fishing;
using Carbon.Contracts.Adventures.Treasure;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Items;
using Carbon.Contracts.Common.Seasons;
using Carbon.Contracts.Entities.Growth;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Items.Forge;
using Carbon.Contracts.Items.Inventory;
using Carbon.Contracts.Items.Storage;
using Carbon.Contracts.Maps.Days;
using Carbon.Contracts.Maps.Shrines;
using Carbon.Contracts.Maps.Travel;
using Carbon.Contracts.Social.Notices;
using Carbon.Progression.Characters;
using Carbon.Progression.Quests;
using Carbon.Progression.Skills;
using Carbon.Simulation.Fishing;
using Carbon.Testing;

namespace Carbon.Host.Tests;

/// <summary>The sink of most world tests: it keeps what the world sent, by kind.</summary>
internal sealed class RecordingSink : TestSinks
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

    public override void SendEnhancementAnnouncedEvent(ReadOnlySpan<ulong> recipientConnectionIds, string playerName, ushort itemId, EnhancementOutcome outcome, byte level) =>
        this.Announcements.Add((recipientConnectionIds.ToArray(), playerName, itemId, outcome, level));

    public override void SendWalletChangedEvent(ulong connectionId, long gold, long diamonds, ulong sequence) =>
        this.WalletSyncs.Add((connectionId, gold, diamonds, sequence));

    public List<(ulong ConnectionId, TraderStockSnapshot Stock)> TraderStocks { get; } = [];

    public List<(ulong ConnectionId, FurnaceStatusSnapshot Status)> FurnaceStatuses { get; } = [];

    public override void SendFurnaceChangedEvent(ulong connectionId, in FurnaceStatusSnapshot status) => this.FurnaceStatuses.Add((connectionId, status));

    public List<(ulong ConnectionId, int Moved)> QuickStacks { get; } = [];

    /// <summary>Gets the soaks told, in milliseconds; zero calls one off or ends it.</summary>
    public List<uint> Soaks { get; } = [];

    public override void SendSoakChangedEvent(ulong connectionId, uint milliseconds) => this.Soaks.Add(milliseconds);

    public List<(ulong ConnectionId, NearbyItemWire[] Items)> NearbyStorages { get; } = [];

    public override void SendQuickStack(ulong connectionId, int moved) => this.QuickStacks.Add((connectionId, moved));

    public override void SendNearbyStorageChangedEvent(ulong connectionId, NearbyItemWire[] items) => this.NearbyStorages.Add((connectionId, items));

    public List<(ulong ConnectionId, ChestStatusSnapshot Status)> ChestStatuses { get; } = [];

    public override void SendChestChangedEvent(ulong connectionId, in ChestStatusSnapshot status)
    {
        this.ChestStatuses.Add((connectionId, status));
        this.DispatchOrder.Add($"chest:{connectionId}");
    }

    public List<(ulong ConnectionId, PlayerTradeInviteSnapshot Invite)> PlayerTradeInvites { get; } = [];

    public List<(ulong ConnectionId, PlayerTradeStatusSnapshot Status)> PlayerTradeStatuses { get; } = [];

    public override void SendPlayerTradeInvitedEvent(ulong connectionId, in PlayerTradeInviteSnapshot invite) => this.PlayerTradeInvites.Add((connectionId, invite));

    public List<(ulong ConnectionId, DuelStatusSnapshot Status)> DuelStatuses { get; } = [];

    public List<(ulong ConnectionId, Carbon.Abstractions.World.Snapshots.Entities.PetStatusSnapshot Status)> PetStatuses { get; } = [];

    public override void SendPetsChangedEvent(ulong connectionId, in Carbon.Abstractions.World.Snapshots.Entities.PetStatusSnapshot status) => this.PetStatuses.Add((connectionId, status));

    public override void SendDuelChangedEvent(ulong connectionId, in DuelStatusSnapshot status) => this.DuelStatuses.Add((connectionId, status));

    public override void SendPlayerTradeChangedEvent(ulong connectionId, in PlayerTradeStatusSnapshot status) => this.PlayerTradeStatuses.Add((connectionId, status));

    public List<(ulong[] Recipients, SystemNoticeKind Kind, string[] Args)> SystemNotices { get; } = [];

    public override void SendSystemNoticeEvent(ReadOnlySpan<ulong> recipientConnectionIds, SystemNoticeKind kind, string[] args, uint noticeId) =>
        this.SystemNotices.Add((recipientConnectionIds.ToArray(), kind, args));

    public List<(ulong Connection, SeasonKind Season, long EndsAt)> SeasonStatuses { get; } = [];

    public override void SendSeasonChangedEvent(ulong connectionId, SeasonKind season, long endsAtUnixSeconds) =>
        this.SeasonStatuses.Add((connectionId, season, endsAtUnixSeconds));

    public override void SendOpenTraderReply(ulong connectionId, in TraderStockSnapshot stock) =>
        this.TraderStocks.Add((connectionId, stock with
        {
            ItemIds = stock.ItemIds.ToArray(),
            UnitPrices = stock.UnitPrices.ToArray(),
            Remaining = stock.Remaining.ToArray(),
            SellItemIds = stock.SellItemIds.ToArray(),
            SellPrices = stock.SellPrices.ToArray(),
        }));

    public List<(ulong ConnectionId, ushort RequestOpCode, OpStatus Status)> ActionRefusals { get; } = [];

    public override void SendActionRefused(ulong connectionId, ushort requestOpCode, OpStatus status) =>
        this.ActionRefusals.Add((connectionId, requestOpCode, status));

    public List<(ulong ConnectionId, JourneyPhase Phase, JourneyKind Kind, JourneyStop Reason, uint Milliseconds)> Journeys { get; } = [];

    public override void SendJourneyChangedEvent(ulong connectionId, JourneyPhase phase, JourneyKind kind, JourneyStop reason, JourneyGoal goal, ulong goalId, uint milliseconds) =>
        this.Journeys.Add((connectionId, phase, kind, reason, milliseconds));

    public List<(ulong ConnectionId, NightSleepState State)> NightSleeps { get; } = [];

    public override void SendNightSleepChangedEvent(ulong connectionId, NightSleepState state) => this.NightSleeps.Add((connectionId, state));

    public List<(ulong ConnectionId, PlayerDeathSnapshot Death)> PlayerDeaths { get; } = [];

    public override void SendPlayerDiedEvent(ulong connectionId, in PlayerDeathSnapshot death) =>
        this.PlayerDeaths.Add((connectionId, death));

    public List<(ulong ConnectionId, PlayerNeedsSnapshot Needs)> NeedsSyncs { get; } = [];
    public List<(ulong ConnectionId, ushort SlotIndex, uint ItemId, float FreshnessSeconds)> SlotFreshness { get; } = [];

    public override void SendEntityEnteredViewEvent(ulong connectionId, in EntitySpawnSnapshot spawn)
    {
        this.Spawns.Add((connectionId, spawn));
        this.Visibility.Add((connectionId, spawn.NetworkId, true));
    }

    public override void SendEntityLeftViewEvent(ulong connectionId, ulong networkId)
    {
        this.Despawns.Add((connectionId, networkId));
        this.Visibility.Add((connectionId, networkId, false));
        this.DispatchOrder.Add($"despawn:{networkId}");
    }

    public override void SendEntityDeltaBatchEvent(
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

    public override void SendPropChanged(ReadOnlySpan<ulong> recipientConnectionIds, int tileX, int tileY, float durability, bool isDestroyed, byte growthStage) =>
        this.PropChanges.Add((tileX, tileY, durability));

    public List<(ulong ConnectionId, bool Exhausted, uint RefusalCount)> StaminaStatuses { get; } = [];

    public override void SendStaminaStatus(ulong connectionId, bool exhausted, uint refusalCount) =>
        this.StaminaStatuses.Add((connectionId, exhausted, refusalCount));

    public List<(int X, int Y, bool NoRoof, ulong[] Recipients)> RoofMarkChanges { get; } = [];

    public List<(ulong ConnectionId, OpStatus Status)> BuildRefusals { get; } = [];

    public override void SendBuildRefusal(ulong connectionId, OpStatus status) => this.BuildRefusals.Add((connectionId, status));

    public override void SendStructureChanged(ReadOnlySpan<ulong> recipientConnectionIds, int tileX, int tileY, byte structureType, byte doorState, bool isDamaged, bool noRoof)
    {
        this.StructureChanges.Add((tileX, tileY, structureType, doorState));
        this.StructureChangeRecipients.Add(recipientConnectionIds.ToArray());
        this.StructureDamageChanges.Add((tileX, tileY, structureType, doorState, isDamaged));
        this.RoofMarkChanges.Add((tileX, tileY, noRoof, recipientConnectionIds.ToArray()));
    }

    public List<(int TileX, int TileY, byte StructureType, byte DoorState, bool IsDamaged)> StructureDamageChanges { get; } = [];

    public List<(int TileX, int TileY, byte Stage, float Progress, bool IsDeconstruction)> ConstructionChanges { get; } = [];

    public override void SendConstructionChanged(ReadOnlySpan<ulong> recipientConnectionIds, in ConstructionSnapshot construction) =>
        this.ConstructionChanges.Add(
            (construction.TileX, construction.TileY, construction.Stage, construction.Progress, construction.IsDeconstruction));

    public override void SendCombatHitEvent(ReadOnlySpan<ulong> recipientConnectionIds, in CombatHitSnapshot hit)
    {
        this.CombatHits.Add((hit.AttackerNetworkId, hit.DefenderNetworkId, hit.Damage, hit.IsKilled));
        this.DispatchOrder.Add($"hit:{hit.DefenderNetworkId}");
    }

    public List<(ulong ConnectionId, DurabilityAlertKind Kind, uint ItemId, byte UpgradeLevel)> DurabilityAlerts { get; } = [];

    public override void SendItemDurabilityAlertEvent(ulong connectionId, DurabilityAlertKind kind, uint itemId, byte upgradeLevel) =>
        this.DurabilityAlerts.Add((connectionId, kind, itemId, upgradeLevel));

    public List<(ulong ConnectionId, ushort BagItemId, ItemBagDropWire[] Drops, ushort[] Passing)> BagOpenings { get; } = [];

    /// <summary>Gets or sets what looks at the world at the moment an opening is sent.</summary>
    public Action<ItemBagDropWire[]>? BagOpeningSent { get; set; }

    public override void SendItemBagOpenedEvent(ulong connectionId, ushort bagItemId, ItemBagDropWire[] drops, ushort[] passing)
    {
        this.BagOpeningSent?.Invoke(drops);
        this.BagOpenings.Add((connectionId, bagItemId, drops, passing));
    }

    public List<(ulong ConnectionId, FishingPhase Phase, int TileX, int TileY, uint ItemId)> FishingStatuses { get; } = [];

    public List<(ulong ConnectionId, TowerStatusSnapshot Status)> TowerStatuses { get; } = [];

    public List<(ulong ConnectionId, RiftStatusSnapshot Status)> RiftStatuses { get; } = [];
    /// <summary>Gets or sets who else hears of each rift state as it goes out, for a transcript.</summary>
    public Action<ulong, RiftStatusSnapshot>? RiftStatusSent { get; set; }

    public override void SendRiftChangedEvent(ulong connectionId, in RiftStatusSnapshot status)
    {
        this.RiftStatuses.Add((connectionId, status));
        this.RiftStatusSent?.Invoke(connectionId, status);
    }
    public override void SendTowerChangedEvent(ulong connectionId, in TowerStatusSnapshot status) =>
        this.TowerStatuses.Add((connectionId, status));
    public List<(ulong ConnectionId, DefenceSnapshot Status)> DefenceStatuses { get; } = [];

    public override void SendDefenceChangedEvent(ulong connectionId, in DefenceSnapshot status) => this.DefenceStatuses.Add((connectionId, status));

    public List<(ulong ConnectionId, float X, float Y, ulong StrikeTick)> LightningWarnings { get; } = [];

    public List<(ulong ConnectionId, Carbon.Abstractions.World.Snapshots.Combat.WorldBossStatusSnapshot Status)> WorldBossStatuses { get; } = [];

    public override void SendWorldBossChangedEvent(ulong connectionId, in Carbon.Abstractions.World.Snapshots.Combat.WorldBossStatusSnapshot status) =>
        this.WorldBossStatuses.Add((connectionId, status));

    public override void SendLightningWarningEvent(ulong connectionId, float x, float y, ulong strikeTick) =>
        this.LightningWarnings.Add((connectionId, x, y, strikeTick));

    public List<(ulong ConnectionId, CharacterQuest Quest)> QuestStatuses { get; } = [];

    public List<(ulong ConnectionId, ShrinePhase Phase, ShrineTileWire[] Used)> ShrineStatuses { get; } = [];

    public override void SendShrineChangedEvent(ulong connectionId, ShrinePhase phase, ShrineTileWire[] used) =>
        this.ShrineStatuses.Add((connectionId, phase, used));

    public override void SendQuestChangedEvent(ulong connectionId, CharacterQuest quest) => this.QuestStatuses.Add((connectionId, quest));

    /// <summary>Gets who was told that a catch was perfect.</summary>
    public List<ulong> PerfectCatches { get; } = [];

    /// <summary>Gets what each caught state said about the weight, the record and the bait.</summary>
    public List<(FishingPhase Phase, uint ItemId, uint Grams, FishSize Size, bool IsRecord, uint BaitId)> CatchDetails { get; } = [];

    public override void SendFishingChangedEvent(ulong connectionId, in FishingStatusSnapshot status)
    {
        this.CatchDetails.Add((status.Phase, status.ItemId, status.Grams, status.Size, status.IsRecord, status.BaitId));
        this.FishingStatuses.Add((connectionId, status.Phase, status.TileX, status.TileY, status.ItemId));
        if (status.IsPerfect)
        {
            this.PerfectCatches.Add(connectionId);
        }
    }

    public List<(ulong ConnectionId, FishFightSetup Setup)> FishFights { get; } = [];

    public override void SendFishFightStartedEvent(ulong connectionId, FishFightSetup setup) => this.FishFights.Add((connectionId, setup));

    public List<(ulong[] Recipients, ulong NetworkId, SeenCast Cast, int TileX, int TileY, ushort ItemId)> AnglersSeen { get; } = [];

    /// <summary>Gets the size told with each of <see cref="AnglersSeen"/>.</summary>
    public List<FishSize> AnglerSizes { get; } = [];

    public override void SendAnglerSeenEvent(ReadOnlySpan<ulong> recipientConnectionIds, ulong networkId, SeenCast cast, int tileX, int tileY, ushort itemId, FishSize size)
    {
        this.AnglersSeen.Add((recipientConnectionIds.ToArray(), networkId, cast, tileX, tileY, itemId));
        this.AnglerSizes.Add(size);
    }

    public List<(ulong ConnectionId, TreasureEvent Event, byte Tier, int CentreX, int CentreY, ushort Radius)> TreasureStatuses { get; } = [];

    public override void SendTreasureChangedEvent(ulong connectionId, TreasureEvent treasureEvent, byte tier, int centreX, int centreY, ushort radiusTiles) =>
        this.TreasureStatuses.Add((connectionId, treasureEvent, tier, centreX, centreY, radiusTiles));

    public override void SendInventorySlotChangedEvent(ulong connectionId, in ItemSlotWire slot)
    {
        this.SlotChanges.Add((connectionId, slot.SlotIndex, slot.Stack.ItemId, slot.Stack.Quantity));
        this.DispatchOrder.Add($"slot:{connectionId}:{slot.SlotIndex}");
        this.SlotFreshness.Add((connectionId, slot.SlotIndex, slot.Stack.ItemId, slot.FreshnessSeconds));
    }

    public override void SendEntityEquipmentChangedEvent(ReadOnlySpan<ulong> recipientConnectionIds, in EquipmentLook look)
    {
        this.EquipmentChanges.Add((look.NetworkId, look.ChestId, look.WeaponId, look.Power));
        this.MaxHealthChanges.Add((recipientConnectionIds.ToArray(), look.NetworkId, look.MaxHealth));
        this.ArmorFxChanges.Add((look.NetworkId, look.ArmorFx));
    }

    public override void SendPlayerStatsChangedEvent(ulong connectionId, in PlayerStatsSnapshot snapshot, ReadOnlySpan<CooldownEntry> cooldowns = default)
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

    public override void SendPlayerActedEvent(ReadOnlySpan<ulong> recipientConnectionIds, ulong networkId, PlayerAct act, ushort itemId, float aimX, float aimY)
    {
        this.PlayerActs.Add((recipientConnectionIds.ToArray(), networkId, act, itemId, aimX, aimY));
        this.DispatchOrder.Add($"act:{networkId}");
    }

    public override void SendSkillCastEvent(ReadOnlySpan<ulong> recipientConnectionIds, ulong casterNetworkId, byte abilitySlot, float aimX, float aimY, byte skillRank)
    {
        this.SkillCasts.Add((casterNetworkId, abilitySlot));
        this.DispatchOrder.Add($"cast:{casterNetworkId}");
    }

    /// <summary>Gets the charges told, with who was told of each.</summary>
    public List<(ulong[] Recipients, Carbon.Abstractions.World.Snapshots.Combat.ChargeLitSnapshot Charge)> ChargesLit { get; } = [];

    public override void SendChargeLitEvent(ReadOnlySpan<ulong> recipientConnectionIds, in Carbon.Abstractions.World.Snapshots.Combat.ChargeLitSnapshot charge) =>
        this.ChargesLit.Add((recipientConnectionIds.ToArray(), charge));

    public override void SendEntityAttackPhaseEvent(ReadOnlySpan<ulong> recipientConnectionIds, in AttackPhaseSnapshot snapshot)
    {
        for (int i = 0; i < recipientConnectionIds.Length; i++)
        {
            this.AttackPhases.Add((recipientConnectionIds[i], snapshot));
        }
    }

    public List<(ulong ConnectionId, WorldEnvironmentSnapshot Environment)> EnvironmentSyncs { get; } = [];

    public override void SendWorldEnvironment(ulong connectionId, in WorldEnvironmentSnapshot environment) =>
        this.EnvironmentSyncs.Add((connectionId, environment));

    public List<(ulong ConnectionId, WorldTransferOutcome Transfer)> ZoneTransfers { get; } = [];

    /// <summary>Gets or sets what happens once a move between worlds is done and is about to be told, such as a fault.</summary>
    public Action<ulong>? ZoneTransferSending { get; set; }

    public override void SendWorldZoneTransferredEvent(ulong connectionId, in WorldTransferOutcome transfer)
    {
        this.ZoneTransfers.Add((connectionId, transfer));
        this.ZoneTransferSending?.Invoke(connectionId);
    }
}
