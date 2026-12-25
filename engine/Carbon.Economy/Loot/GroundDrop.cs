// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Economy.Currency;
using Carbon.Items.Containers;

namespace Carbon.Economy.Loot;

/// <summary>A stack or a coin pile lying on the ground, and the rules it keeps (ADR-019). Time and distance are the caller's.</summary>
/// <param name="Item">The stack lying on the ground (empty for a currency pile).</param>
/// <param name="SpawnTick">Tick the stack was dropped; walking over it collects it only after a short grace.</param>
/// <param name="OwnerCharacterId">Character that alone may pick it up until <paramref name="ProtectedUntilTick"/> (<see cref="Guid.Empty"/> = anyone).
/// Keyed by character, so the owner keeps the reservation across a reconnect.</param>
/// <param name="OwnerNetworkId">The owner's player network id at the kill; replicated while the owner is offline.</param>
/// <param name="ProtectedUntilTick">First tick at which anyone may pick it up.</param>
/// <param name="LifetimeTicks">Ticks the stack lies on the ground.</param>
/// <param name="Currency">Currency of a coin or diamond pile; 0 for an item stack.</param>
/// <param name="CurrencyAmount">Amount a currency pile credits to the wallet.</param>
/// <param name="CreditReason">Ledger reason of the credit when a currency pile is picked up.</param>
/// <param name="DroppedBy">Character that threw the stack out of its bag; walking over it skips the stack until that character walks away.</param>
/// <param name="DropperRearmed">Whether <paramref name="DroppedBy"/> has left the stack once, so walking over it collects it again.</param>
public readonly record struct GroundDrop(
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
    /// <summary>How near a dropped item must be to a lying one to go into it.</summary>
    public const float MergeRadius = 24f;

    /// <summary>How close a player walks to a stack to collect it without a key press.</summary>
    public const float AutoCollectRadius = 32f;

    /// <summary>How long a new stack lies before walking over it collects it.</summary>
    public const ulong AutoCollectGraceTicks = 12UL;

    /// <summary>How far the dropper must walk from a stack it threw away before walking over it collects it again.</summary>
    public const float DropperRearmRadius = 48f;

    /// <summary>Gets whether this is a gold or diamond pile rather than an item stack.</summary>
    public bool IsCurrency => this.Currency != 0;

    /// <summary>Gets a value indicating whether a killed monster left this for <see cref="OwnerCharacterId"/> (ADR-104 D4).</summary>
    public bool IsKillLoot { get; init; }

    /// <summary>Gets a value indicating whether a felled or mined prop dropped this, so it exists only as long as its chunk says the prop is gone.</summary>
    public bool IsFromProp { get; init; }

    /// <summary>Gets whether the stack is still reserved for its owner at <paramref name="tick"/>.</summary>
    public bool IsProtectedAt(ulong tick) => this.OwnerCharacterId != Guid.Empty && tick < this.ProtectedUntilTick;

    /// <summary>Gets the protection left at <paramref name="tick"/> in milliseconds, at <paramref name="tickRate"/> ticks a second.</summary>
    public uint ProtectionMillisecondsAt(ulong tick, ushort tickRate) => this.IsProtectedAt(tick)
        ? (uint)Math.Min(uint.MaxValue, (this.ProtectedUntilTick - tick) * 1000UL / Math.Max((ushort)1, tickRate))
        : 0U;

    /// <summary>Gets whether character <paramref name="characterId"/> may pick the stack up at <paramref name="tick"/>.</summary>
    public bool CanBePickedUpBy(Guid characterId, ulong tick) => !this.IsProtectedAt(tick) || characterId == this.OwnerCharacterId;

    /// <summary>Gets whether a fetching pet of <paramref name="owner"/> may bring it: kill loot still reserved for that character (ADR-104 D4).</summary>
    public bool IsFetchableBy(Guid owner, ulong tick) => this.IsKillLoot && this.OwnerCharacterId == owner && this.IsProtectedAt(tick);

    /// <summary>Gets whether <paramref name="collector"/>, this far from it, picks the stack up by walking.</summary>
    public bool IsCollectedByWalking(Guid collector, ulong tick, float distanceSq) =>
        (collector == Guid.Empty || this.DroppedBy != collector || this.DropperRearmed) &&
        tick >= this.SpawnTick + AutoCollectGraceTicks &&
        distanceSq <= AutoCollectRadius * AutoCollectRadius;

    /// <summary>Arms the stack again for the character who threw it, once that character has walked far enough from it.</summary>
    public bool TryRearm(Guid collector, float distanceSq, out GroundDrop rearmed)
    {
        bool left = collector != Guid.Empty && this.DroppedBy == collector && distanceSq > DropperRearmRadius * DropperRearmRadius;
        rearmed = left ? this with { DropperRearmed = true } : this;
        return left;
    }

    /// <summary>
    /// Takes <paramref name="item"/>, dropped this far from the stack, into it when it is a free stack of the same stackable
    /// item with room. <paramref name="leftOver"/> is what does not fit.
    /// </summary>
    public bool TryTakeIn(in ItemSlot item, bool fromProp, float distanceSq, int maxStack, out GroundDrop merged, out int leftOver)
    {
        if (this.OwnerCharacterId != Guid.Empty || this.IsCurrency ||
            this.Item.ItemId != item.ItemId || !this.Item.IsStackable || this.Item.Quantity >= maxStack ||
            distanceSq > MergeRadius * MergeRadius)
        {
            merged = this;
            leftOver = item.Quantity;
            return false;
        }

        int added = Math.Min(maxStack - this.Item.Quantity, item.Quantity);
        merged = this with { Item = this.Item with { Quantity = this.Item.Quantity + added }, IsFromProp = this.IsFromProp || fromProp };
        leftOver = item.Quantity - added;
        return true;
    }
}
