// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Maps.Caverns;

/// <summary>One chamber of a pocket: a turned ellipse with a noisy rim.</summary>
internal readonly record struct CavernChamber(
    float LocalX,
    float LocalY,
    float RadiusX,
    float RadiusY,
    float CosRot,
    float SinRot,
    CavernChamberKind Kind)
{
    public CavernBounds Bounds { get; } = Around(LocalX, LocalY, (MathF.Max(RadiusX, RadiusY) * 1.22f) + 0.01f);

    /// <summary>Whether the chamber opens a tile inside its <see cref="Bounds"/>, given the wall noise there (-1 to 1).</summary>
    public bool Opens(float x, float y, float noise)
    {
        float dx = x - this.LocalX;
        float dy = y - this.LocalY;
        float rx = (dx * this.CosRot) + (dy * this.SinRot);
        float ry = (-dx * this.SinRot) + (dy * this.CosRot);
        float normSq = (rx * rx / (this.RadiusX * this.RadiusX)) + (ry * ry / (this.RadiusY * this.RadiusY));
        float rimNoise = this.Kind == CavernChamberKind.EntranceVestibule ? noise * 0.08f : noise * 0.22f;
        float threshold = Math.Max(0.1f, 1.0f + rimNoise);
        return normSq <= threshold * threshold;
    }

    private static CavernBounds Around(float x, float y, float pad) => new(x - pad, x + pad, y - pad, y + pad);
}
