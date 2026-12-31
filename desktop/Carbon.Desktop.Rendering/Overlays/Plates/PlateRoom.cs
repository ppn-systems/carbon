// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Overlays.Nameplates;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Overlays.Plates;

/// <summary>
/// What is taken of the screen in one frame, as the placing of plates asks about it: what was placed before, what is kept
/// clear (<see cref="OverlayReserve"/>) and the faces. Free means <see cref="Air"/> units away from the first two; a face
/// may be covered when nothing else is left. Fixed arrays; nothing allocates.
/// </summary>
internal sealed class PlateRoom
{
    /// <summary>Units of air a plate keeps.</summary>
    public const float Air = 4f;

    /// <summary>Most faces held for one frame.</summary>
    public const int Faces = 64;

    private readonly RectangleF[] _taken = new RectangleF[NameplatePlacement.Capacity];
    private readonly (ulong Owner, RectangleF Box)[] _faces = new (ulong, RectangleF)[Faces];
    private OverlayReserve _reserve;
    private float _air = Air;
    private int _takenCount;
    private int _faceCount;

    /// <summary>Forgets the last frame.</summary>
    public void Clear(OverlayScale scale)
    {
        _air = scale.Round(Air);
        _takenCount = _faceCount = 0;
        _reserve = default;
    }

    /// <summary>Holds the face of <paramref name="owner"/>.</summary>
    public void AddFace(ulong owner, in RectangleF face)
    {
        if (_faceCount < Faces && face.Width > 0f)
        {
            _faces[_faceCount++] = (owner, face);
        }
    }

    /// <summary>Keeps <paramref name="reserve"/> clear.</summary>
    public void Keep(in OverlayReserve reserve) => _reserve = reserve;

    /// <summary>Takes the room of a placed plate.</summary>
    public void Take(in RectangleF rect) => _taken[_takenCount++] = rect;

    /// <summary>Gets whether <paramref name="rect"/> has its air on every side.</summary>
    public bool IsFree(in RectangleF rect)
    {
        RectangleF wide = this.Grown(in rect);
        if (_reserve.Touches(in wide))
        {
            return false;
        }

        for (int i = 0; i < _takenCount; i++)
        {
            if (wide.Overlaps(_taken[i]))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Gets whether <paramref name="rect"/> lies on a face other than that of <paramref name="owner"/>.</summary>
    public bool CoversFace(in RectangleF rect, ulong owner)
    {
        for (int i = 0; i < _faceCount; i++)
        {
            if (_faces[i].Owner != owner && rect.Overlaps(_faces[i].Box))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Gets how far <paramref name="own"/> must step to the side <paramref name="direction"/> (-1 or 1) to be free, in whole
    /// pixels; false when that is more than <paramref name="limit"/>.
    /// </summary>
    public bool TryStepAside(in RectangleF own, float direction, float limit, out float step)
    {
        step = 0f;
        while (step <= limit)
        {
            RectangleF moved = own with { X = own.X + (direction * step) };
            RectangleF wide = this.Grown(in moved);
            float more = _reserve.StepPast(in wide, direction);
            for (int i = 0; i < _takenCount; i++)
            {
                if (wide.Overlaps(_taken[i]))
                {
                    more = MathF.Max(more, OverlayReserve.StepPast(in wide, in _taken[i], direction));
                }
            }

            if (more <= 0f)
            {
                return true;
            }

            step += MathF.Ceiling(more);
        }

        return false;
    }

    private RectangleF Grown(in RectangleF rect) =>
        new(rect.X - _air, rect.Y - _air, rect.Width + (_air * 2f), rect.Height + (_air * 2f));
}
