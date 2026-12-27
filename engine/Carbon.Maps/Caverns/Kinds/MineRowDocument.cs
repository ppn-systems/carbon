// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Maps.Caverns.Kinds;

/// <summary>One kind of mine.</summary>
internal sealed class MineRowDocument
{
    public string? Id { get; init; }

    public List<string>? Biomes { get; init; }

    /// <summary>One favoured ore for each band.</summary>
    public List<string>? Favours { get; init; }

    public List<MineReplaceDocument>? Replaces { get; init; }

    public List<MineScatterDocument>? Scatter { get; init; }

    public List<MineRowTrapDocument>? Traps { get; init; }

    /// <summary>The weight a species gains in this kind's mines, over what every mine gives it.</summary>
    public Dictionary<string, float>? Monsters { get; init; }
}
