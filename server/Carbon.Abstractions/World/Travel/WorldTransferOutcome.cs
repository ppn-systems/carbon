// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Worlds;

namespace Carbon.Abstractions.World.Travel;

/// <summary>
/// Result of attempting to transfer an active player across world zones via a portal or airship dock (ADR-050).
/// </summary>
public readonly record struct WorldTransferOutcome(
    OpStatus Status,
    string WorldId = "",
    WorldKind WorldKind = WorldKind.Overworld,
    string GeneratorKind = "",
    ulong WorldSeed = 0UL,
    float TileSize = 32f,
    float Frequency = 0.02f,
    float PositionX = 0f,
    float PositionY = 0f,
    ulong PlayerNetworkId = 0UL,
    ulong ServerTick = 0UL)
{
    /// <summary>Gets the rule of a world that refused the journey, if one did.</summary>
    public JourneyRefusal Refusal { get; init; }

    /// <summary>
    /// Gets whether the traveller is told by a push instead of a reply: a journey by hand was begun or refused (ADR-187 D6).
    /// </summary>
    public bool Told { get; init; }

    /// <summary>The outcome of a journey that is prepared first.</summary>
    public static WorldTransferOutcome Preparing() => new(OpStatus.Ok) { Told = true };

    /// <summary>Creates a failed transfer outcome with the given status.</summary>
    public static WorldTransferOutcome Failed(OpStatus status) => new(status);
}
