// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Common.Worlds;

namespace Carbon.App.Audio.Environment;

/// <summary>The world around the hero.</summary>
/// <param name="WorldId">Zone id (a change means portal or airship travel).</param>
/// <param name="WorldKind">Zone kind.</param>
/// <param name="Night">Whether it is night.</param>
/// <param name="Rain">How hard it rains and where the hero stands to hear it.</param>
/// <param name="TileSize">Size of a map tile in world pixels.</param>
/// <param name="Fires">Fires within earshot.</param>
/// <param name="DoorsMoved">Doors within earshot that opened or shut this frame (see <see cref="DoorSounds"/>).</param>
/// <param name="LandedStrikes">Lightning strikes that have landed.</param>
/// <param name="StrikePosition">Where the latest strike landed.</param>
/// <param name="Severed">Whether the link to the server is down, so that the world stands still.</param>
public readonly record struct Surroundings(
    string WorldId,
    WorldKind WorldKind,
    bool Night,
    Rainfall Rain,
    float TileSize,
    NearbyFires Fires,
    ReadOnlyMemory<DoorMove> DoorsMoved,
    uint LandedStrikes,
    Vector2 StrikePosition,
    bool Severed)
{
    /// <summary>Gets the middle of the shaft within earshot, or <see langword="null"/>.</summary>
    public Vector2? Shaft { get; init; }
}
