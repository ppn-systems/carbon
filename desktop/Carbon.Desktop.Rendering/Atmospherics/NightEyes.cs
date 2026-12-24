// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.Atmospherics;

/// <summary>One pair of eyes blinking in a dark bush at night, then gone, then in another.</summary>
internal sealed class NightEyes
{
    /// <summary>Seconds the eyes keep to one bush.</summary>
    public const float WindowSeconds = 9f;

    private const float LightClearance = 150f;
    private static readonly ColorRgba s_eyes = new(255, 216, 107);

    private Vector2 _bush;
    private float _best;
    private bool _found;
    private int _window;

    /// <summary>Gets whether the eyes are open at this moment of their window: they arrive, blink twice and leave.</summary>
    public static bool Open(float time)
    {
        float age = time - (MathF.Floor(time / WindowSeconds) * WindowSeconds);
        return age is >= 0.6f and < 7f && age is not (>= 2.6f and < 2.75f) && age is not (>= 4.4f and < 4.55f);
    }

    /// <summary>Starts choosing the bush of this window.</summary>
    public void Begin(float time)
    {
        _window = (int)MathF.Floor(time / WindowSeconds);
        _best = float.MaxValue;
        _found = false;
    }

    /// <summary>Offers a bush; the eyes take one that is out of the player's own light.</summary>
    public void Offer(Vector2 bush, uint seed, Vector2 player)
    {
        if (Vector2.DistanceSquared(bush, player) < LightClearance * LightClearance)
        {
            return;
        }

        float roll = AmbientAnimator.Hash01(seed, _window);
        if (roll < _best)
        {
            _best = roll;
            _bush = bush;
            _found = true;
        }
    }

    /// <summary>Gets where the eyes look from, or false when there is no bush or they are shut.</summary>
    public bool TryGetPosition(float time, out Vector2 position)
    {
        position = _bush + new Vector2(0f, -3f);
        return _found && Open(time);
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
