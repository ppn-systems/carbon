// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Graphics.Batching.Common;

/// <summary>
/// Represents a 32-bit packed RGBA color stored as 4 unmanaged bytes (R, G, B, A).
/// </summary>
/// <param name="R">Red color component (0-255).</param>
/// <param name="G">Green color component (0-255).</param>
/// <param name="B">Blue color component (0-255).</param>
/// <param name="A">Alpha transparency component (0-255).</param>
public readonly record struct ColorRgba(byte R, byte G, byte B, byte A = 255)
{
    /// <summary>
    /// Gets the color packed into a 32-bit unsigned integer in little-endian order (0xAABBGGRR).
    /// </summary>
    public uint PackedValue => (uint)(this.R | (this.G << 8) | (this.B << 16) | (this.A << 24));

    /// <summary>
    /// Pure white color (255, 255, 255, 255).
    /// </summary>
    public static readonly ColorRgba White = new(255, 255, 255, 255);

    /// <summary>
    /// Pure black color (0, 0, 0, 255).
    /// </summary>
    public static readonly ColorRgba Black = new(0, 0, 0, 255);

    /// <summary>
    /// Fully transparent color (0, 0, 0, 0).
    /// </summary>
    public static readonly ColorRgba Transparent = new(0, 0, 0, 0);

    /// <summary>
    /// Pure red color (255, 0, 0, 255).
    /// </summary>
    public static readonly ColorRgba Red = new(255, 0, 0, 255);

    /// <summary>
    /// Multiplies two colors component-wise (modulate blending).
    /// </summary>
    public static ColorRgba operator *(ColorRgba a, ColorRgba b) => new(
        (byte)(a.R * b.R / 255),
        (byte)(a.G * b.G / 255),
        (byte)(a.B * b.B / 255),
        (byte)(a.A * b.A / 255));

    /// <summary>
    /// Returns a copy of this color with the alpha component replaced by <paramref name="alpha"/>.
    /// </summary>
    /// <param name="alpha">The new alpha component (0-255).</param>
    /// <returns>A new <see cref="ColorRgba"/> instance with the specified alpha.</returns>
    public ColorRgba WithAlpha(byte alpha) => new(this.R, this.G, this.B, alpha);

    /// <summary>
    /// Returns a copy of this color with its alpha component scaled by <paramref name="factor"/> clamped to [0.0, 1.0].
    /// </summary>
    /// <param name="factor">The normalized alpha scale factor.</param>
    /// <returns>A new <see cref="ColorRgba"/> instance with scaled alpha.</returns>
    public ColorRgba WithAlphaFactor(float factor) =>
        new(this.R, this.G, this.B, (byte)(this.A * Math.Clamp(factor, 0f, 1f)));

    /// <summary>
    /// Gets the colour <paramref name="share"/> (clamped to [0, 1]) of the way from one to another, with the alpha of
    /// <paramref name="from"/>. Channels are cut to whole steps, not rounded, as in the other mixes.
    /// </summary>
    public static ColorRgba MixKeepingAlpha(ColorRgba from, ColorRgba to, float share)
    {
        float k = Math.Clamp(share, 0f, 1f);
        return new ColorRgba(Channel(from.R, to.R, k), Channel(from.G, to.G, k), Channel(from.B, to.B, k), from.A);
    }

    /// <summary><see cref="MixKeepingAlpha"/> with an alpha of 255, whatever the two have.</summary>
    public static ColorRgba MixOpaque(ColorRgba from, ColorRgba to, float share) => MixKeepingAlpha(from, to, share) with { A = 255 };

    /// <summary><see cref="MixKeepingAlpha"/> with the alpha mixed by the same share as red, green and blue.</summary>
    public static ColorRgba MixAllChannels(ColorRgba from, ColorRgba to, float share) =>
        MixKeepingAlpha(from, to, share) with { A = Channel(from.A, to.A, Math.Clamp(share, 0f, 1f)) };

    private static byte Channel(byte from, byte to, float share) => (byte)(from + ((to - from) * share));
}
