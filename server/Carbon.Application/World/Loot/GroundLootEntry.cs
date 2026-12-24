// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Economy.Currency;
using Carbon.Items.Containers;

namespace Carbon.Application.World.Loot;

/// <summary>A ground loot stack tracked by the world, keyed by its network id.</summary>
/// <param name="Item">The stack lying on the ground (empty for a currency pile).</param>
/// <param name="SpawnTick">Tick the stack was dropped; auto-collect waits a short grace period after it.</param>
/// <param name="OwnerCharacterId">Character that alone may pick it up until <paramref name="ProtectedUntilTick"/> (<see cref="Guid.Empty"/> = anyone).
/// Keyed by character, so the owner keeps the reservation across a reconnect.</param>
/// <param name="OwnerNetworkId">The owner's player network id at the kill; replicated while the owner is offline.</param>
/// <param name="ProtectedUntilTick">First tick at which anyone may pick it up.</param>
/// <param name="LifetimeTicks">Ticks the stack lies on the ground.</param>
/// <param name="Currency">Currency of a coin or diamond pile; 0 for an item stack.</param>
/// <param name="CurrencyAmount">Amount a currency pile credits to the wallet.</param>
/// <param name="CreditReason">Ledger reason of the credit when a currency pile is picked up.</param>
/// <param name="DroppedBy">Character that threw the stack out of its bag; its auto-collect skips the stack until it walks away.</param>
/// <param name="DropperRearmed">Whether <paramref name="DroppedBy"/> has left the stack once, so walking over it collects it again.</param>
internal readonly record struct GroundLootEntry(
    ItemSlot Item,
    ulong SpawnTick,
    Guid OwnerCharacterId = default,
    ulong OwnerNetworkId = 0UL,
    ulong ProtectedUntilTick = 0UL,
    ulong LifetimeTicks = 0UL,
    CurrencyKind Currency = 0,
    long CurrencyAmount = 0L,
    CurrencyReason CreditReason = CurrencyReason.MonsterLoot,
    Guid DroppedBy = default,
    bool DropperRearmed = false)
{
    /// <summary>Gets whether this is a gold or diamond pile rather than an item stack.</summary>
    public bool IsCurrency => this.Currency != 0;

    /// <summary>Gets a value indicating whether a killed monster left this for <see cref="OwnerCharacterId"/> (ADR-104 D4).</summary>
    public bool IsKillLoot { get; init; }

    /// <summary>Gets a value indicating whether a felled or mined prop dropped this, so it exists only as long as its chunk says the prop is gone.</summary>
    public bool IsFromProp { get; init; }

    /// <summary>Gets whether the stack is still reserved for its owner at <paramref name="tick"/>.</summary>
    public bool IsProtectedAt(ulong tick) => this.OwnerCharacterId != Guid.Empty && tick < this.ProtectedUntilTick;

    /// <summary>Gets whether character <paramref name="characterId"/> may pick the stack up at <paramref name="tick"/>.</summary>
    public bool CanBePickedUpBy(Guid characterId, ulong tick) => !this.IsProtectedAt(tick) || characterId == this.OwnerCharacterId;
}
