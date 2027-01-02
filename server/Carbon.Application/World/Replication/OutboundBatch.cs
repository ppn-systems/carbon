// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Carbon.Abstractions.World.Codex;
using Carbon.Abstractions.World.Sinks;
using Carbon.Abstractions.World.Snapshots.Combat;
using Carbon.Abstractions.World.Snapshots.Entities;
using Carbon.Abstractions.World.Snapshots.Environment;
using Carbon.Abstractions.World.Snapshots.Player;
using Carbon.Application.World.Replication.Messages.Combat;
using Carbon.Application.World.Replication.Messages.Inventory;
using Carbon.Application.World.Replication.Messages.Player;
using Carbon.Application.World.Replication.Messages.Scene;
using Carbon.Application.World.Replication.Sending;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps.Days;

namespace Carbon.Application.World.Replication;

/// <summary>
/// One tick's worth of outbound messages: an ordered list of kinds, each of which holds its messages and says how one is
/// sent. Multicast messages store a slice (offset, count) into the recipients; entity deltas store a slice into
/// <see cref="DeltaEntries"/>. All lists are reused across ticks.
/// </summary>
internal sealed class OutboundBatch
{
    private readonly List<IOutboundColumn> _columns = new(64);
    private readonly List<ulong> _recipients;

    // The order of these lines is the order of sending; clients rely on it.
    public OutboundBatch()
    {
        _recipients = this.Carried<ulong>(256);
        this.DeltaEntries = this.Carried<EntityDeltaEntry>(512);
        this.CooldownEntries = this.Carried<CooldownEntry>(64);
        this.StatusEntries = this.Carried<StatusEffectEntry>(64);
        this.TraderItemIds = this.Column<ushort>(32);
        this.TraderUnitPrices = this.Column<int>(32);
        this.TraderRemaining = this.Column<ushort>(32);
        this.TraderSellItemIds = this.Column<ushort>(32);
        this.TraderSellPrices = this.Column<int>(32);

        this.Spawns = this.Kind<OutboundSpawn>(512, BodySends.Spawn);
        // After the spawns: a client must know a figure before it hears how it rests.
        this.Rests = this.Kind<OutboundRest>(16, BodySends.Rest);
        // Casts go before the hits they caused, so a client knows the swing was seen before its hit arrives.
        this.SkillCasts = this.Kind<OutboundSkillCast>(16, BodySends.SkillCast);
        this.PlayerActs = this.Kind<OutboundPlayerAct>(16, BodySends.PlayerAct);
        // A lit charge is told before the hits and the broken rock of its blast can be.
        this.ChargesLit = this.Kind<OutboundChargeLit>(8, BodySends.ChargeLit);
        // Combat hits go before despawns and deltas, so a killing blow updates or removes the defender on clients before
        // the TCP EntityLeftViewEvent arrives, preserving moving monster death animations and hit coordinates.
        this.CombatHits = this.Kind<OutboundCombatHit>(32, BodySends.CombatHit);
        this.Despawns = this.Kind<OutboundDespawn>(512, BodySends.Despawn);
        this.Deltas = this.Kind<OutboundDelta>(64, BodySends.Delta);
        this.SlotChanges = this.Kind<OutboundSlotChange>(32, PlayerSends.SlotChange);
        // After the slot changes: what a bag gave is in the bag when the client pictures it (ADR-230 D7).
        this.BagOpenings = this.Kind<OutboundBagOpened>(4, PlayerSends.BagOpened);
        // After the slot changes, so the client already holds the emptied slot when it shows the break (ADR-035).
        this.TreasureStatuses = this.Kind<OutboundTreasureStatus>(8, ContestSends.Treasure);
        this.DefenceStatuses = this.Kind<OutboundDefenceStatus>(8, ContestSends.Defence);
        this.QuestStatuses = this.Kind<OutboundQuestStatus>(8, PlayerSends.Quest);
        this.FishingStatuses = this.Kind<OutboundFishingStatus>(8, PlayerSends.Fishing);
        this.FishFights = this.Kind<OutboundFishFight>(4, PlayerSends.FishFight);
        this.AnglersSeen = this.Kind<OutboundAnglerSeen>(8, BodySends.AnglerSeen);
        this.RiftStatuses = this.Kind<(ulong ConnectionId, RiftStatusSnapshot Status)>(64, ContestSends.Rift);
        this.TowerStatuses = this.Kind<(ulong ConnectionId, TowerStatusSnapshot Status)>(16, ContestSends.Tower);
        this.WorldBossStatuses = this.Kind<OutboundWorldBossStatus>(64, ContestSends.WorldBoss);
        this.SeasonStatuses = this.Kind<OutboundSeasonStatus>(8, ContestSends.Season);
        this.ShrineStatuses = this.Kind<OutboundShrineStatus>(8, ContestSends.Shrine);
        this.Soaks = this.Kind<OutboundSoak>(8, PlayerSends.Soak);
        this.JourneyStatuses = this.Kind<OutboundJourneyStatus>(4, PlayerSends.Journey);
        this.LightningWarnings = this.Kind<OutboundLightningWarning>(8, LandSends.LightningWarning);
        this.DurabilityAlerts = this.Kind<OutboundDurabilityAlert>(8, PlayerSends.DurabilityAlert);
        this.PropChanges = this.Kind<OutboundPropChange>(16, LandSends.PropChange);
        this.StructureChanges = this.Kind<OutboundStructureChange>(16, LandSends.StructureChange);
        this.BuildRefusals = this.Kind<(ulong ConnectionId, OpStatus Status)>(4, LandSends.BuildRefusal);
        this.FarmPlots = this.Kind<OutboundFarmPlot>(8, LandSends.FarmPlot);
        this.EquipmentChanges = this.Kind<OutboundEquipmentChange>(16, BodySends.EquipmentChange);
        this.StatsSyncs = this.Kind<OutboundStatsSync>(32, PlayerSends.Stats);
        this.StaminaStatuses = this.Kind<OutboundStaminaStatus>(16, PlayerSends.Stamina);
        this.WalletSyncs = this.Kind<OutboundWalletSync>(16, GoodsSends.Wallet);
        this.EnvironmentSyncs = this.Kind<(ulong ConnectionId, WorldEnvironmentSnapshot Snapshot)>(8, LandSends.Environment);
        this.StatusSyncs = this.Kind<OutboundStatusSync>(16, PlayerSends.StatusEffects);
        this.OxygenSyncs = this.Kind<OutboundOxygenSync>(32, PlayerSends.Oxygen);
        this.NightSleeps = this.Kind<(ulong ConnectionId, NightSleepState State)>(4, PlayerSends.NightSleep);
        // After the slot changes, so a window that just took ingots already holds them in the bag (ADR-053).
        this.FurnaceStatuses = this.Kind<OutboundFurnaceStatus>(8, GoodsSends.Furnace);
        // After the slot changes, so a window that just moved items already shows the updated bag (ADR-072).
        this.ChestStatuses = this.Kind<OutboundChestStatus>(8, GoodsSends.Chest);
        this.QuickStacks = this.Kind<OutboundQuickStack>(4, GoodsSends.QuickStack);
        this.NearbyStorages = this.Kind<OutboundNearbyStorage>(4, GoodsSends.NearbyStorage);
        // After the slot changes and wallet syncs, so a completed trade window closes over the bag it filled (ADR-059).
        this.PetStatuses = this.Kind<OutboundPetStatus>(8, PlayerSends.Pet);
        this.DuelStatuses = this.Kind<OutboundDuelStatus>(8, ContestSends.Duel);
        this.GuildWarStatuses = this.Kind<OutboundGuildWarStatus>(8, ContestSends.GuildWar);
        this.PlayerTradeInvites = this.Kind<OutboundPlayerTradeInvite>(4, GoodsSends.TradeInvite);
        this.PlayerTradeStatuses = this.Kind<OutboundPlayerTradeStatus>(8, GoodsSends.Trade);
        this.TraderStocks = this.Kind<OutboundTraderStock>(4, GoodsSends.TraderStock);
        this.ActionRefusals = this.Kind<OutboundActionRefusal>(4, PlayerSends.ActionRefusal);
        this.PlayerDeaths = this.Kind<OutboundPlayerDeath>(4, PlayerSends.Death);
        this.EnhancementAnnouncements = this.Kind<OutboundEnhancementAnnouncement>(4, NoticeSends.Enhancement);
        this.SystemNotices = this.Kind<OutboundSystemNotice>(4, NoticeSends.SystemNotice);
        this.AttackPhases = this.Kind<OutboundAttackPhase>(32, BodySends.AttackPhase);
        this.ConstructionChanges = this.Kind<OutboundConstructionChange>(16, LandSends.ConstructionChange);
        this.CodexProgresses = this.Kind<OutboundCodexProgress>(16, PlayerSends.CodexProgress);
        this.CodexStatuses = this.Kind<(ulong ConnectionId, WorldCodexOutcome Snapshot)>(4, PlayerSends.CodexStatus);
    }

