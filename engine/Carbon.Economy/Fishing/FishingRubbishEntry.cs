// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Economy.Fishing;

/// <summary>The <c>rubbish</c> block of <c>fishing.json</c> (ADR-209).</summary>
public sealed record FishingRubbishEntry
{
    /// <summary>Gets or sets the chance of rubbish by water depth tier (<c>Shore</c> to <c>Abyss</c>), on the first rod.</summary>
    public IReadOnlyDictionary<string, float> Chance { get; set; } = new Dictionary<string, float>();

    /// <summary>Gets or sets the item codes of the rubbish, each as likely as the others.</summary>
    public IReadOnlyList<string> Items { get; set; } = [];
}
