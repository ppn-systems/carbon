// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Desktop.Abstractions.World.Exploration;

/// <summary>Waystones and shrines (ADR-126).</summary>
public interface ITravelSession
{
    /// <summary>Gets the last waystone answer.</summary>
    WaystoneView Waystones { get; }

    /// <summary>Gets the shrines used today.</summary>
    ShrineView Shrines { get; }

    /// <summary>Gets the player's own journey being prepared.</summary>
    JourneyView Journey { get; }

    /// <summary>Asks where the waystone used leads.</summary>
    bool TryListWaystones(int tileX, int tileY);

    /// <summary>Renames the waystone used.</summary>
    bool TryRenameWaystone(int tileX, int tileY, string name);

    /// <summary>Kneels at the shrine on the tile.</summary>
    bool TryPray(int tileX, int tileY);
}
