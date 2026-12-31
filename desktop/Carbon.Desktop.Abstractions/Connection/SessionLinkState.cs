// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Desktop.Abstractions.Connection;

/// <summary>The player-facing state of the link to the game server.</summary>
public enum SessionLinkState : byte
{
    /// <summary>The control channel is connected.</summary>
    Online,

    /// <summary>The link of a hero in a world dropped and it is not back yet: a try is running, or the next one is waited for.</summary>
    Reconnecting,

    /// <summary>Not connected, and nothing is being brought back.</summary>
    Offline,

    /// <summary>The server refused the reconnect sign-in; the session cannot recover and the player must sign in again.</summary>
    SignedOut,

    /// <summary>The hero was entered from another place, which ended this session; it does not reconnect.</summary>
    PlayedElsewhere,

    /// <summary>The owner of the local world shut it or left it; it does not reconnect.</summary>
    HostClosedWorld,

    /// <summary>The owner of the local world sent this player out; it does not reconnect.</summary>
    SentOutByHost,
}
