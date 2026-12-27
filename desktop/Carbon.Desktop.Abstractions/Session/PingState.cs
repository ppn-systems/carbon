// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Abstractions.Session;

/// <summary>Whether there is a ping to show.</summary>
public enum PingState : byte
{
    /// <summary>Nothing measures: there is no server, so nothing shows.</summary>
    None,

    /// <summary>There is a server and no number: the link is broken or being rebuilt, or nothing has answered.</summary>
    Unknown,

    /// <summary>There is a number.</summary>
    Measured,
}
