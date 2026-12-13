// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common;

namespace Carbon.Desktop.Abstractions.World.Storage;

/// <summary>
/// Storage chests (ADR-072), as the client sees them: opens/closes the chest window, tracks the latest pushed
/// <see cref="ChestView"/>, and forwards bag/chest transfer requests to the server.
/// </summary>
public interface IChestSession
{
    /// <summary>Gets the currently open chest view, or <see langword="null"/> when closed or waiting on open.</summary>
    ChestView? Active { get; }

    /// <summary>Asks the server to open the chest at (<paramref name="tileX"/>, <paramref name="tileY"/>).</summary>
    bool TryOpen(int tileX, int tileY);

    /// <summary>Moves items from <paramref name="bagSlot"/> into <paramref name="chestSlot"/> (<see cref="byte.MaxValue"/> to auto-place).</summary>
    bool TryPut(byte chestSlot, ushort bagSlot, ushort quantity, ushort expectedItemId);

    /// <summary>Moves items from <paramref name="chestSlot"/> into <paramref name="bagSlot"/> (<see cref="ushort.MaxValue"/> for first free bag space).</summary>
    bool TryTake(byte chestSlot, ushort bagSlot, ushort quantity, ushort expectedItemId);

    /// <summary>Closes the chest window and tells the server to stop pushing updates.</summary>
    void Close();

    /// <summary>Takes and clears any pending chest-open failure status (e.g. <see cref="OpStatus.Forbidden"/>).</summary>
    OpStatus TryTakeOpenFailure() => OpStatus.Ok;
}
