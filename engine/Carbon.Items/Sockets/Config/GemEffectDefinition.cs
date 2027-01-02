// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Items.Sockets.Config;

/// <summary>A stat and its percent per gem level.</summary>
public sealed class GemEffectDefinition
{
    /// <summary>Gets or sets the stat.</summary>
    public GemStat Stat { get; set; }

    /// <summary>Gets or sets the percent of each level, level I first.</summary>
    public IReadOnlyList<float> Values { get; set; } = [];
}
