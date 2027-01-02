// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;

namespace Carbon.App.Rendering.Composition;

/// <summary>
/// Where the hero was and how they stood a few seconds back, for what shows them late. A ring of fixed size, filled
/// every frame. Allocation-free.
/// </summary>
internal sealed class HeroEcho
{
    // A sample a thirtieth of a second: four seconds and more are kept.
    private const float Spacing = 1f / 30f;
    private const int Kept = 128;

    private readonly Moment[] _moments = new Moment[Kept];
    private int _last;
    private int _count;
    private float _since;

    /// <summary>Notes how the hero stands now, <paramref name="seconds"/> after the note before.</summary>
    public void Note(Vector2 position, Vector2 facing, bool moving, float seconds)
    {
        _since += Math.Max(0f, seconds);
        if (_count > 0 && _since < Spacing)
        {
            return;
        }

        _last = (_last + 1) % Kept;
        _moments[_last] = new Moment(position, facing, moving, _count > 0 ? _since : 0f);
        _count = Math.Min(Kept, _count + 1);
        _since = 0f;
    }

    /// <summary>Gets how the hero stood <paramref name="seconds"/> ago, or the oldest that is still kept.</summary>
    public (Vector2 Position, Vector2 Facing, bool Moving) Ago(float seconds)
    {
        float back = _since;
        int at = _last;
        for (int i = 1; i < _count && back < seconds; i++)
        {
            back += _moments[at].After;
            at = (at + Kept - 1) % Kept;
        }

        Moment moment = _moments[at];
        return (moment.Position, moment.Facing, moment.Moving);
    }

    /// <summary>Forgets all of it (another world).</summary>
    public void Forget()
    {
        _count = 0;
        _since = 0f;
    }

    private readonly record struct Moment(Vector2 Position, Vector2 Facing, bool Moving, float After);
}
