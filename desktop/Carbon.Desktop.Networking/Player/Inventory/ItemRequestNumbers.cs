// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Networking.Player.Inventory;

/// <summary>
/// The number each request about an item carries, one count for the bag, the forge and the lucky wheel. The server reads
/// it nowhere; the wire keeps it.
/// </summary>
internal sealed class ItemRequestNumbers
{
    private ushort _last;

    /// <summary>Gets the number of the next request.</summary>
    public ushort Next() => ++_last;
}
