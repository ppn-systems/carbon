// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Abstractions.Commands;

/// <summary>
/// Port disconnecting a live client session and its paired datagram channel on moderation or administrative action.
/// </summary>
public interface IConnectionDisconnectPort
{
    /// <summary>Closes <paramref name="connectionId"/> with a diagnostic <paramref name="reason"/>.</summary>
    void DisconnectSession(ulong connectionId, string reason);

    /// <summary>
    /// Closes every connection signed in to <paramref name="accountId"/> except <paramref name="keptConnectionId"/>
    /// (0 keeps none), also one that took a session over and never signed in itself.
    /// </summary>
    void DisconnectAccount(Guid accountId, ulong keptConnectionId, string reason);
}
