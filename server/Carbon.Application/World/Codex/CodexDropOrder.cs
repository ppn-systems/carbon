// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Items.Catalog;
using Carbon.Items.Definitions;

namespace Carbon.Application.World.Codex;

/// <summary>
/// The order a monster's drops are told in: a boss's own piece, then its trophy, then the rest, each by item number. The
/// page shows the order it is sent.
/// </summary>
internal sealed class CodexDropOrder(ItemCatalog items, uint ownPiece, bool boss) : IComparer<ushort>
{
    private const string TrophyTag = "boss";

    public int Compare(ushort x, ushort y)
    {
        int rank = this.Rank(x).CompareTo(this.Rank(y));
        return rank != 0 ? rank : x.CompareTo(y);
    }

    private int Rank(ushort itemId) =>
        ownPiece != 0U && itemId == ownPiece ? 0
        : boss && this.IsTrophy(itemId) ? 1
        : 2;

    private bool IsTrophy(ushort itemId) =>
        items.TryGet(itemId, out ItemCatalogEntry? entry) && entry is not null && ConsumableRules.HasTag(entry, TrophyTag);
}
