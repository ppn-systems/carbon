// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.Atmospherics.Particles;

/// <summary>One pair of eyes blinking in a dark bush at night, then gone, then in another.</summary>
internal sealed class NightEyes
{
    /// <summary>Seconds the eyes keep to one bush.</summary>
    public const float WindowSeconds = 9f;

    private const float LightClearance = 150f;
    private static readonly ColorRgba s_eyes = new(255, 216, 107);

    private Vector2 _bush;
    private Vector2 _candidate;
    private float _best;
    private bool _found;
    private bool _chosen;
    private bool _offered;
    private bool _lost;
    private int _window;

    /// <summary>Gets whether the eyes are open at this moment of their window: they arrive, blink twice and leave.</summary>
    public static bool Open(float time)
    {
        float age = time - (MathF.Floor(time / WindowSeconds) * WindowSeconds);
        return age is >= 0.6f and < 7f && age is not (>= 2.6f and < 2.75f) && age is not (>= 4.4f and < 4.55f);
    }

    /// <summary>Starts a frame; a new window forgets the bush of the last one.</summary>
    public void Begin(float time)
    {
        int window = (int)MathF.Floor(time / WindowSeconds);
        if (window != _window)
        {
            this.Clear();
            _window = window;
        }

        _best = float.MaxValue;
        _found = false;
        _offered = false;
    }

    /// <summary>Forgets the bush.</summary>
    public void Clear()
    {
        _chosen = false;
        _offered = false;
        _lost = false;
    }

    /// <summary>Offers a bush; the eyes take one that is out of the player's own light.</summary>
    public void Offer(Vector2 bush, uint seed, Vector2 player)
    {
        if (Vector2.DistanceSquared(bush, player) < LightClearance * LightClearance)
        {
            return;
        }

        _offered |= _chosen && bush == _bush;
        float roll = AmbientAnimator.Hash01(seed, _window);
        if (roll < _best)
        {
            _best = roll;
            _candidate = bush;
            _found = true;
        }
    }

    /// <summary>
    /// Ends the frame's offers. The window's bush is taken once; if it stops being offered, the eyes stay away until the
    /// next window rather than hop to another.
    /// </summary>
    public void Settle()
    {
        if (!_chosen && _found)
        {
            _bush = _candidate;
            _chosen = true;
            _offered = true;
        }

        _lost |= _chosen && !_offered;
    }

    /// <summary>Gets where the eyes look from, or false when there is no bush or they are shut.</summary>
    public bool TryGetPosition(float time, out Vector2 position)
    {
        position = _bush + new Vector2(0f, -3f);
        return _chosen && !_lost && Open(time);
    }

    /// <summary>Draws the eyes over their bush.</summary>
    public void Draw(GeometryBatch batch, float time)
    {
        if (!this.TryGetPosition(time, out Vector2 at))
        {
            return;
        }

        float pixel = WildPixels.Of(batch);
        WildPixels.Box(batch, at - new Vector2(3f, 0f), 2f, 2f, s_eyes, pixel);
        WildPixels.Box(batch, at + new Vector2(3f, 0f), 2f, 2f, s_eyes, pixel);
    }

    /// <summary>Adds the faint glow that lets the eyes show through the dark.</summary>
    public void CollectLights(List<PointLight> lights, float time)
    {
        if (this.TryGetPosition(time, out Vector2 at))
        {
            lights.Add(new PointLight(at, 16f, s_eyes, 0.7f));
        }
    }
}
