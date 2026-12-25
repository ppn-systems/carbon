// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Networking.Connection;

/// <summary>What the connection asks of the frame.</summary>
[Flags]
internal enum ConnectionDue : byte
{
    /// <summary>Nothing.</summary>
    None = 0,

    /// <summary>Tell the player, once, that the connection is lost.</summary>
    ReportLoss = 1,

    /// <summary>Start a reconnect, and report its end.</summary>
    Reconnect = 2,

    /// <summary>Bind UDP, and report how it ended.</summary>
    BindDatagram = 4,
}
