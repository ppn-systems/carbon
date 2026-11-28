// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Common;

namespace Carbon.Abstractions.World;

/// <summary>
/// Decoupled transport sink used by <c>Carbon.Application</c> to dispatch AoI entity updates and map edits
/// to active connections without referencing Nalix sockets directly.
/// </summary>
public interface IWorldOutboundSink
{
    /// <summary>Sends an entity spawn message to the target connection.</summary>
    void SendEntitySpawn(ulong connectionId, in EntitySpawnSnapshot spawn);

    /// <summary>Sends an entity despawn notification to the target connection.</summary>
    void SendEntityDespawn(ulong connectionId, ulong networkId);

    /// <summary>Sends a batched AoI entity delta update to the target connection.</summary>
    void SendEntityDeltaBatch(
        ulong connectionId,
        ulong serverTick,
        uint lastProcessedClientTick,
        float selfX,
        float selfY,
        ReadOnlySpan<EntityDeltaEntry> entries);

    /// <summary>
    /// Broadcasts a natural prop state update to connections in range, with its tree growth stage
    /// (<c>Carbon.Maps.Props.TreeGrowthStage</c>: 0 for every prop that is not a growing tree; ADR-040).
    /// </summary>
    void SendPropChanged(ReadOnlySpan<ulong> recipientConnectionIds, int tileX, int tileY, float durability, bool isDestroyed, byte growthStage);

    /// <summary>Broadcasts a constructed structure update to connections in range.</summary>
    void SendStructureChanged(ReadOnlySpan<ulong> recipientConnectionIds, int tileX, int tileY, byte structureType, byte doorState);

    /// <summary>Broadcasts a construction site or deconstruction stage / progress update to connections in range.</summary>
    void SendConstructionChanged(
        ReadOnlySpan<ulong> recipientConnectionIds,
        int tileX,
        int tileY,
        byte structureType,
        byte rotation,
        byte stage,
        byte size,
        float progress,
        bool isDeconstruction);

    /// <summary>Broadcasts a combat damage event to connections observing the combatants.</summary>
    void SendCombatHit(ReadOnlySpan<ulong> recipientConnectionIds, ulong attackerNetworkId, ulong defenderNetworkId, float damage, float remainingHealth, bool isCritical, bool isKilled);

    /// <summary>
    /// Broadcasts a combat hit caused by a status effect pulse (ADR-029 D9); <paramref name="statusEffectId"/> is 0 for a
    /// direct hit, and <paramref name="statusEffectLevel"/> is the pulsing effect's level (ADR-036; 0 for a direct hit). Sinks that do not tint damage numbers fall back to <see cref="SendCombatHit(ReadOnlySpan{ulong}, ulong, ulong, float, float, bool, bool)"/>.
    /// </summary>
    void SendCombatHit(
        ReadOnlySpan<ulong> recipientConnectionIds,
        ulong attackerNetworkId,
        ulong defenderNetworkId,
        float damage,
        float remainingHealth,
        bool isCritical,
        bool isKilled,
        ushort statusEffectId,
        byte statusEffectLevel) =>
        this.SendCombatHit(recipientConnectionIds, attackerNetworkId, defenderNetworkId, damage, remainingHealth, isCritical, isKilled);

    /// <summary>
    /// Sends the owner's full list of active status effects (ADR-029 D9). Sent only when the list changed, never per tick.
    /// Sinks without status effects ignore it.
    /// </summary>
    void SendStatusEffects(ulong connectionId, ReadOnlySpan<StatusEffectEntry> entries)
    {
    }

    /// <summary>Sends a single updated inventory slot to the owning player connection.</summary>
    /// <remarks><paramref name="freshnessSeconds"/> is the food spoilage countdown (ADR-016), 0 when not perishable.</remarks>
    void SendInventorySlotChanged(ulong connectionId, ushort slotIndex, uint itemId, int quantity, float durability, byte upgradeLevel = 0, float freshnessSeconds = 0f);

    /// <summary>
    /// Pushes to the owner that an item is about to break, or broke and was destroyed (ADR-035). Sinks without a client ignore it.
    /// </summary>
    void SendItemDurabilityAlert(ulong connectionId, DurabilityAlertKind kind, uint itemId, byte upgradeLevel)
    {
    }

    /// <summary>Broadcasts updated visible armor, held weapon, enhancement glow, and level to AoI observers.</summary>
    void SendEntityEquipmentChanged(
        ReadOnlySpan<ulong> recipientConnectionIds,
        ulong entityNetworkId,
        ushort headId,
        ushort chestId,
        ushort legsId,
        ushort feetId,
        ushort weaponId,
        byte weaponUpgrade,
        ushort level,
        float maxHealth = 0f);

    /// <summary>Synchronizes the owning player's RPG vitals, flags, progression blob, and active cooldowns.</summary>
    void SendPlayerStatsSync(ulong connectionId, in PlayerStatsSnapshot snapshot, ReadOnlySpan<CooldownEntry> cooldowns = default);

    /// <summary>
    /// Pushes the owning player's stamina exhaustion and refused-action count (ADR-033). Sinks without a client ignore it.
    /// </summary>
    void SendStaminaStatus(ulong connectionId, bool exhausted, uint refusalCount)
    {
    }

    /// <summary>Pushes the owning player's server-authoritative gold and diamond balances (ADR-012).</summary>
    void SendWalletSync(ulong connectionId, long gold, long diamonds, ulong sequence);

    /// <summary>Pushes a trader's stock to the player trading with it (ADR-025). Sinks without trading ignore it.</summary>
    void SendTraderStock(ulong connectionId, in TraderStockSnapshot stock)
    {
    }

    /// <summary>Tells a player they died and what it cost them (ADR-031). Sinks without a death screen ignore it.</summary>
    void SendPlayerDeath(ulong connectionId, in PlayerDeathSnapshot death)
    {
    }

    /// <summary>
    /// Sends the owner's swim state and oxygen (ADR-032 D12), only when they change. Sinks without water ignore it.
    /// </summary>
    void SendPlayerOxygen(ulong connectionId, in PlayerOxygenSnapshot oxygen)
    {
    }

    /// <summary>Broadcasts active ability cast VFX coordinates to AoI observers.</summary>
    void SendSkillCastBroadcast(
        ReadOnlySpan<ulong> recipientConnectionIds,
        ulong casterNetworkId,
        byte abilitySlot,
        float aimX,
        float aimY);

    /// <summary>Broadcasts the start of a monster attack phase to AoI observers.</summary>
    void SendEntityAttackPhase(ReadOnlySpan<ulong> recipientConnectionIds, in AttackPhaseSnapshot snapshot);

    /// <summary>
    /// Sends a world-wide forge announcement (ADR-024): a high-level success or a destroyed item.
    /// </summary>
    void SendEnhancementAnnouncement(
        ReadOnlySpan<ulong> recipientConnectionIds,
        string playerName,
        ushort itemId,
        EnhancementOutcome outcome,
        byte level);
}
