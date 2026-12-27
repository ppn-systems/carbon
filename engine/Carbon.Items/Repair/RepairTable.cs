// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using Carbon.Contracts.Items.Forge;
using Carbon.Items.Containers;
using Carbon.Items.Enhancement;

namespace Carbon.Items.Repair;

/// <summary>
/// The repair rules of <c>repair.json</c> (ADR-028), built by <see cref="RepairCompiler"/>: the material family of every
/// repairable item and the quote of a repair. Immutable; the server and each synced client hold one per
/// <see cref="Catalog.ItemRules"/>, so the repair window shows exactly what the server spends.
/// </summary>
public sealed class RepairTable
{
    private readonly FrozenDictionary<uint, RepairableItem> _items;
    private readonly EnhancementTable _enhancement;

    internal RepairTable(
        FrozenDictionary<uint, RepairableItem> items,
        IReadOnlyList<RepairFamily> families,
        EnhancementTable enhancement,
        RepairPrices prices,
        RepairStationTiers stations,
        StrikeWear wear,
        DurabilityBands bands)
    {
        _items = items;
        _enhancement = enhancement;
        this.Families = families;
        this.Prices = prices;
        this.Stations = stations;
        this.Wear = wear;
        this.Bands = bands;
    }

    /// <summary>Gets every family.</summary>
    public IReadOnlyList<RepairFamily> Families { get; }

    /// <summary>Gets what a repair is priced with.</summary>
    public RepairPrices Prices { get; }

    /// <summary>Gets the tier each venue provides and how far it reaches.</summary>
    public RepairStationTiers Stations { get; }

    /// <summary>Gets how a combat strike wears an item.</summary>
    public StrikeWear Wear { get; }

    /// <summary>Gets the bands of a durability bar.</summary>
    public DurabilityBands Bands { get; }

    /// <summary>Gets the family of <paramref name="itemId"/>.</summary>
    /// <param name="itemId">Item id.</param>
    /// <param name="family">The family when the item is repairable.</param>
    /// <returns><see langword="true"/> for a repairable item.</returns>
    internal bool TryGetFamily(uint itemId, out RepairFamily? family)
    {
        bool found = _items.TryGetValue(itemId, out RepairableItem entry);
        family = found ? entry.Family : null;
        return found;
    }

    /// <summary>
    /// Quotes <paramref name="steps"/> repair steps of <paramref name="slot"/> at <paramref name="venue"/>. Checks the
    /// item only; the caller checks the station tier, materials and gold.
    /// </summary>
    /// <param name="slot">The item.</param>
    /// <param name="steps">Steps to buy (<c>1..</c><see cref="RepairQuote.StepsNeeded"/>).</param>
    /// <param name="venue">Where the repair happens (only <see cref="RepairVenue.Blacksmith"/> charges gold).</param>
    /// <param name="quote">The quote on success.</param>
    /// <returns><see cref="RepairError.None"/>, or why the item cannot be repaired that way.</returns>
    public RepairError TryQuote(in ItemSlot slot, int steps, RepairVenue venue, out RepairQuote quote)
    {
        quote = default;
        if (venue is not (RepairVenue.Station or RepairVenue.Blacksmith))
        {
            return RepairError.InvalidRequest;
        }

        if (slot.IsEmpty)
        {
            return RepairError.EmptySlot;
        }

        // ADR-035: an item is repairable only while it still has durability; at 0 it no longer exists.
        if (!_items.TryGetValue(slot.ItemId, out RepairableItem entry) || slot.Durability <= 0f)
        {
            return RepairError.NotRepairable;
        }

        float max = _enhancement.GetEffectiveMaxDurability(entry.Item.MaxDurability, ItemEnhancementPolicy.GetUpgradeLevel(in slot));
        float current = Math.Clamp(slot.Durability, 0f, max);
        float missing = max - current;
        if (missing <= 0f)
        {
            return RepairError.NotDamaged;
        }

        int stepPermille = this.Prices.StepPercent * 10;
        int missingPermille = (int)Math.Clamp(MathF.Ceiling(missing * 1000f / max), 1f, 1000f);
        int stepsNeeded = (missingPermille + stepPermille - 1) / stepPermille;
        if (steps < 1)
        {
            return RepairError.InvalidRequest;
        }

        if (steps > stepsNeeded)
        {
            return RepairError.TooManySteps;
        }

        // A full repair restores exactly what is missing; a partial one restores whole steps.
        float restored = steps == stepsNeeded ? missing : Math.Min(missing, max * steps * this.Prices.StepPercent / 100f);
        long fee = venue == RepairVenue.Blacksmith ? this.Prices.Smith.For(entry.Item, restored, max) : 0L;
        quote = new RepairQuote(
            entry.Family,
            slot.ItemId,
            venue,
            current,
            max,
            stepsNeeded,
            steps,
            restored,
            fee,
            this.Prices.MaterialScale(entry.Item.Tier, steps),
            100 * this.Prices.StepsPerFullRepair);
        return RepairError.None;
    }

    /// <summary>Quotes a full repair of <paramref name="slot"/> at <paramref name="venue"/>.</summary>
    /// <param name="slot">The item.</param>
    /// <param name="venue">Where the repair happens.</param>
    /// <param name="quote">The quote on success.</param>
    /// <returns><see cref="RepairError.None"/>, or why the item cannot be repaired.</returns>
    public RepairError TryQuoteFull(in ItemSlot slot, RepairVenue venue, out RepairQuote quote)
    {
        RepairError probe = this.TryQuote(in slot, 1, venue, out quote);
        return probe != RepairError.None || quote.StepsNeeded == 1 ? probe : this.TryQuote(in slot, quote.StepsNeeded, venue, out quote);
    }

    /// <summary>
    /// Returns the most steps of <paramref name="slot"/> that <paramref name="slots"/> and <paramref name="gold"/> pay
    /// for (0 when not even one): the "repair what I can" choice of a partial repair (ADR-028 D4).
    /// </summary>
    /// <param name="slot">The item.</param>
    /// <param name="venue">Where the repair happens.</param>
    /// <param name="slots">The player's inventory slots.</param>
    /// <param name="gold">The player's gold.</param>
    /// <returns>The affordable step count.</returns>
    public int GetAffordableSteps(in ItemSlot slot, RepairVenue venue, ReadOnlySpan<ItemSlot> slots, long gold)
    {
        if (this.TryQuote(in slot, 1, venue, out RepairQuote probe) != RepairError.None)
        {
            return 0;
        }

        for (int steps = probe.StepsNeeded; steps >= 1; steps--)
        {
            if (this.TryQuote(in slot, steps, venue, out RepairQuote quote) == RepairError.None &&
                quote.GoldFee <= gold && quote.IsCoveredBy(slots))
            {
                return steps;
            }
        }

        return 0;
    }
}
