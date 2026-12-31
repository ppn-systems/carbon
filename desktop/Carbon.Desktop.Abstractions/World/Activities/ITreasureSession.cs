// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Abstractions.World.Activities;

/// <summary>The hunt of a treasure map.</summary>
public interface ITreasureSession
{
    /// <summary>Gets the hunt as the server last described it.</summary>
    TreasureView View { get; }

    /// <summary>Asks to dig where the player stands.</summary>
    /// <returns><see langword="false"/> when no dig can be asked (<see cref="TreasureView.CanDig"/>), so nothing was.</returns>
    bool TryDig();

    /// <summary>Asks to give the hunt up.</summary>
    /// <returns><see langword="false"/> when there is no hunt, so nothing was asked.</returns>
    bool TryGiveUp();
}
