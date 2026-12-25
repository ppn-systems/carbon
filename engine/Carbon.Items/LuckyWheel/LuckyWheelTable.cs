// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Serialization;

namespace Carbon.Items.LuckyWheel;

/// <summary>
/// Validated, immutable Lucky Wheel layout compiled from <c>resources/config/lucky_wheel.json</c> (ADR-082).
/// Held on <see cref="ItemRules"/> so the server and every synced client share identical wedge layouts and ticket costs
/// without ever exposing server drop-rate weights (<c>lucky_wheel_odds.json</c>, server-only).
/// </summary>
public sealed class LuckyWheelTable
{
    /// <summary>Minimum number of radial wedges supported on the wheel.</summary>
    public const int MinWedges = 6;

    /// <summary>Maximum number of radial wedges supported on the wheel.</summary>
    public const int MaxWedges = 24;

    /// <summary>Maximum rolls permitted in a single multi-spin batch.</summary>
    public const int MaxMultiSpinCount = 20;

    private readonly LuckyWheelWedge[] _wedges;

    private LuckyWheelTable(
        uint ticketItemId,
        string ticketItemCode,
        int singleSpinCost,
        int multiSpinCount,
        int multiSpinCost,
        LuckyWheelWedge[] wedges,
        int maxGoldPerSpin,
        int maxDiamondsPerSpin)
    {
        _wedges = wedges;
        this.TicketItemId = ticketItemId;
        this.TicketItemCode = ticketItemCode;
        this.SingleSpinCost = singleSpinCost;
        this.MultiSpinCount = multiSpinCount;
        this.MultiSpinCost = multiSpinCost;
        this.MaxGoldPerSpin = maxGoldPerSpin;
        this.MaxDiamondsPerSpin = maxDiamondsPerSpin;
    }

    /// <summary>Gets an empty placeholder table when no Lucky Wheel document is configured.</summary>
    public static LuckyWheelTable Empty { get; } = new(0U, string.Empty, 1, 10, 10, [], 0, 0);

    /// <summary>Gets the numeric item id of the spin ticket (<c>369</c> in shipped config).</summary>
    public uint TicketItemId { get; }

    /// <summary>Gets whether this table has at least one configured wedge.</summary>
    public bool IsConfigured => _wedges.Length > 0;

    /// <summary>Gets the symbolic item code of the spin ticket.</summary>
    public string TicketItemCode { get; }

    /// <summary>Gets the ticket cost of a single spin.</summary>
    public int SingleSpinCost { get; }

    /// <summary>Gets the number of rolls performed by a multi-spin batch.</summary>
    public int MultiSpinCount { get; }

    /// <summary>Gets the ticket cost of a multi-spin batch.</summary>
    public int MultiSpinCost { get; }

    /// <summary>Gets the highest Gold amount any single wedge can grant (used for pre-roll wallet headroom checks).</summary>
    public int MaxGoldPerSpin { get; }

    /// <summary>Gets the highest Diamond amount any single wedge can grant (used for pre-roll wallet headroom checks).</summary>
    public int MaxDiamondsPerSpin { get; }

    /// <summary>Gets the ordered clockwise radial wedges (<c>0..N-1</c>).</summary>
    public ReadOnlySpan<LuckyWheelWedge> Wedges => _wedges;

    /// <summary>Attempts to resolve the ticket cost for <paramref name="spinCount"/> (<c>1</c> or <see cref="MultiSpinCount"/>).</summary>
    public bool TryGetTicketCost(int spinCount, out int ticketCost)
    {
        ticketCost = this.GetTicketCost(spinCount);
        return ticketCost > 0;
    }

    /// <summary>Resolves the ticket cost for <paramref name="spinCount"/> (<c>1</c> or <see cref="MultiSpinCount"/>), or <c>-1</c> if unsupported.</summary>
    public int GetTicketCost(int spinCount)
    {
        if (spinCount == 1)
        {
            return this.SingleSpinCost;
        }

        return spinCount == this.MultiSpinCount ? this.MultiSpinCost : -1;
    }

    /// <summary>
    /// Checks a spin against the bag and takes its tickets out of <paramref name="bag"/> (none in Creative Mode). A spin
    /// needs one free slot per roll, counted after the tickets left, so a slot the last ticket frees counts.
    /// </summary>
    /// <param name="bag">A draft of the bag slots; the tickets leave it unless they are missing.</param>
    /// <param name="ticketCost">Tickets the spin costs.</param>
    /// <param name="spins">Rolls of the spin.</param>
    /// <param name="creative">Whether the player plays in Creative Mode.</param>
    public LuckyWheelSpinCheck CheckSpin(in InventoryDraft bag, int ticketCost, int spins, bool creative)
    {
        if (!creative)
        {
            if (bag.Count(this.TicketItemId) < ticketCost)
            {
                return LuckyWheelSpinCheck.MissingTickets;
            }

            _ = bag.Remove(this.TicketItemId, ticketCost);
        }

        return bag.FreeSlots < spins ? LuckyWheelSpinCheck.BagFull : LuckyWheelSpinCheck.Ok;
    }

