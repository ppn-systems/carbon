// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Abstractions.Commands;

/// <summary>
/// Port disconnecting a live client session and its paired datagram channel on moderation or administrative action.
/// </summary>
public interface IConnectionDisconnectPort
{
    /// <summary>Closes <paramref name="connectionId"/> with a diagnostic <paramref name="reason"/>.</summary>
    void DisconnectSession(ulong connectionId, string reason);
}
