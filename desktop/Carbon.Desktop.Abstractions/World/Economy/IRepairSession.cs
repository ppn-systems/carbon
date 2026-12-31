// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items.Forge;

namespace Carbon.Desktop.Abstractions.World.Economy;

/// <summary>
/// Repairing one item (ADR-028), as the client sees it: it sends the request and keeps the server's last answer for the
/// repair window's animation. The server checks and spends everything; the client never decides a repair.
/// </summary>
public interface IRepairSession
{
    /// <summary>Gets whether a request is waiting for the server's answer.</summary>
    bool IsPending { get; }

    /// <summary>Gets a counter that increases with every answer, so the window starts one result effect per answer.</summary>
    uint ResultSerial { get; }

    /// <summary>Gets the server's last answer.</summary>
    RepairOutcomeView LastResult { get; }

    /// <summary>Asks the server to repair <paramref name="steps"/> steps of the item in <paramref name="slotIndex"/> at <paramref name="venue"/>.</summary>
    /// <param name="slotIndex">Bag or equipment slot.</param>
    /// <param name="expectedItemId">Item the window shows in the slot.</param>
    /// <param name="steps">Steps to buy.</param>
    /// <param name="venue">Station or blacksmith.</param>
    /// <returns><see langword="false"/> when nothing was sent (not connected, a request already pending, or no steps).</returns>
    bool TryRepair(ushort slotIndex, ushort expectedItemId, byte steps, RepairVenue venue);
}
