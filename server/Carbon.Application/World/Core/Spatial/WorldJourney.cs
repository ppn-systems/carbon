// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Application.World.Core.Spatial;

/// <summary>One move of a player to another place.</summary>
/// <param name="ConnectionId">Who moves.</param>
/// <param name="TargetWorldId">The world they go to.</param>
/// <param name="Purpose">Why they move.</param>
internal readonly record struct WorldJourney(ulong ConnectionId, string TargetWorldId, WorldTransferPurpose Purpose)
{
    /// <summary>Gets where they arrive; without it the worlds decide from where they leave.</summary>
    public Vector2? Destination { get; init; }

    /// <summary>Gets the tile of the exit they use, which the source world checks.</summary>
    public (int X, int Y)? PortalTile { get; init; }

    /// <summary>Gets the tile of the stone a journey is made from, which the way back leads to (ADR-187 D7).</summary>
    public (int X, int Y)? Landmark { get; init; }

    /// <summary>Gets whether the traveller is weary of the road on arrival (ADR-187 D4).</summary>
    public bool Wearies { get; init; }

    /// <summary>Gets the war a fighter enters.</summary>
    public uint WarMatchId { get; init; }
}
