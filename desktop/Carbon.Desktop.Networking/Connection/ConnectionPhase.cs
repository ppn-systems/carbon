// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Networking.Connection;

/// <summary>What state the TCP side of the connection is in.</summary>
internal enum ConnectionPhase : byte
{
    /// <summary>No link, and nothing brings one back.</summary>
    Offline,

    /// <summary>The player's own sign-in is opening a link.</summary>
    Connecting,

    /// <summary>A link is open and nothing has signed in on it.</summary>
    Linked,

    /// <summary>Signed in on the open link; no hero is in the world yet.</summary>
    SignedIn,

    /// <summary>Signed in, and the hero is in the world.</summary>
    InWorld,

    /// <summary>The link of a hero in the world is gone and the player has not been told.</summary>
    Lost,

    /// <summary>The player has been told, and the next reconnect waits for its time.</summary>
    Waiting,

    /// <summary>A reconnect is running: its link is open or opening, and the hero is not back yet.</summary>
    Reconnecting,

    /// <summary>The server gave the hero to a newer connection (ADR-138).</summary>
    Dismissed,

    /// <summary>The server no longer accepts the remembered sign-in.</summary>
    GivenUp,

    /// <summary>The session is over; nothing connects again.</summary>
    ShutDown,
}
