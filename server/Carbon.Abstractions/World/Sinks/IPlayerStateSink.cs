// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items;
using Carbon.Progression.Quests;

namespace Carbon.Abstractions.World.Sinks;

/// <summary>
/// Outbound sink for owning-player inventory, durability alerts, stats/cooldowns, stamina, death, and oxygen updates.
/// </summary>
public interface IPlayerStateSink
{
    /// <summary>Sends a single updated inventory slot to the owning player connection.</summary>
    /// <remarks>
    /// <paramref name="freshnessSeconds"/> is the food spoilage countdown (ADR-016), 0 when not perishable;
    /// <paramref name="enchantLines"/> and <paramref name="enchantCount"/> are the packed enchant lines and counter (ADR-052);
    /// <paramref name="sockets"/> the packed gems (ADR-093).
    /// </remarks>
    void SendInventorySlotChanged(ulong connectionId, ushort slotIndex, uint itemId, int quantity, float durability, byte upgradeLevel = 0, float freshnessSeconds = 0f, ulong enchantLines = 0UL, byte enchantCount = 0, ushort sockets = 0);

    /// <summary>
    /// Pushes to the owner that an item is about to break, or broke and was destroyed (ADR-035).
    /// </summary>
    void SendItemDurabilityAlert(ulong connectionId, DurabilityAlertKind kind, uint itemId, byte upgradeLevel);

    /// <summary>Synchronizes the owning player's RPG vitals, flags, progression blob, and active cooldowns.</summary>
    void SendPlayerStatsSync(ulong connectionId, in PlayerStatsSnapshot snapshot, ReadOnlySpan<CooldownEntry> cooldowns = default);

    /// <summary>
    /// Pushes the owning player's stamina exhaustion and refused-action count (ADR-033).
    /// </summary>
    void SendStaminaStatus(ulong connectionId, bool exhausted, uint refusalCount);

    /// <summary>
    /// Tells a player that something no request is waiting on was refused, as the reply to <paramref name="requestOpCode"/>
    /// would.
    /// </summary>
    void SendActionRefused(ulong connectionId, ushort requestOpCode, OpStatus status);

    /// <summary>Tells a player they died and what it cost them (ADR-031).</summary>
    void SendPlayerDeath(ulong connectionId, in PlayerDeathSnapshot death);

    /// <summary>
    /// Sends the owner's swim state and oxygen (ADR-032 D12), only when they change.
    /// </summary>
    void SendPlayerOxygen(ulong connectionId, in PlayerOxygenSnapshot oxygen);

    /// <summary>Tells a player the state of their own cast (ADR-083); <paramref name="itemId"/> is set only for a caught fish.</summary>
    void SendFishingStatus(ulong connectionId, FishingPhase phase, int tileX, int tileY, uint itemId);

    /// <summary>Tells a player their own place in the quest chain (ADR-107).</summary>
    void SendQuestStatus(ulong connectionId, CharacterQuest quest);

    /// <summary>Pushes the own tower run state to a climber (ADR-095).</summary>
    void SendTowerStatus(ulong connectionId, in Carbon.Abstractions.World.Snapshots.TowerStatusSnapshot status);

    /// <summary>Sends the state of the player's rift offer or run (ADR-106).</summary>
    void SendRiftStatus(ulong connectionId, in Carbon.Abstractions.World.Snapshots.RiftStatusSnapshot status);

    /// <summary>Tells one player where a base defence battle stands, or why it did not start (ADR-096 D8).</summary>
    void SendDefenceStatus(ulong connectionId, in DefenceSnapshot status);

    /// <summary>Warns a player that lightning is about to strike a spot they can see (ADR-091).</summary>
    void SendLightningWarning(ulong connectionId, float x, float y, ulong strikeTick);

    /// <summary>Tells a player which seasonal event runs (ADR-109).</summary>
    void SendSeasonStatus(ulong connectionId, Carbon.Contracts.Common.SeasonKind season, long endsAtUnixSeconds);

    /// <summary>Sends the owner its treasure hunt (ADR-088). The treasure's tile is never passed here.</summary>
    void SendTreasureStatus(ulong connectionId, TreasureEvent treasureEvent, byte tier, int centreX, int centreY, ushort radiusTiles) { }

    /// <summary>Tells a player where their prayer stands and which shrines they used today (ADR-126 D13).</summary>
    void SendShrineStatus(ulong connectionId, Carbon.Contracts.Maps.ShrinePhase phase, ushort blessingId, int[] tileXs, int[] tileYs);
}
