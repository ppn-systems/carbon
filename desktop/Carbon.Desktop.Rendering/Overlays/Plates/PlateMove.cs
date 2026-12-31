// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Desktop.Rendering.Overlays.Plates;

/// <summary>
/// The way of one plate to its place, as offsets from its own place: where it set off, where it goes and how long it has
/// been going. <see cref="PlateGlide"/> says where on the way it is.
/// </summary>
internal struct PlateMove
{
    private Vector2 _from;
    private Vector2 _to;
    private float _moving;

    /// <summary>Gets a move that has arrived at <paramref name="offset"/>: a plate that had no place appears there.</summary>
    public static PlateMove At(Vector2 offset) => new() { _from = offset, _to = offset, _moving = PlateGlide.Seconds };

    /// <summary>Sets off for a new place from wherever the plate is now.</summary>
    public void SetOff(bool reduceMotion)
    {
        _from = PlateGlide.At(_from, _to, _moving, reduceMotion);
        _moving = 0f;
    }

    /// <summary>Goes on for <paramref name="dt"/> seconds towards <paramref name="offset"/> and gets where the plate is.</summary>
    public Vector2 Advance(Vector2 offset, float dt, bool reduceMotion)
    {
        _to = offset;
        _moving += dt;
        return PlateGlide.At(_from, _to, _moving, reduceMotion);
    }
}
