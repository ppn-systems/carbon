// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using Carbon.Economy.Treasure;
using Carbon.Items.Catalog;
using Carbon.Items.Definitions;
using Carbon.Primitives.Random;

namespace Carbon.Economy.Chests;

/// <summary>What one kind of chest rolls from.</summary>
public sealed class ChestLootPool
{
    private ChestLootPool(ImmutableArray<ChestLootEntry> entries)
    {
        this.Entries = entries;
        foreach (ChestLootEntry entry in entries)
        {
            this.TotalWeight += entry.Weight;
        }
    }

    /// <summary>Gets the entries, never none.</summary>
    public ImmutableArray<ChestLootEntry> Entries { get; }

    /// <summary>Gets the sum of the weights.</summary>
    public int TotalWeight { get; }

    /// <summary>Draws one entry by weight.</summary>
    public ChestLootEntry Pick(ref DeterministicRandom random)
    {
        WeightedPick pick = WeightedPick.Draw(this.TotalWeight, ref random);
        foreach (ChestLootEntry entry in this.Entries)
        {
            if (pick.Takes(entry.Weight))
            {
                return entry;
            }
        }

        return this.Entries[^1];
    }

    /// <summary>Judges the entries a document lists and builds them against the items.</summary>
    /// <param name="entries">What the document lists.</param>
    /// <param name="items">The items.</param>
    /// <param name="file">The document, for the message.</param>
    /// <param name="chest">What the chest is called in the message.</param>
    /// <exception cref="InvalidDataException">The pool is empty, or an entry names no item or has a bad number.</exception>
    internal static ChestLootPool Compile(IReadOnlyList<TreasureLootEntry>? entries, ItemCatalog items, string file, string chest)
    {
        if (entries is not { Count: > 0 })
        {
            throw new InvalidDataException($"{file}: a {chest} needs things to hold.");
        }

        ImmutableArray<ChestLootEntry>.Builder pool = ImmutableArray.CreateBuilder<ChestLootEntry>(entries.Count);
        foreach (TreasureLootEntry entry in entries)
        {
            if (!items.TryGetByCode(entry.Item ?? string.Empty, out ItemCatalogEntry? item) || item.Id is 0U or > ushort.MaxValue)
            {
                throw new InvalidDataException($"{file}: {chest} names unknown item '{entry.Item}'.");
            }

            if (entry.Weight is < 1 or > 100_000 || entry.Min < 1 || entry.Max < entry.Min || entry.Max > Math.Max(1, item.MaxStack))
            {
                throw new InvalidDataException($"{file}: {chest} entry '{entry.Item}' is invalid.");
            }

            pool.Add(new ChestLootEntry(item, entry.Weight, entry.Min, entry.Max));
        }

        return new ChestLootPool(pool.MoveToImmutable());
    }
}