    public List<EntityDeltaEntry> DeltaEntries { get; }
    public List<CooldownEntry> CooldownEntries { get; }
    public List<StatusEffectEntry> StatusEntries { get; }
    public OutboundColumnBuffer<ushort> TraderItemIds { get; }
    public OutboundColumnBuffer<int> TraderUnitPrices { get; }
    public OutboundColumnBuffer<ushort> TraderRemaining { get; }
    public OutboundColumnBuffer<ushort> TraderSellItemIds { get; }
    public OutboundColumnBuffer<int> TraderSellPrices { get; }

    /// <summary>Gets the connections the multicast messages slice; they are written by <see cref="AddRecipient"/> and <see cref="AddRecipients"/> only.</summary>
    public IReadOnlyList<ulong> Recipients => _recipients;

    public OutboundKind<OutboundSpawn> Spawns { get; }
    /// <summary>Gets who is to hear how players rest (ADR-206).</summary>
    public OutboundKind<OutboundRest> Rests { get; }
    public OutboundKind<OutboundSkillCast> SkillCasts { get; }

    /// <summary>Gets what players were seen to do this tick (ADR-135).</summary>
    public OutboundKind<OutboundPlayerAct> PlayerActs { get; }
    /// <summary>Gets the charges lit this tick (ADR-228 D10).</summary>
    public OutboundKind<OutboundChargeLit> ChargesLit { get; }

