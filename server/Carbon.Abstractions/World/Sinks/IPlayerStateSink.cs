// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.World.Snapshots.Player;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items.Inventory;
using Carbon.Contracts.Maps.Days;
using Carbon.Contracts.Maps.Travel;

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
    void SendInventorySlotChangedEvent(ulong connectionId, ushort slotIndex, uint itemId, int quantity, float durability, byte upgradeLevel = 0, float freshnessSeconds = 0f, ulong enchantLines = 0UL, byte enchantCount = 0, ushort sockets = 0);

    /// <summary>
    /// Pushes to the owner that an item is about to break, or broke and was destroyed (ADR-035).
    /// </summary>
    void SendItemDurabilityAlertEvent(ulong connectionId, DurabilityAlertKind kind, uint itemId, byte upgradeLevel);

    /// <summary>Synchronizes the owning player's RPG vitals, flags, progression blob, and active cooldowns.</summary>
    void SendPlayerStatsChangedEvent(ulong connectionId, in PlayerStatsSnapshot snapshot, ReadOnlySpan<CooldownEntry> cooldowns = default);

    /// <summary>
    /// Pushes the owning player's stamina exhaustion and refused-action count (ADR-033).
    /// </summary>
    void SendStaminaStatus(ulong connectionId, bool exhausted, uint refusalCount);

    /// <summary>Tells a player that their soak count started, or with 0 that it ended (ADR-213).</summary>
    void SendSoakChangedEvent(ulong connectionId, uint milliseconds);

    /// <summary>
    /// Tells a player that something no request is waiting on was refused, as the reply to <paramref name="requestOpCode"/>
    /// would.
    /// </summary>
    void SendActionRefused(ulong connectionId, ushort requestOpCode, OpStatus status);

    /// <summary>Tells a player they died and what it cost them (ADR-031).</summary>
    void SendPlayerDiedEvent(ulong connectionId, in PlayerDeathSnapshot death);

    /// <summary>
    /// Sends the owner's swim state and oxygen (ADR-032 D12), only when they change.
    /// </summary>
    void SendPlayerOxygen(ulong connectionId, in PlayerOxygenSnapshot oxygen);

    /// <summary>Tells a traveller that their journey is being prepared, was broken or was refused (ADR-187 D6).</summary>
    void SendJourneyChangedEvent(ulong connectionId, JourneyPhase phase, JourneyKind kind, JourneyStop reason, JourneyGoal goal, ulong goalId, uint milliseconds);

    /// <summary>Tells a player where they stand with sleeping until dawn (ADR-200 D5, D7).</summary>
    void SendNightSleepChangedEvent(ulong connectionId, NightSleepState state);
}
