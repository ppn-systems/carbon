// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;

namespace Carbon.Maps.Underworld;

/// <summary>
/// One curved way, kept as the short straight lengths it is walked by. It lies inside the hull of its four control points.
/// </summary>
internal sealed class UnderworldWay
{
    /// <summary>The straight lengths a way is kept as.</summary>
    public const int Lengths = 32;

    private readonly Vector2[] _points = new Vector2[Lengths + 1];
    private readonly Vector2 _min;
    private readonly Vector2 _max;

    public UnderworldWay(Vector2 start, Vector2 first, Vector2 second, Vector2 end)
    {
        _min = new Vector2(float.MaxValue);
        _max = new Vector2(float.MinValue);
        for (int i = 0; i <= Lengths; i++)
        {
            float t = (float)i / Lengths;
            float u = 1f - t;
            Vector2 point = (start * (u * u * u)) + (first * (3f * u * u * t)) + (second * (3f * u * t * t)) + (end * (t * t * t));
            _points[i] = point;
            _min = Vector2.Min(_min, point);
            _max = Vector2.Max(_max, point);
        }
    }

    /// <summary>Gets where one of the straight lengths starts, and the way it runs.</summary>
    public (Vector2 From, Vector2 Along) At(int length) => (_points[length], _points[length + 1] - _points[length]);

    /// <summary>Gets whether a place lies within <paramref name="reach"/> tiles of the way.</summary>
    public bool Passes(Vector2 place, float reach)
    {
        if (place.X < _min.X - reach || place.X > _max.X + reach || place.Y < _min.Y - reach || place.Y > _max.Y + reach)
        {
            return false;
        }

        float reachSq = reach * reach;
        for (int i = 0; i < Lengths; i++)
        {
            Vector2 from = _points[i];
            Vector2 along = _points[i + 1] - from;
            float length = along.LengthSquared();
            float t = length > 0f ? Math.Clamp(Vector2.Dot(place - from, along) / length, 0f, 1f) : 0f;
            if (Vector2.DistanceSquared(place, from + (along * t)) <= reachSq)
            {
                return true;
            }
        }

        return false;
    }
}
