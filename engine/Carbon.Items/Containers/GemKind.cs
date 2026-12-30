// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Items.Containers;

/// <summary>The twelve gems (ADR-093 D2, ADR-198). The names are the <c>gems.json</c> <c>kind</c> values; never renumber one.</summary>
public enum GemKind : byte
{
    /// <summary>Red.</summary>
    Ruby = 0,

    /// <summary>Blue.</summary>
    Sapphire = 1,

    /// <summary>Green.</summary>
    Emerald = 2,

    /// <summary>Yellow.</summary>
    Topaz = 3,

    /// <summary>Purple.</summary>
    Amethyst = 4,

    /// <summary>Orange.</summary>
    Citrine = 5,

    /// <summary>Cyan.</summary>
    Aquamarine = 6,

    /// <summary>White.</summary>
    Pearl = 7,

    /// <summary>Dark red.</summary>
    Garnet = 8,

    /// <summary>Teal.</summary>
    Turquoise = 9,

    /// <summary>Pale green.</summary>
    Jade = 10,

    /// <summary>Black.</summary>
    Onyx = 11,
}
