// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Travel;

namespace Carbon.Desktop.Abstractions.World.Travel;

/// <summary>Waystones and shrines (ADR-126).</summary>
public interface ITravelSession
{
    /// <summary>Gets the last waystone answer.</summary>
    WaystoneView Waystones { get; }

    /// <summary>Gets the shrines used today.</summary>
    ShrineView Shrines { get; }

    /// <summary>Gets the player's own journey being prepared.</summary>
    JourneyView Journey { get; }

    /// <summary>Sends a waystone command for the tile.</summary>
    bool TrySendWaystoneCommand(WaystoneCommandKind kind, int tileX, int tileY, string name);

    /// <summary>Kneels at the shrine on the tile.</summary>
    bool TryPray(int tileX, int tileY);
}
