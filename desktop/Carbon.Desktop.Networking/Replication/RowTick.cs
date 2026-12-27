// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Networking.Replication;

/// <summary>
/// The server tick of the last row taken for one body: an older row is refused whole (ADR-169). An equal tick counts,
/// because one tick can come in several slices. A spawn carries no tick, so a row is compared with rows only.
/// </summary>
internal struct RowTick
{
    private ulong _last;

    /// <summary>Takes the row of <paramref name="serverTick"/> unless a newer one was taken before.</summary>
    public bool Takes(ulong serverTick)
    {
        if (serverTick < _last)
        {
            return false;
        }

        _last = serverTick;
        return true;
    }
}
