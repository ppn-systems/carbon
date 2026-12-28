// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Items.Sockets.Config;

/// <summary>The <c>drill</c> block of <c>gems.json</c> (ADR-197 D6).</summary>
public sealed class GemDrillDefinition
{
    /// <summary>Gets or sets the item code of the drill bit one attempt takes.</summary>
    public string Bit { get; set; } = string.Empty;

    /// <summary>Gets or sets the chance of opening each socket, the first socket first.</summary>
    public IReadOnlyList<float> Chances { get; set; } = [];

    /// <summary>Gets or sets the gold of one attempt per item tier, starting at tier 1.</summary>
    public IReadOnlyList<long> GoldByTier { get; set; } = [];
}
