// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Desktop.Abstractions.Singleplayer.Lan;

/// <summary>The door of the local world as its host last reported it (ADR-203 D1, D6). Never changes once made.</summary>
/// <param name="State">Whether others may join.</param>
/// <param name="Guests">The names of those who are in besides the owner.</param>
/// <param name="Addresses">Where this machine is reached; empty while the world is not open.</param>
/// <param name="Port">The port guests connect to; 0 while the world is not open.</param>
public sealed record LanStatus(LanDoorState State, IReadOnlyList<string> Guests, IReadOnlyList<LanAddress> Addresses, ushort Port)
{
    /// <summary>Gets the status of a world nobody else may join.</summary>
    public static LanStatus Closed { get; } = new(LanDoorState.Closed, [], [], 0);
}
