// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Items.Sockets.Config;

/// <summary>JSON shape of <c>resources/config/gems.json</c> (ADR-093). Compiled by <see cref="GemCatalog"/>.</summary>
public sealed class GemDocument
{
    /// <summary>Gets or sets the document version.</summary>
    public int Version { get; set; }

    /// <summary>Gets or sets the sockets of a weapon or armor piece per item tier, starting at tier 1.</summary>
    public IReadOnlyList<int> SocketsByTier { get; set; } = [];

    /// <summary>Gets or sets the gold to insert a gem, per tier of the item.</summary>
    public long InsertGoldPerTier { get; set; }

    /// <summary>Gets or sets how many times the insert fee a removal costs.</summary>
    public int RemoveCostMultiplier { get; set; }

    /// <summary>Gets or sets the item code a gem is cut from.</summary>
    public string RoughGem { get; set; } = string.Empty;

    /// <summary>Gets or sets how many gems one cut of a rough gem gives.</summary>
    public int CutCount { get; set; }

    /// <summary>Gets or sets how many equal gems combine into one of the next level.</summary>
    public int CombineCount { get; set; }

    /// <summary>Gets or sets the gold of one combination by the level it makes, level II first (ADR-226).</summary>
    public IReadOnlyList<long> CombineGold { get; set; } = [];

    /// <summary>Gets or sets what drilling a socket costs and how likely it is.</summary>
    public GemDrillDefinition? Drill { get; set; }

    /// <summary>Gets or sets the gem kinds.</summary>
    public IReadOnlyList<GemEntryDefinition> Gems { get; set; } = [];
}
