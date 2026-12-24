// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common;
using Carbon.Contracts.Items;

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

    /// <summary>
    /// Asks the server for the totals of the chests in reach while a crafting or build window is open (ADR-123). Safe to
    /// call every frame: only a change is sent.
    /// </summary>
    void WatchStorage(StorageWatchPurpose purpose)
    {
    }

    /// <summary>Moves bag stacks into the chests in reach that hold the item, keeping the slots set in <paramref name="excludedSlots"/> (ADR-123).</summary>
    bool TryQuickStack(ulong excludedSlots) => false;

    /// <summary>Takes the outcome of the last quick stack: how many items moved, or <see langword="null"/> when none is waiting.</summary>
    int? TryTakeQuickStack() => null;
}
