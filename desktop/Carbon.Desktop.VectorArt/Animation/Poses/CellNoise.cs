// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.VectorArt.Animation.Poses;

/// <summary>
/// The chance of a square that flies: a number that depends only on whose square it is, so nothing is kept between frames
/// and nothing is drawn from the world's seed. Deaths and arrivals share it.
/// </summary>
public static class CellNoise
{
    /// <summary>A number in [0, 1) for square <paramref name="index"/> of <paramref name="seed"/>; each channel is its own.</summary>
    public static float At(ulong seed, int index, int channel)
    {
        ulong x = unchecked((seed * 0x9E3779B97F4A7C15UL) + ((ulong)((index * 3) + channel + 1) * 0xBF58476D1CE4E5B9UL));
        x ^= x >> 31;
        x = unchecked(x * 0x94D049BB133111EBUL);
        return (x >> 40) / (float)(1UL << 24);
    }
}
