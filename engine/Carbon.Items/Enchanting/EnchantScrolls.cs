// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;

namespace Carbon.Items.Enchanting;

/// <summary>
/// The scrolls of the enchanting table (ADR-052): which item is which grade of Enchanting Scroll, what tiers it reaches and
/// how it rolls ranks, and the Cleansing and Reroll Scrolls. Every query is allocation-free.
/// </summary>
public sealed class EnchantScrolls
{
    private readonly Dictionary<uint, ScrollEntry> _scrolls;
    private readonly int[] _rerollWeights;

    internal EnchantScrolls(Dictionary<uint, ScrollEntry> scrolls, uint cleansingScrollId, uint rerollScrollId, int[] rerollWeights)
    {
        _scrolls = scrolls;
        this.CleansingScrollId = cleansingScrollId;
        this.RerollScrollId = rerollScrollId;
        _rerollWeights = rerollWeights;
    }

    /// <summary>Gets the Cleansing Scroll item id (<c>0</c> when none).</summary>
    public uint CleansingScrollId { get; }

    /// <summary>Gets the Reroll Scroll item id (<c>0</c> when none).</summary>
    public uint RerollScrollId { get; }

    /// <summary>Gets the grade of Enchanting Scroll <paramref name="itemId"/>.</summary>
    /// <param name="itemId">Item id.</param>
    /// <returns>The grade, or <see cref="ScrollGrade.None"/> when it is not an Enchanting Scroll.</returns>
    public ScrollGrade GetScrollGrade(uint itemId) =>
        _scrolls.TryGetValue(itemId, out ScrollEntry entry) ? entry.Grade : ScrollGrade.None;

    /// <summary>Gets the Enchanting Scroll item of <paramref name="grade"/>.</summary>
    /// <param name="grade">Scroll grade.</param>
    /// <returns>The item id, or <c>0</c> when no scroll has that grade.</returns>
    public uint GetScrollItemId(ScrollGrade grade)
    {
        foreach (KeyValuePair<uint, ScrollEntry> scroll in _scrolls)
        {
            if (scroll.Value.Grade == grade)
            {
                return scroll.Key;
            }
        }

        return 0U;
    }

    /// <summary>Gets whether Enchanting Scroll <paramref name="scrollItemId"/> works on an item of <paramref name="itemTier"/>.</summary>
    /// <param name="scrollItemId">Scroll item id.</param>
    /// <param name="itemTier">Item tier.</param>
    /// <returns><see langword="true"/> when the scroll reaches the tier.</returns>
    public bool ScrollReachesTier(uint scrollItemId, int itemTier) =>
        _scrolls.TryGetValue(scrollItemId, out ScrollEntry entry) && (entry.MaxItemTier == 0 || itemTier <= entry.MaxItemTier);

    /// <summary>Gets the highest item tier Enchanting Scroll <paramref name="scrollItemId"/> works on.</summary>
    /// <param name="scrollItemId">Scroll item id.</param>
    /// <returns>The tier, or <c>0</c> when the scroll reaches every tier or is not an Enchanting Scroll.</returns>
    public int GetMaxItemTier(uint scrollItemId) => _scrolls.TryGetValue(scrollItemId, out ScrollEntry entry) ? entry.MaxItemTier : 0;

    /// <summary>Gets the rank weights (I..V) of Enchanting Scroll <paramref name="scrollItemId"/>.</summary>
    /// <param name="scrollItemId">Scroll item id.</param>
    /// <returns>The weights, or empty for an unknown scroll.</returns>
    public ReadOnlySpan<int> GetRankWeights(uint scrollItemId) =>
        _scrolls.TryGetValue(scrollItemId, out ScrollEntry entry) ? entry.Weights : [];

    /// <summary>Gets the rank weights (I..V) of a Reroll Scroll.</summary>
    public ReadOnlySpan<int> RerollWeights => _rerollWeights;
}
