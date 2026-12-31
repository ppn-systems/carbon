// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Menu.Browsing.Servers;

/// <summary>What one row of the server list is.</summary>
internal enum ServerRowKind
{
    /// <summary>A listed server.</summary>
    Server = 0,

    /// <summary>The heading of the worlds heard on the local network.</summary>
    NearbyHeading = 1,

    /// <summary>A world heard on the local network.</summary>
    NearbyWorld = 2,

    /// <summary>Says that no world is heard, or that none can be.</summary>
    NearbyNone = 3,
}
