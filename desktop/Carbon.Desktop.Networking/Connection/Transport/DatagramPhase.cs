// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Networking.Connection.Transport;

/// <summary>What state the UDP side of the connection is in.</summary>
internal enum DatagramPhase : byte
{
    /// <summary>Not bound; the next bind waits for its time.</summary>
    Waiting,

    /// <summary>A bind is running.</summary>
    Binding,

    /// <summary>Bound over the signed-in link.</summary>
    Bound,
}
