// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Networking.Session;

/// <summary>Every way a session parts from what it holds. The set is closed: a way in or out names one of these.</summary>
[Flags]
internal enum Partings
{
    /// <summary>None.</summary>
    None = 0,

    /// <summary>The link is lost; the session will try to come back.</summary>
    LinkLost = 1,

    /// <summary>The same hero asks again, over a new link.</summary>
    Return = 2,

    /// <summary>A hero asks to enter.</summary>
    Entry = 4,

    /// <summary>The server moves the hero to another world, when it says so; runs on the network thread.</summary>
    Journey = 8,

    /// <summary>The frame builds that other world.</summary>
    Arrival = 16,

    /// <summary>The character is left: a sign-out, another sign-in or the end of the client.</summary>
    SignOut = 32,
}

/// <summary>One parting, with what is known of the world it goes to.</summary>
/// <param name="Kind">Which parting.</param>
/// <param name="WorldId">The world a journey goes to.</param>
/// <param name="ServerTick">The tick a journey arrives at.</param>
internal readonly record struct Departure(Partings Kind, string? WorldId = null, ulong ServerTick = 0UL);
