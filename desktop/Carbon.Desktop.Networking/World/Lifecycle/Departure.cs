// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Networking.World.Lifecycle;

/// <summary>One parting, with what is known of the world it goes to.</summary>
/// <param name="Kind">Which parting.</param>
/// <param name="WorldId">The world a journey goes to.</param>
/// <param name="ServerTick">The tick a journey arrives at.</param>
internal readonly record struct Departure(Partings Kind, string? WorldId = null, ulong ServerTick = 0UL);
