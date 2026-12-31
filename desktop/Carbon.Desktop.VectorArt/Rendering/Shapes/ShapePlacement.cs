// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.Intrinsics;
using Carbon.Desktop.VectorArt.Compiled.Rigs;

namespace Carbon.Desktop.VectorArt.Rendering.Shapes;

/// <summary>
/// Where a shape lies: the pivot and pose of its bone, the origin and the two scales it is drawn at. The sines of the bone
/// and of the tilt are computed once, when the value is made; it answers where a design point lands.
/// </summary>
internal readonly struct ShapePlacement
{
    private readonly Vector2 _pivot;
    private readonly Vector2 _origin;
    private readonly float _dx;
    private readonly float _dy;
    private readonly float _boneScaleX;
    private readonly float _boneScaleY;
    private readonly float _cos;
    private readonly float _sin;
    private readonly float _tiltCos;
    private readonly float _tiltSin;
    private readonly bool _tilted;

    /// <summary>Places shapes on a posed bone whose joint is <paramref name="pivot"/>.</summary>
    public ShapePlacement(Vector2 pivot, in BonePose bone, Vector2 origin, float sx, float sy)
    {
        _pivot = pivot;
        _origin = origin;
        this.ScaleX = sx;
        this.ScaleY = sy;
        _dx = bone.Dx;
        _dy = bone.Dy;
        _boneScaleX = bone.ScaleX;
        _boneScaleY = bone.ScaleY;
        (_cos, _sin) = (MathF.Cos(bone.RotRad), MathF.Sin(bone.RotRad));
        _tilted = bone.TiltRadians != 0f;
        if (_tilted)
        {
            (_tiltCos, _tiltSin) = (MathF.Cos(bone.TiltRadians), MathF.Sin(bone.TiltRadians));
        }
    }

    /// <summary>Places shapes as authored: no bone, only the origin and the two scales.</summary>
    public ShapePlacement(Vector2 origin, float sx, float sy)
        : this(Vector2.Zero, BonePose.Identity, origin, sx, sy)
    {
    }

    /// <summary>Gets the horizontal scale of design units; negative mirrors.</summary>
    public float ScaleX { get; }

    /// <summary>Gets the vertical scale of design units.</summary>
    public float ScaleY { get; }

    /// <summary>
    /// Gets whether the figure is tipped over past an eighth of a turn, and where its feet are then from its head.
    /// </summary>
    public bool IsLyingDown(out Vector2 down)
    {
        down = _tilted ? new Vector2(-_tiltSin, _tiltCos) : Vector2.UnitY;
        return _tilted && _tiltCos < MathF.Sqrt(0.5f);
    }

    /// <summary>Returns where a design point lands.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Vector2 Place(Vector2 local)
    {
        float lx = (local.X - _pivot.X) * _boneScaleX;
        float ly = (local.Y - _pivot.Y) * _boneScaleY;
        float rx = _pivot.X + (lx * _cos) - (ly * _sin) + _dx;
        float ry = _pivot.Y + (lx * _sin) + (ly * _cos) + _dy;
        Vector2 offset = new(rx * this.ScaleX, ry * this.ScaleY);
        return _origin + (_tilted ? RigTilt.Rotate(offset, _tiltCos, _tiltSin) : offset);
    }

    /// <summary>Returns where four design points land, by the same steps as <see cref="Place(Vector2)"/> and to the same bit.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public (Vector128<float> X, Vector128<float> Y) Place(Vector128<float> x, Vector128<float> y)
    {
        Vector128<float> lx = (x - Vector128.Create(_pivot.X)) * _boneScaleX;
        Vector128<float> ly = (y - Vector128.Create(_pivot.Y)) * _boneScaleY;
        Vector128<float> ox = (Vector128.Create(_pivot.X) + (lx * _cos) - (ly * _sin) + Vector128.Create(_dx)) * this.ScaleX;
        Vector128<float> oy = (Vector128.Create(_pivot.Y) + (lx * _sin) + (ly * _cos) + Vector128.Create(_dy)) * this.ScaleY;
        if (_tilted)
        {
            (ox, oy) = ((ox * _tiltCos) - (oy * _tiltSin), (ox * _tiltSin) + (oy * _tiltCos));
        }

        return (Vector128.Create(_origin.X) + ox, Vector128.Create(_origin.Y) + oy);
    }
}