    /// <summary>Parses, validates, and compiles a <c>lucky_wheel.json</c> document against <paramref name="items"/>.</summary>
    public static LuckyWheelTable LoadFromJson(string json, ItemCatalog items)
    {
        ArgumentNullException.ThrowIfNull(json);
        ArgumentNullException.ThrowIfNull(items);
        LuckyWheelDocument? document;
        try
        {
            document = JsonSerializer.Deserialize(json, ItemsJsonContext.Default.LuckyWheelDocument);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"lucky_wheel.json is malformed: {ex.Message}", ex);
        }

        return Compile(document ?? throw new InvalidDataException("lucky_wheel.json is empty."), items);
    }

    /// <summary>Validates and compiles <paramref name="document"/> against <paramref name="items"/>.</summary>
    public static LuckyWheelTable Compile(LuckyWheelDocument document, ItemCatalog items)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(items);

        if (document.Version < 1)
        {
            throw new InvalidDataException("lucky_wheel.json version must be >= 1.");
        }

        if (string.IsNullOrWhiteSpace(document.TicketItem) || !items.TryGetByCode(document.TicketItem, out ItemCatalogEntry? ticket))
        {
            throw new InvalidDataException($"lucky_wheel.json ticketItem '{document.TicketItem}' must exist in items.json.");
        }

        if (document.SingleSpinCost < 1 ||
            document.MultiSpinCount is < 2 or > MaxMultiSpinCount ||
            document.MultiSpinCost < 1)
        {
            throw new InvalidDataException("lucky_wheel.json requires singleSpinCost >= 1, 2 <= multiSpinCount <= 20, and multiSpinCost >= 1.");
        }

        IReadOnlyList<LuckyWheelWedgeDefinition> defs = document.Wedges ?? [];
        if (defs.Count is < MinWedges or > MaxWedges)
        {
            throw new InvalidDataException($"lucky_wheel.json wedges count must be between {MinWedges} and {MaxWedges}.");
        }

        LuckyWheelWedge[] wedges = new LuckyWheelWedge[defs.Count];
        HashSet<string> codes = new(StringComparer.Ordinal);
        int maxGold = 0;
        int maxDiamonds = 0;

        for (int i = 0; i < defs.Count; i++)
        {
            LuckyWheelWedgeDefinition def = defs[i];
            if (def.Id != i)
            {
                throw new InvalidDataException($"lucky_wheel.json wedge at index {i} must have id {i}, found {def.Id}.");
            }

            if (string.IsNullOrWhiteSpace(def.Code) || !codes.Add(def.Code))
            {
                throw new InvalidDataException($"lucky_wheel.json wedge code '{def.Code}' is empty or duplicated.");
            }

            if (def.Amount <= 0 || (def.Amount > ushort.MaxValue && def.RewardKind == LuckyWheelRewardKind.Item))
            {
                throw new InvalidDataException($"lucky_wheel.json wedge '{def.Code}' requires a positive amount.");
            }

            if (!Enum.IsDefined(def.RewardKind) || !Enum.IsDefined(def.Rarity))
            {
                throw new InvalidDataException($"lucky_wheel.json wedge '{def.Code}' has an unknown rewardKind or rarity.");
            }

            uint itemId = 0U;
            string itemCode = string.Empty;
            if (def.RewardKind == LuckyWheelRewardKind.Item)
            {
                if (string.IsNullOrWhiteSpace(def.Item) || !items.TryGetByCode(def.Item, out ItemCatalogEntry? prize))
                {
                    throw new InvalidDataException($"lucky_wheel.json wedge '{def.Code}' references unknown item '{def.Item}'.");
                }

                if (prize.Id == 0U || prize.Id > ushort.MaxValue)
                {
                    throw new InvalidDataException($"lucky_wheel.json wedge '{def.Code}' item '{def.Item}' id is out of ushort range.");
                }

                if (def.Amount > prize.MaxStack)
                {
                    throw new InvalidDataException($"lucky_wheel.json wedge '{def.Code}' amount {def.Amount} exceeds '{def.Item}' maxStack {prize.MaxStack}.");
                }

                itemId = prize.Id;
                itemCode = prize.Code;
            }
            else
            {
                if (!string.IsNullOrWhiteSpace(def.Item))
                {
                    throw new InvalidDataException($"lucky_wheel.json currency wedge '{def.Code}' must not specify an item code.");
                }

                if (def.RewardKind == LuckyWheelRewardKind.Gold)
                {
                    maxGold = Math.Max(maxGold, def.Amount);
                }
                else
                {
                    maxDiamonds = Math.Max(maxDiamonds, def.Amount);
                }
            }

            wedges[i] = new LuckyWheelWedge(
                (byte)i,
                def.Code,
                def.RewardKind,
                itemId,
                itemCode,
                def.Amount,
                def.Rarity,
                def.IsJackpot);
        }

        return new LuckyWheelTable(
            ticket.Id,
            ticket.Code,
            document.SingleSpinCost,
            document.MultiSpinCount,
            document.MultiSpinCost,
            wedges,
            maxGold,
            maxDiamonds);
    }
}
