// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.World.Underground;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Caverns.Kinds;

namespace Carbon.Desktop.Rendering.World.Terrain.Underground;

/// <summary>The colours of one kind of floor: two calm tones, the joint between slabs and the mark on it.</summary>
internal readonly record struct FloorStyle(ColorRgba Tone, ColorRgba ToneOther, ColorRgba Joint, ColorRgba Lit, ColorRgba Dark)
{
    /// <summary>Gets the floor of a place; a cave's and a crypt's floor has the tones of its kind of mine.</summary>
    public static FloorStyle Of(UndergroundPlace place, MineKind mine) => place switch
    {
        UndergroundPlace.Crypt => MineStones.Tint(
            new FloorStyle(
                new(0x45, 0x43, 0x55), new(0x3F, 0x3D, 0x4E), new(0x2D, 0x2B, 0x3C), new(0x58, 0x55, 0x6E), new(0x30, 0x2F, 0x40)),
            mine),
        UndergroundPlace.RiftRoom => new(
            new(0x3E, 0x3B, 0x4B), new(0x38, 0x35, 0x45), new(0x23, 0x20, 0x30), new(0x50, 0x4C, 0x62), new(0x2C, 0x29, 0x39)),
        UndergroundPlace.TowerArena => new(
            new(0x43, 0x47, 0x59), new(0x3E, 0x42, 0x54), new(0x2C, 0x2F, 0x40), new(0x55, 0x5A, 0x70), new(0x31, 0x34, 0x44)),
        UndergroundPlace.Cave or UndergroundPlace.None or _ => MineLooks.Of(mine).Floor,
    };
}
