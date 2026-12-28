// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Contracts.Common.Discovery;

/// <summary>
/// What an open local world calls to its network every two seconds (ADR-203 D10). It holds no secret, no seed, no name
/// of a player and no path.
/// </summary>
/// <param name="WireVersion">The wire version of the world that calls.</param>
/// <param name="Name">What the world is called; empty when nothing of its name could be sent.</param>
/// <param name="Port">The TCP port it is joined on; the address is the sender's.</param>
/// <param name="Players">How many are in, the owner among them.</param>
/// <param name="Capacity">How many may be in.</param>
public readonly record struct LanCall(ushort WireVersion, string Name, ushort Port, byte Players, byte Capacity)
{
    /// <summary>The fixed port calls are sent to, next to those a local world takes.</summary>
    public const int ListenPort = 57212;

    /// <summary>The longest name in a call, in UTF-8 bytes.</summary>
    public const int MaxNameBytes = 144;

    /// <summary>The most a world that calls may hold, its owner among them; a call that says more is refused.</summary>
    public const int MaxCapacity = 8;

    /// <summary>The longest datagram a call can be.</summary>
    public const int MaxBytes = HeaderBytes + MaxNameBytes;

    /// <summary>The bytes of a call before its name.</summary>
    internal const int HeaderBytes = 11;

    /// <summary>Gets how long lies between two calls.</summary>
    public static TimeSpan Interval => TimeSpan.FromSeconds(2);
}
