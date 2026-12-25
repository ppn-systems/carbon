// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Structures;

/// <summary>Deterministic per-tile variety: the same coordinate always gives the same hash and tint.</summary>
internal static class TileVariation
{
    /// <summary>Mixes a coordinate into a hash.</summary>
    public static uint TileHash(int x, int y)
    {
        unchecked
        {
            uint h = ((uint)x * 0x9E3779B1U) ^ ((uint)y * 0x85EBCA77U);
            h ^= h >> 16;
            h *= 0x7FEB352DU;
            h ^= h >> 15;
            return h;
        }
    }

    /// <summary>Lightens or darkens a colour by at most <paramref name="deltaRange"/>, as the hash says.</summary>
    public static ColorRgba VaryColor(ColorRgba c, uint hash, int deltaRange)
    {
        int span = (deltaRange * 2) + 1;
        int delta = (int)(hash % (uint)span) - deltaRange;
        return new ColorRgba(
            (byte)Math.Clamp(c.R + delta, 0, 255),
            (byte)Math.Clamp(c.G + delta, 0, 255),
            (byte)Math.Clamp(c.B + (delta / 2), 0, 255),
            c.A);
    }
}