    public OutboundKind<OutboundCombatHit> CombatHits { get; }
    public OutboundKind<OutboundDespawn> Despawns { get; }
    public OutboundKind<OutboundDelta> Deltas { get; }
    public OutboundKind<OutboundSlotChange> SlotChanges { get; }
    /// <summary>Gets what opened bags gave (ADR-230).</summary>
    public OutboundKind<OutboundBagOpened> BagOpenings { get; }
    public OutboundKind<OutboundTreasureStatus> TreasureStatuses { get; }
    public OutboundKind<OutboundDefenceStatus> DefenceStatuses { get; }
    public OutboundKind<OutboundQuestStatus> QuestStatuses { get; }
    public OutboundKind<OutboundFishingStatus> FishingStatuses { get; }
    public OutboundKind<OutboundFishFight> FishFights { get; }

    /// <summary>Gets what others are to see of casts (ADR-153).</summary>
    public OutboundKind<OutboundAnglerSeen> AnglersSeen { get; }
    public OutboundKind<(ulong ConnectionId, RiftStatusSnapshot Status)> RiftStatuses { get; }
    public OutboundKind<(ulong ConnectionId, TowerStatusSnapshot Status)> TowerStatuses { get; }
    public OutboundKind<OutboundWorldBossStatus> WorldBossStatuses { get; }
    public OutboundKind<OutboundSeasonStatus> SeasonStatuses { get; }

    /// <summary>Gets the pending prayer updates.</summary>
    public OutboundKind<OutboundShrineStatus> ShrineStatuses { get; }

    /// <summary>Gets the pending soak counts.</summary>
    public OutboundKind<OutboundSoak> Soaks { get; }

    public OutboundKind<OutboundJourneyStatus> JourneyStatuses { get; }
    public OutboundKind<OutboundLightningWarning> LightningWarnings { get; }
    public OutboundKind<OutboundDurabilityAlert> DurabilityAlerts { get; }
    public OutboundKind<OutboundPropChange> PropChanges { get; }
    public OutboundKind<OutboundStructureChange> StructureChanges { get; }

    /// <summary>Gets the placements refused without a request waiting for the answer.</summary>
    public OutboundKind<(ulong ConnectionId, OpStatus Status)> BuildRefusals { get; }
    public OutboundKind<OutboundFarmPlot> FarmPlots { get; }
    public OutboundKind<OutboundEquipmentChange> EquipmentChanges { get; }
    public OutboundKind<OutboundStatsSync> StatsSyncs { get; }
    public OutboundKind<OutboundStaminaStatus> StaminaStatuses { get; }
    public OutboundKind<OutboundWalletSync> WalletSyncs { get; }

