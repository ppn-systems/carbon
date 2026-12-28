// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items.Smelting;

using System;

namespace Carbon.Desktop.Abstractions.World.Smelting;

/// <summary>
/// Furnace smelting (ADR-053), as the client sees it: the furnace the server last pushed for the open window, and the
/// requests the window sends. The server validates every request and pushes the furnace state back.
/// </summary>
public interface IFurnaceSession
{
    /// <summary>Gets the open furnace, or <see langword="null"/> when no furnace window is open.</summary>
    FurnaceView? Active { get; }

    /// <summary>
    /// Gets the time on the clock <see cref="FurnaceView.ReceivedAt"/> is stamped on, which stands while a local world is
    /// paused (ADR-199).
    /// </summary>
    DateTimeOffset Now => DateTimeOffset.UtcNow;

    /// <summary>Asks to open the furnace on a tile; the window opens when its state arrives.</summary>
    /// <param name="tileX">World tile X of the furnace.</param>
    /// <param name="tileY">World tile Y of the furnace.</param>
    /// <returns><see langword="true"/> when the request was sent.</returns>
    bool TryOpen(int tileX, int tileY);

    /// <summary>Puts a bag stack (or <paramref name="quantity"/> of it, 0 = all) into a furnace slot of the open furnace.</summary>
    /// <param name="slot">The furnace slot.</param>
    /// <param name="bagSlot">The bag slot.</param>
    /// <param name="quantity">Units to put; 0 puts the whole stack.</param>
    /// <param name="expectedItemId">Item id in the bag slot.</param>
    /// <returns><see langword="true"/> when the request was sent.</returns>
    bool TryPut(FurnaceSlot slot, ushort bagSlot, ushort quantity, ushort expectedItemId);

    /// <summary>Takes a whole furnace slot of the open furnace into the bag.</summary>
    /// <param name="slot">The furnace slot.</param>
    /// <param name="expectedItemId">Item id the window shows in it.</param>
    /// <returns><see langword="true"/> when the request was sent.</returns>
    bool TryTake(FurnaceSlot slot, ushort expectedItemId);

    /// <summary>Closes the window and stops the furnace updates.</summary>
    void Close();
}
