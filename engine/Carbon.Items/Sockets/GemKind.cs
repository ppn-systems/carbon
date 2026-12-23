// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Items.Sockets;

/// <summary>The five gems (ADR-093 D2). The names are the <c>gems.json</c> <c>kind</c> values; never renumber one.</summary>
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
}
