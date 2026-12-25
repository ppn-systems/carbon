// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Abstractions.Session;

/// <summary>The player-facing state of the link to the game server.</summary>
public enum SessionLinkState : byte
{
    /// <summary>The control channel is connected.</summary>
    Online,

    /// <summary>The control channel dropped and a reconnect attempt is in flight.</summary>
    Reconnecting,

    /// <summary>The control channel dropped and the client is waiting for the next reconnect attempt.</summary>
    Offline,

    /// <summary>The server refused the reconnect sign-in; the session cannot recover and the player must sign in again.</summary>
    SignedOut,

    /// <summary>The hero was entered from another place, which ended this session; it does not reconnect.</summary>
    PlayedElsewhere,
}
