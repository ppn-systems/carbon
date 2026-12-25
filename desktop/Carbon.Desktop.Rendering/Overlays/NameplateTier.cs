// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.Overlays;

/// <summary>How much a plate says.</summary>
internal enum NameplateTier : byte
{
    /// <summary>A rank diamond only.</summary>
    Pip,

    /// <summary>A small health bar without a name.</summary>
    SmallBar,

    /// <summary>Health bar, short name and rank diamonds.</summary>
    Named,

    /// <summary>Level, name and health bar: the target.</summary>
    Full,

    /// <summary>A name, with a bar while hurt: villagers, players and pets.</summary>
    Tag,
}
