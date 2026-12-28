// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Networking.Connection;

namespace Carbon.Desktop.Networking.Session;

/// <summary>
/// The client's side of a paused local world (ADR-199): the world's clock stands, and after a long pause the datagram
/// link is bound anew, as the server may have dropped one that carried nothing.
/// </summary>
/// <param name="clock">The time the world has lived.</param>
/// <param name="connection">The connection.</param>
internal sealed class SessionHold(PausableClock clock, ServerConnection connection)
{
    // Far under the server's datagram idle time: binding once too often costs a handshake, too late costs the movement.
    private static readonly TimeSpan s_mayHaveIdled = TimeSpan.FromSeconds(2);

    /// <summary>Gets whether the world stands.</summary>
    public bool IsHeld => clock.IsHeld;

    /// <summary>Holds the world, or lets it go on.</summary>
    public void Set(bool held)
    {
        if (clock.Hold(held) >= s_mayHaveIdled)
        {
            _ = connection.RenewDatagramAsync();
        }
    }
}
