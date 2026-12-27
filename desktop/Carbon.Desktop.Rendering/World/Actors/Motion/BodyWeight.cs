// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.VectorArt.Animation;

namespace Carbon.Desktop.Rendering.World.Actors.Motion;

/// <summary>
/// The weight of a body as it sets off and as it halts: it sinks and leans into the way, then leans back and settles. The
/// rule of everybody, mounts included (ADR-179).
/// </summary>
internal struct BodyWeight
{
    private bool _known;
    private bool _moving;
    private float _since;
    private Vector2 _way;

    /// <summary>Gets how far a start presses a body down, 0 to 1, <paramref name="since"/> seconds after it set off.</summary>
    public static float Sink(float since, float seconds) => Pulse(since, seconds);

    /// <summary>Gets how hard a stop braces a body, 0 to 1, <paramref name="since"/> seconds after it halted.</summary>
    public static float Brace(float since, float seconds) => Pulse(since, seconds);

    /// <summary>Gets the weight of this frame: how far the body sinks and how it leans.</summary>
    /// <param name="velocity">World units a second.</param>
    /// <param name="moving">Whether it is drawn moving.</param>
    /// <param name="profile">The weight of its build.</param>
    /// <param name="animTime">Render clock in seconds.</param>
    /// <returns>
    /// The art pixels it sinks, and the lean in radians in screen terms (positive puts the head to the east).
    /// </returns>
    public (float SinkPixels, float Lean) Step(Vector2 velocity, bool moving, in BodyWeightProfile profile, float animTime)
    {
        if (!_known)
        {
            // One first seen in mid-walk has not just set off.
            _known = true;
            _moving = moving;
            _since = float.NegativeInfinity;
        }
        else if (moving != _moving)
        {
            _moving = moving;
            _since = animTime;
        }

        if (moving)
        {
            _way = velocity;
        }

        float since = animTime - _since;
        float side = MathF.Sign(_way.X);
        if (moving)
        {
            float start = Pulse(since, profile.StartSeconds);
            return (profile.SinkPixels * start, profile.StartLeanRadians * start * side);
        }

        float stop = Pulse(since, profile.StopSeconds);
        return (profile.SinkPixels * stop, -profile.StopLeanRadians * stop * side);
    }

    /// <summary>Forgets the walk, so a figure that was carried does not brace when it is put down.</summary>
    public void Reset() => _known = false;

    private static float Pulse(float since, float length) =>
        since >= 0f && since < length ? MathF.Sin(MathF.PI * since / length) : 0f;
}