    /// <summary>Gets the world environment syncs produced by time or weather changes (ADR-065).</summary>
    public OutboundKind<(ulong ConnectionId, WorldEnvironmentSnapshot Snapshot)> EnvironmentSyncs { get; }
    public OutboundKind<OutboundStatusSync> StatusSyncs { get; }
    public OutboundKind<OutboundOxygenSync> OxygenSyncs { get; }

    /// <summary>Gets who is to hear about sleeping until dawn (ADR-200).</summary>
    public OutboundKind<(ulong ConnectionId, NightSleepState State)> NightSleeps { get; }

    /// <summary>Gets the furnace windows to update (ADR-053).</summary>
    public OutboundKind<OutboundFurnaceStatus> FurnaceStatuses { get; }

    /// <summary>Gets the chest windows to update (ADR-072).</summary>
    public OutboundKind<OutboundChestStatus> ChestStatuses { get; }
    public OutboundKind<OutboundQuickStack> QuickStacks { get; }
    public OutboundKind<OutboundNearbyStorage> NearbyStorages { get; }
    public OutboundKind<OutboundPetStatus> PetStatuses { get; }
    public OutboundKind<OutboundDuelStatus> DuelStatuses { get; }
    public OutboundKind<OutboundGuildWarStatus> GuildWarStatuses { get; }
    public OutboundKind<OutboundPlayerTradeInvite> PlayerTradeInvites { get; }

    /// <summary>Gets the trade windows to update (ADR-059).</summary>
    public OutboundKind<OutboundPlayerTradeStatus> PlayerTradeStatuses { get; }
    public OutboundKind<OutboundTraderStock> TraderStocks { get; }
    public OutboundKind<OutboundActionRefusal> ActionRefusals { get; }
    public OutboundKind<OutboundPlayerDeath> PlayerDeaths { get; }
    public OutboundKind<OutboundEnhancementAnnouncement> EnhancementAnnouncements { get; }

    /// <summary>Gets the system lines the tick produced (ADR-058).</summary>
    public OutboundKind<OutboundSystemNotice> SystemNotices { get; }
    public OutboundKind<OutboundAttackPhase> AttackPhases { get; }
    public OutboundKind<OutboundConstructionChange> ConstructionChanges { get; }

    /// <summary>Gets the codex progress deltas produced during the tick (ADR-079).</summary>
    public OutboundKind<OutboundCodexProgress> CodexProgresses { get; }

    /// <summary>Gets full codex status refreshes queued during the tick (ADR-079).</summary>
    public OutboundKind<(ulong ConnectionId, WorldCodexOutcome Snapshot)> CodexStatuses { get; }

    /// <summary>Addresses one connection and returns the range a message slices.</summary>
    public (int Offset, int Count) AddRecipient(ulong connectionId)
    {
        _recipients.Add(connectionId);
        return (_recipients.Count - 1, 1);
    }

    /// <summary>Addresses connections and returns the range a message slices.</summary>
    public (int Offset, int Count) AddRecipients(ReadOnlySpan<ulong> connectionIds)
    {
        int offset = _recipients.Count;
        _recipients.AddRange(connectionIds);
        return (offset, connectionIds.Length);
    }

    /// <summary>The connections of a range an <c>Add</c> gave; valid until more are added.</summary>
    public ReadOnlySpan<ulong> RecipientsOf(int offset, int count) => CollectionsMarshal.AsSpan(_recipients).Slice(offset, count);

    public void Send(WorldSinks sinks)
    {
        for (int i = 0; i < _columns.Count; i++)
        {
            _columns[i].Send(this, sinks);
        }
    }

    public void Clear()
    {
        for (int i = 0; i < _columns.Count; i++)
        {
            _columns[i].Clear();
        }
    }

    private OutboundKind<T> Kind<T>(int capacity, OutboundSend<T> send)
    {
        OutboundKind<T> kind = new(capacity, send);
        _columns.Add(kind);
        return kind;
    }

    private List<T> Carried<T>(int capacity)
    {
        List<T> values = new(capacity);
        _columns.Add(new CarriedColumn<T>(values));
        return values;
    }

    private OutboundColumnBuffer<T> Column<T>(int capacity)
    {
        OutboundColumnBuffer<T> column = new(capacity);
        _columns.Add(column);
        return column;
    }
}
