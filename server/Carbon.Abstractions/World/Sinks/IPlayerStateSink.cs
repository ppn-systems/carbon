// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.World.Codex;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items;

namespace Carbon.Abstractions.World.Sinks;

/// <summary>
/// Outbound sink for owning-player inventory, durability alerts, stats/cooldowns, stamina, death, and oxygen updates.
/// </summary>
public interface IPlayerStateSink
{
    /// <summary>Sends a single updated inventory slot to the owning player connection.</summary>
    /// <remarks>
    /// <paramref name="freshnessSeconds"/> is the food spoilage countdown (ADR-016), 0 when not perishable;
    /// <paramref name="enchantLines"/> and <paramref name="enchantCount"/> are the packed enchant lines and counter (ADR-052).
    /// </remarks>
    void SendInventorySlotChanged(ulong connectionId, ushort slotIndex, uint itemId, int quantity, float durability, byte upgradeLevel = 0, float freshnessSeconds = 0f, ulong enchantLines = 0UL, byte enchantCount = 0);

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

    /// <summary>Tells a player they died and what it cost them (ADR-031).</summary>
    void SendPlayerDeath(ulong connectionId, in PlayerDeathSnapshot death);

    /// <summary>
    /// Sends the owner's swim state and oxygen (ADR-032 D12), only when they change.
    /// </summary>
    void SendPlayerOxygen(ulong connectionId, in PlayerOxygenSnapshot oxygen);

    /// <summary>
    /// Sends the owning player's full Codex &amp; Cosmetic Wardrobe snapshot (ADR-079).
    /// </summary>
    void SendCodexStatus(ulong connectionId, in WorldCodexOutcome snapshot) { }

    /// <summary>
    /// Sends a scalar-only live Codex discovery or kill progress update to the owning player (ADR-079).
    /// </summary>
    void SendCodexProgress(ulong connectionId, CodexProgressKind kind, ushort targetId, uint newCount, ulong unlockedTitleMask, ushort newlyUnlockedTitleId) { }
}
