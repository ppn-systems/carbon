// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Items.Containers;
using Carbon.Items.Sockets;

namespace Carbon.Economy.Gems;

/// <summary>
/// Works out what combining all of one kind does (ADR-226): level by level from the lowest, so that what one level makes
/// counts towards the next, as far as the gold pays. The server acts on it and the client shows it.
/// </summary>
public static class GemCombining
{
    /// <summary>Quotes the combinations of one kind.</summary>
    /// <param name="gems">Gem rules.</param>
    /// <param name="held">How many loose gems of each level are carried, level I first.</param>
    /// <param name="gold">Gold there is to pay with.</param>
    /// <param name="change">Receives how the count of each level changes, level I first.</param>
    /// <returns>The quote.</returns>
    public static CombineQuote Quote(GemCatalog gems, ReadOnlySpan<int> held, long gold, Span<int> change)
    {
        ArgumentNullException.ThrowIfNull(gems);
        change.Clear();
        CombineQuote quote = default;
        for (int level = 1; level < Gem.Levels; level++)
        {
            long fee = gems.GetCombineGold(level + 1);
            int made = (held[level - 1] + change[level - 1]) / gems.CombineCount;
            if (fee > 0L)
            {
                made = (int)Math.Min(made, Math.Max(0L, gold - quote.Gold) / fee);
            }

            if (made <= 0)
            {
                continue;
            }

            change[level - 1] -= made * gems.CombineCount;
            change[level] += made;
            quote = new CombineQuote(quote.Count + made, quote.Gold + (made * fee), level + 1);
        }

        return quote;
    }

    /// <summary>Gets whether some level holds gems enough for a combination, whatever it costs.</summary>
    /// <param name="gems">Gem rules.</param>
    /// <param name="held">How many loose gems of each level are carried, level I first.</param>
    public static bool HasEnough(GemCatalog gems, ReadOnlySpan<int> held)
    {
        ArgumentNullException.ThrowIfNull(gems);
        for (int level = 1; level < Gem.Levels; level++)
        {
            if (held[level - 1] >= gems.CombineCount)
            {
                return true;
            }
        }

        return false;
    }
}
