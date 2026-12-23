// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Maps.Farming;

/// <summary>JSON shape of <c>resources/config/farming_odds.json</c> (server-only, ADR-103 D6). Never served over config sync.</summary>
public sealed class FarmingOddsDocument
{
    /// <summary>Gets or sets the document version.</summary>
    public int Version { get; set; }

    /// <summary>Gets or sets the fewest produce of one harvest.</summary>
    public int ProduceMin { get; set; }

    /// <summary>Gets or sets the most produce of one harvest.</summary>
    public int ProduceMax { get; set; }

    /// <summary>Gets or sets the chance of a second seed, in percent.</summary>
    public int BonusSeedPercent { get; set; }
}
