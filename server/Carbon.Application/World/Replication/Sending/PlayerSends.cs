// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Runtime.InteropServices;
using Carbon.Abstractions.World.Codex;
using Carbon.Abstractions.World.Sinks;
using Carbon.Abstractions.World.Snapshots.Entities;
using Carbon.Abstractions.World.Snapshots.Environment;
using Carbon.Abstractions.World.Snapshots.Player;
using Carbon.Application.World.Replication.Messages.Combat;
using Carbon.Application.World.Replication.Messages.Inventory;
using Carbon.Application.World.Replication.Messages.Player;
using Carbon.Application.World.Replication.Messages.Scene;
using Carbon.Contracts.Common.Items;
using Carbon.Contracts.Maps.Days;
using Carbon.Items.Containers;
using Carbon.Items.Enhancement;

namespace Carbon.Application.World.Replication.Sending;

/// <summary>How what is a player's own is sent: bag, stats, statuses, quests, pet and codex.</summary>
internal static class PlayerSends
{
    public static void SlotChange(in OutboundSlotChange m, OutboundBatch _, WorldSinks sinks)
    {
        ItemSlot slot = m.Slot;
        ItemSlotWire row = new()
        {
            SlotIndex = m.SlotIndex,
            Stack = new ItemStackWire
            {
                ItemId = (ushort)slot.ItemId,
                Quantity = slot.Quantity,
                Durability = slot.Durability,
                UpgradeLevel = ItemEnhancementPolicy.GetUpgradeLevel(in slot),
                EnchantLines = slot.Enchantments.PackedLines,
                EnchantCount = slot.Enchantments.AppliedCount,
                Sockets = slot.Sockets.Packed,
            },
            FreshnessSeconds = slot.FreshnessSeconds,
        };
        sinks.Players.SendInventorySlotChangedEvent(m.ConnectionId, in row);
    }

    public static void BagOpened(in OutboundBagOpened m, OutboundBatch _, WorldSinks sinks) =>
        sinks.Players.SendItemBagOpenedEvent(m.ConnectionId, m.BagItemId, m.Drops, m.Passing);

    public static void Quest(in OutboundQuestStatus m, OutboundBatch _, WorldSinks sinks) =>
        sinks.Quests.SendQuestChangedEvent(m.ConnectionId, m.Quest);

    public static void Fishing(in OutboundFishingStatus m, OutboundBatch _, WorldSinks sinks)
    {
        FishingStatusSnapshot status = m.Status;
        sinks.Fishing.SendFishingChangedEvent(m.ConnectionId, in status);
    }

    public static void FishFight(in OutboundFishFight m, OutboundBatch _, WorldSinks sinks) =>
        sinks.Fishing.SendFishFightStartedEvent(m.ConnectionId, m.Setup);

    public static void DurabilityAlert(in OutboundDurabilityAlert m, OutboundBatch _, WorldSinks sinks) =>
        sinks.Players.SendItemDurabilityAlertEvent(m.ConnectionId, m.Kind, m.ItemId, m.UpgradeLevel);

    public static void Stats(in OutboundStatsSync m, OutboundBatch batch, WorldSinks sinks)
    {
        PlayerStatsSnapshot snapshot = m.Snapshot;
        sinks.Players.SendPlayerStatsChangedEvent(
            m.ConnectionId, in snapshot, CollectionsMarshal.AsSpan(batch.CooldownEntries).Slice(m.CooldownOffset, m.CooldownCount));
    }

    public static void Stamina(in OutboundStaminaStatus m, OutboundBatch _, WorldSinks sinks) =>
        sinks.Players.SendStaminaStatus(m.ConnectionId, m.Exhausted, m.RefusalCount);

    public static void Soak(in OutboundSoak m, OutboundBatch _, WorldSinks sinks) =>
        sinks.Players.SendSoakChangedEvent(m.ConnectionId, m.Milliseconds);

    public static void StatusEffects(in OutboundStatusSync m, OutboundBatch batch, WorldSinks sinks) =>
        sinks.Statuses.SendStatusEffects(m.ConnectionId, CollectionsMarshal.AsSpan(batch.StatusEntries).Slice(m.Offset, m.Count));

    public static void Oxygen(in OutboundOxygenSync m, OutboundBatch _, WorldSinks sinks)
    {
        PlayerOxygenSnapshot oxygen = m.Oxygen;
        sinks.Players.SendPlayerOxygen(m.ConnectionId, in oxygen);
    }

    public static void NightSleep(in (ulong ConnectionId, NightSleepState State) m, OutboundBatch _, WorldSinks sinks) =>
        sinks.Players.SendNightSleepChangedEvent(m.ConnectionId, m.State);

    public static void Pet(in OutboundPetStatus m, OutboundBatch _, WorldSinks sinks)
    {
        PetStatusSnapshot status = m.Status;
        sinks.Pets.SendPetsChangedEvent(m.ConnectionId, in status);
    }

    public static void ActionRefusal(in OutboundActionRefusal m, OutboundBatch _, WorldSinks sinks) =>
        sinks.Players.SendActionRefused(m.ConnectionId, m.RequestOpCode, m.Status);

    public static void Death(in OutboundPlayerDeath m, OutboundBatch _, WorldSinks sinks)
    {
        PlayerDeathSnapshot death = m.Death;
        sinks.Players.SendPlayerDiedEvent(m.ConnectionId, in death);
    }

    public static void CodexProgress(in OutboundCodexProgress m, OutboundBatch _, WorldSinks sinks) =>
        sinks.Codex.SendCodexProgress(m.ConnectionId, m.Kind, m.TargetId, m.NewCount, m.UnlockedDropItemIds);

    public static void CodexStatus(in (ulong ConnectionId, WorldCodexOutcome Snapshot) m, OutboundBatch _, WorldSinks sinks)
    {
        WorldCodexOutcome snapshot = m.Snapshot;
        sinks.Codex.SendCodexStatus(m.ConnectionId, in snapshot);
    }

    public static void Journey(in OutboundJourneyStatus m, OutboundBatch _, WorldSinks sinks) =>
        sinks.Players.SendJourneyChangedEvent(m.ConnectionId, m.Phase, m.Kind, m.Stop, m.Goal, m.GoalId, m.Milliseconds);
}
