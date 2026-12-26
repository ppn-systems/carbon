// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Carbon.Contracts.Common;
using Carbon.Application.World.Replication.Messages;
using Carbon.Abstractions.World.Snapshots;

namespace Carbon.Application.World.Replication;

/// <summary>
/// One tick's worth of outbound messages. Multicast messages store a slice (offset, count) into <see cref="Recipients"/>;
/// entity deltas store a slice into <see cref="DeltaEntries"/>. All lists are reused across ticks.
/// </summary>
internal sealed class OutboundBatch
{
    private readonly List<ulong> _recipients = new(256);

    public List<OutboundSpawn> Spawns { get; } = new(512);

    public List<OutboundDespawn> Despawns { get; } = new(512);

    public List<OutboundDelta> Deltas { get; } = new(64);

    public List<EntityDeltaEntry> DeltaEntries { get; } = new(512);

    public List<OutboundCombatHit> CombatHits { get; } = new(32);

    public List<OutboundSlotChange> SlotChanges { get; } = new(32);

    public List<OutboundDurabilityAlert> DurabilityAlerts { get; } = new(8);
    public List<OutboundFishingStatus> FishingStatuses { get; } = new(8);

    /// <summary>Gets what others are to see of casts (ADR-153).</summary>
    public List<OutboundAnglerSeen> AnglersSeen { get; } = new(8);

    public List<OutboundFarmPlot> FarmPlots { get; } = new(8);
    public List<OutboundQuestStatus> QuestStatuses { get; } = new(8);

    public List<OutboundTreasureStatus> TreasureStatuses { get; } = new(8);
    public List<(ulong ConnectionId, Carbon.Abstractions.World.Snapshots.TowerStatusSnapshot Status)> TowerStatuses { get; } = new(16);

    public List<(ulong ConnectionId, Carbon.Abstractions.World.Snapshots.RiftStatusSnapshot Status)> RiftStatuses { get; } = new(64);
    public List<OutboundDefenceStatus> DefenceStatuses { get; } = new(8);
    public List<OutboundLightningWarning> LightningWarnings { get; } = new(8);

    public List<OutboundSeasonStatus> SeasonStatuses { get; } = new(8);

    /// <summary>Gets the pending prayer updates.</summary>
    public List<OutboundShrineStatus> ShrineStatuses { get; } = new(8);

    public List<OutboundPropChange> PropChanges { get; } = new(16);

    public List<OutboundStructureChange> StructureChanges { get; } = new(16);

    public List<OutboundConstructionChange> ConstructionChanges { get; } = new(16);

    /// <summary>Gets the placements refused without a request waiting for the answer.</summary>
    public List<(ulong ConnectionId, OpStatus Status)> BuildRefusals { get; } = new(4);

    public List<OutboundEquipmentChange> EquipmentChanges { get; } = new(16);

    public List<OutboundStatsSync> StatsSyncs { get; } = new(32);

    public List<CooldownEntry> CooldownEntries { get; } = new(64);

    public List<OutboundWalletSync> WalletSyncs { get; } = new(16);

    public List<OutboundStatusSync> StatusSyncs { get; } = new(16);

    public List<StatusEffectEntry> StatusEntries { get; } = new(64);

    public List<OutboundStaminaStatus> StaminaStatuses { get; } = new(16);

    public List<OutboundTraderStock> TraderStocks { get; } = new(4);

    /// <summary>Gets the furnace windows to update (ADR-053).</summary>
    public List<OutboundFurnaceStatus> FurnaceStatuses { get; } = new(8);

    /// <summary>Gets the chest windows to update (ADR-072).</summary>
    public List<OutboundChestStatus> ChestStatuses { get; } = new(8);

    public List<OutboundNearbyStorage> NearbyStorages { get; } = new(4);

    public List<OutboundQuickStack> QuickStacks { get; } = new(4);

    /// <summary>Queued duel statuses.</summary>
    public List<OutboundDuelStatus> DuelStatuses { get; } = new(8);
    public List<OutboundPetStatus> PetStatuses { get; } = new(8);

    /// <summary>Queued guild war statuses.</summary>
    public List<OutboundGuildWarStatus> GuildWarStatuses { get; } = new(8);

    public List<OutboundWorldBossStatus> WorldBossStatuses { get; } = new(64);

    /// <summary>Queued trade invites.</summary>
    public List<OutboundPlayerTradeInvite> PlayerTradeInvites { get; } = new(4);

    /// <summary>Gets the trade windows to update (ADR-059).</summary>
    public List<OutboundPlayerTradeStatus> PlayerTradeStatuses { get; } = new(8);

    public OutboundColumnBuffer<ushort> TraderItemIds { get; } = new(32);

