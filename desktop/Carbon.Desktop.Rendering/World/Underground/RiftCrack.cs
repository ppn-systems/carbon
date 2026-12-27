// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.World.Terrain.Underground;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Rift;

namespace Carbon.Desktop.Rendering.World.Underground;

/// <summary>
/// The one crack that splits a rift room from wall to wall, south of its seal, and the colour of the room's number that
/// glows in it. Its course is a pure function of the room, in world units from the room's origin.
/// </summary>
internal static class RiftCrack
{
    /// <summary>How many bends the crack has: its points lie one tile apart, wall to wall.</summary>
    public const int Points = RiftArenaLayout.RoomSize + 1;

    private const float Row = 13.5f * 32f;
    private const float Wander = 36f;
    private const uint Salt = 53u;

    private static readonly ColorRgba[] s_colors =
    [
        new(0x2D, 0xD4, 0xBF), new(0xC0, 0x84, 0xFC), new(0xFB, 0x92, 0x3C), new(0xF4, 0x3F, 0x5E),
    ];

    /// <summary>Gets the colour of a room by its number from 1.</summary>
    public static ColorRgba ColorOf(int room) => s_colors[Math.Clamp(room - 1, 0, s_colors.Length - 1)];

    /// <summary>Gets point <paramref name="index"/> of the crack of a room.</summary>
    public static Vector2 PointAt(int room, int index)
    {
        float wander = (CellHash.Unit(index, room, Salt) - 0.5f) * 2f * Wander;
        return new Vector2(index * 32f, Row + wander);
    }
}
