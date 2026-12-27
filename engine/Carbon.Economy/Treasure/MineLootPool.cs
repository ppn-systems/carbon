// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Immutable;

namespace Carbon.Economy.Treasure;

/// <summary>What one chest of the mines rolls from.</summary>
public sealed class MineLootPool
{
    internal MineLootPool(ImmutableArray<MineLootEntry> entries)
    {
        this.Entries = entries;
        foreach (MineLootEntry entry in entries)
        {
            this.TotalWeight += entry.Weight;
        }
    }

    /// <summary>Gets the entries.</summary>
    public ImmutableArray<MineLootEntry> Entries { get; }

    /// <summary>Gets the sum of the weights.</summary>
    public int TotalWeight { get; }
}