    public OutboundColumnBuffer<int> TraderUnitPrices { get; } = new(32);

    public OutboundColumnBuffer<ushort> TraderStocked { get; } = new(32);

    public OutboundColumnBuffer<ushort> TraderRemaining { get; } = new(32);

    public OutboundColumnBuffer<ushort> TraderSellItemIds { get; } = new(32);

    public OutboundColumnBuffer<int> TraderSellPrices { get; } = new(32);

    public List<OutboundPlayerDeath> PlayerDeaths { get; } = new(4);

    public List<OutboundActionRefusal> ActionRefusals { get; } = new(4);

    public List<OutboundOxygenSync> OxygenSyncs { get; } = new(32);

    public List<OutboundSkillCast> SkillCasts { get; } = new(16);

    /// <summary>Gets what players were seen to do this tick (ADR-135).</summary>
    public List<OutboundPlayerAct> PlayerActs { get; } = new(16);

    public List<OutboundAttackPhase> AttackPhases { get; } = new(32);

    public List<OutboundEnhancementAnnouncement> EnhancementAnnouncements { get; } = new(4);

    /// <summary>Gets the system lines the tick produced (ADR-058).</summary>
    public List<OutboundSystemNotice> SystemNotices { get; } = new(4);

    /// <summary>Gets the world environment syncs produced by time or weather changes (ADR-065).</summary>
    public List<(ulong ConnectionId, Carbon.Abstractions.World.Snapshots.WorldEnvironmentSnapshot Snapshot)> EnvironmentSyncs { get; } = new(8);

    /// <summary>Gets the codex progress deltas produced during the tick (ADR-079).</summary>
    public List<OutboundCodexProgress> CodexProgresses { get; } = new(16);

    /// <summary>Gets full codex status refreshes queued during the tick (ADR-079).</summary>
    public List<(ulong ConnectionId, Carbon.Abstractions.World.Codex.WorldCodexOutcome Snapshot)> CodexStatuses { get; } = new(4);

    /// <summary>Gets the connections the multicast messages slice; they are written by <see cref="AddRecipient"/> and <see cref="AddRecipients"/> only.</summary>
    public IReadOnlyList<ulong> Recipients => _recipients;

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

    /// <summary>The connections of every range; valid until more are added.</summary>
    public Span<ulong> RecipientSpan => CollectionsMarshal.AsSpan(_recipients);

    public void Clear()
    {
        this.Spawns.Clear();
        this.Despawns.Clear();
        this.Deltas.Clear();
        this.DeltaEntries.Clear();
        this.CombatHits.Clear();
        this.SlotChanges.Clear();
        this.FurnaceStatuses.Clear();
        this.ChestStatuses.Clear();
        this.NearbyStorages.Clear();
        this.QuickStacks.Clear();
        this.DuelStatuses.Clear();
        this.PetStatuses.Clear();
        this.GuildWarStatuses.Clear();
        this.WorldBossStatuses.Clear();
        this.PlayerTradeInvites.Clear();
        this.PlayerTradeStatuses.Clear();
        this.DurabilityAlerts.Clear();
        this.FishingStatuses.Clear();
        this.AnglersSeen.Clear();
        this.FarmPlots.Clear();
        this.QuestStatuses.Clear();
        this.TreasureStatuses.Clear();
        this.TowerStatuses.Clear();
        this.RiftStatuses.Clear();
        this.DefenceStatuses.Clear();
        this.LightningWarnings.Clear();
        this.SeasonStatuses.Clear();
        this.ShrineStatuses.Clear();
        this.PropChanges.Clear();
        this.StructureChanges.Clear();
        this.ConstructionChanges.Clear();
        this.BuildRefusals.Clear();
        this.EquipmentChanges.Clear();
        this.StatsSyncs.Clear();
        this.CooldownEntries.Clear();
        this.StaminaStatuses.Clear();
        this.WalletSyncs.Clear();
        this.StatusSyncs.Clear();
        this.StatusEntries.Clear();
        this.TraderStocks.Clear();
        this.TraderItemIds.Clear();
        this.TraderUnitPrices.Clear();
        this.TraderStocked.Clear();
        this.TraderRemaining.Clear();
        this.TraderSellItemIds.Clear();
        this.TraderSellPrices.Clear();
        this.PlayerDeaths.Clear();
        this.ActionRefusals.Clear();
        this.OxygenSyncs.Clear();
        this.SkillCasts.Clear();
        this.PlayerActs.Clear();
        this.AttackPhases.Clear();
        this.EnhancementAnnouncements.Clear();
        this.SystemNotices.Clear();
        this.EnvironmentSyncs.Clear();
        this.CodexProgresses.Clear();
        this.CodexStatuses.Clear();
        _recipients.Clear();
    }
}
