// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Items.Containers;

namespace Carbon.Items.Sockets.Config;

/// <summary>One gem kind (<c>gems.json</c> <c>gems[]</c>).</summary>
public sealed class GemEntryDefinition
{
    /// <summary>Gets or sets the kind.</summary>
    public GemKind Kind { get; set; }

    /// <summary>Gets or sets the item code of each level, level I first.</summary>
    public IReadOnlyList<string> Items { get; set; } = [];

    /// <summary>Gets or sets what the gem does in a weapon.</summary>
    public GemEffectDefinition? Weapon { get; set; }

    /// <summary>Gets or sets what the gem does in armor.</summary>
    public GemEffectDefinition? Armor { get; set; }
}
