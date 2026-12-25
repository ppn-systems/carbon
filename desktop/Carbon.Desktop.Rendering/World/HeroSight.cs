// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Overlays;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World;

/// <summary>
/// How opaque a thing drawn over the hero is: a crown, a trunk or a balloon whose drawn box meets the hero's, from the
/// feet to the hat, fades to <see cref="Faded"/> and comes back, each change over <see cref="Seconds"/>. Fixed slots;
/// nothing allocates.
/// </summary>
internal sealed class HeroSight
{
    /// <summary>The opacity of a thing that covers the hero.</summary>
    public const float Faded = 0.35f;

    /// <summary>
    /// The opacity of each shape of a crown that covers the hero: its blobs lie over each other, so together they read
    /// as dense as one <see cref="Faded"/> shape.
    /// </summary>
    public const float CrownFaded = 0.2f;

    /// <summary>Seconds a change between whole and faded takes.</summary>
    public const float Seconds = 0.16f;

    // Most things that are fading or faded at once.
    private const int Capacity = 32;

    private readonly ulong[] _keys = new ulong[Capacity];
    private readonly float[] _opacity = new float[Capacity];
    private readonly uint[] _seen = new uint[Capacity];
    private RectangleF _hero;
    private float _step;
    private uint _frame;

    /// <summary>Gets the box of the hero this frame; empty when there is nobody to see.</summary>
    public RectangleF Hero => _hero;

    /// <summary>Starts a frame <paramref name="dt"/> seconds after the last one, with the hero in <paramref name="hero"/>.</summary>
    public void BeginFrame(float dt, RectangleF hero)
    {
        _frame++;
        _hero = hero;
        _step = MathF.Max(0f, dt) / Seconds;
        for (int i = 0; i < Capacity; i++)
        {
            // What has left the view is forgotten.
            if (_keys[i] != 0UL && _frame - _seen[i] > 1U)
            {
                _keys[i] = 0UL;
            }
        }
    }

    /// <summary>Gets the opacity of a thing drawn over everyone: a crown or a balloon.</summary>
    public byte Over(ulong key, in RectangleF drawn, float faded = Faded) =>
        this.Step(key, _hero.Width > 0f && OverlayReserve.Overlap(in drawn, in _hero), faded);

    /// <summary>
    /// Gets the opacity of a trunk, which is drawn over the hero only when their feet are north of its foot at
    /// <paramref name="footY"/>.
    /// </summary>
    public byte Trunk(ulong key, in RectangleF drawn, float footY) =>
        this.Step(key, _hero.Width > 0f && _hero.Y + _hero.Height < footY && OverlayReserve.Overlap(in drawn, in _hero), Faded);

    private byte Step(ulong key, bool covers, float faded)
    {
        int slot = Array.IndexOf(_keys, key);
        if (slot < 0)
        {
            if (!covers || (slot = Array.IndexOf(_keys, 0UL)) < 0)
            {
                return byte.MaxValue;
            }

            _keys[slot] = key;
            _opacity[slot] = 1f;
        }

        float step = _step * (1f - faded);
        float opacity = covers ? MathF.Max(faded, _opacity[slot] - step) : MathF.Min(1f, _opacity[slot] + step);
        _opacity[slot] = opacity;
        _seen[slot] = _frame;
        if (!covers && opacity >= 1f)
        {
            _keys[slot] = 0UL;
        }

        return (byte)MathF.Round(opacity * byte.MaxValue);
    }
}
