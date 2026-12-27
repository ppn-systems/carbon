// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Animation.Directions;

namespace Carbon.Desktop.Rendering.World.Actors.Motion;

/// <summary>
/// The way a figure is drawn facing, one figure at a time. A heading must leave an octant by a little before the drawn
/// direction follows, so one on an edge does not flicker; and a figure that turns round passes through a picture from the
/// front (from behind when its new way goes up) instead of mirroring between two frames.
/// </summary>
internal struct Turning
{
    /// <summary>Seconds the picture between east and west is shown.</summary>
    public const float BetweenSeconds = 0.066f;

    private const float HalfOctant = MathF.PI / 8f;
    private const float Slack = 8f * MathF.PI / 180f;

    private bool _known;
    private Direction8 _shown;
    private Direction8 _between;
    private float _betweenUntil;

    /// <summary>Gets the direction to draw.</summary>
    /// <param name="heading">Where the figure faces; zero keeps the direction shown.</param>
    /// <param name="atOnce">Whether it strikes, winds up, works or is hit: it faces its way in this frame.</param>
    /// <param name="still">Whether motion is reduced, which leaves the picture between out.</param>
    /// <param name="animTime">Render clock in seconds.</param>
    public Direction8 Face(Vector2 heading, bool atOnce, bool still, float animTime)
    {
        if (heading.LengthSquared() <= 1e-6f)
        {
            return _known ? _shown : Direction8.South;
        }

        Direction8 wanted = DirectionExtensions.FromVector(heading, Direction8.South);
        if (!_known || atOnce)
        {
            _known = true;
            _shown = wanted;
            _betweenUntil = 0f;
            return _shown;
        }

        if (wanted != _shown && AngleBetween(heading, _shown) > HalfOctant + Slack)
        {
            if (!still && Side(wanted) * Side(_shown) < 0)
            {
                _between = heading.Y < 0f ? Direction8.North : Direction8.South;
                _betweenUntil = animTime + BetweenSeconds;
            }

            _shown = wanted;
        }

        return animTime < _betweenUntil ? _between : _shown;
    }

    // 1 for the eastward octants, -1 for the westward, 0 for straight up and down.
    private static int Side(Direction8 direction) => direction switch
    {
        Direction8.East or Direction8.NorthEast or Direction8.SouthEast => 1,
        Direction8.West or Direction8.NorthWest or Direction8.SouthWest => -1,
        Direction8.North or Direction8.South or _ => 0,
    };

    private static float AngleBetween(Vector2 heading, Direction8 shown)
    {
        // East is 0 and the octants run clockwise on screen, as FromVector counts them.
        float centre = shown switch
        {
            Direction8.East => 0f,
            Direction8.SouthEast => 1f,
            Direction8.South => 2f,
            Direction8.SouthWest => 3f,
            Direction8.West => 4f,
            Direction8.NorthWest => 5f,
            Direction8.North => 6f,
            Direction8.NorthEast or _ => 7f,
        } * (MathF.PI / 4f);
        float off = MathF.Atan2(heading.Y, heading.X) - centre;
        return MathF.Abs(MathF.IEEERemainder(off, MathF.Tau));
    }
}
