// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Rendering.World.SeaPlaces;

/// <summary>
/// How a cell sits in the water: whether it is of a thing built or of the bed, how much of it shows against what is
/// under it, how high over the bed it stands and how far out from the middle of its place it lies.
/// </summary>
internal readonly record struct SeaSit(byte Bits)
{
    public const int Alphas = 8;

    public static SeaSit Of(bool built, int alpha, int height, int rim) => new((byte)(
        (built ? 0x80 : 0) | (Math.Clamp(alpha, 0, Alphas - 1) << 4) | (Math.Clamp(height, 0, 3) << 2) | Math.Clamp(rim, 0, 3)));

    public bool Built => (this.Bits & 0x80) != 0;

    /// <summary>Gets the share of the cell that shows, above 0 and up to 1.</summary>
    public float Alpha => (((this.Bits >> 4) & 7) + 1) / (float)Alphas;

    public int Height => (this.Bits >> 2) & 3;

    public int Rim => this.Bits & 3;
}
