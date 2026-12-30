// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Desktop.Rendering.Effects;
using Carbon.Desktop.Rendering.Effects.Skills;
using Carbon.Desktop.Rendering.World.Shots.Shapes;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Shots;

/// <summary>The bursts playing, at most <see cref="ShotMemory.Capacity"/>, the oldest giving way.</summary>
internal sealed class ShotBursts
{
    private readonly Burst[] _bursts = new Burst[ShotMemory.Capacity];
    private int _next;

    /// <summary>Gets how many bursts play.</summary>
    public int Count
    {
        get
        {
            int playing = 0;
            foreach (Burst burst in _bursts)
            {
                playing += burst.Kind is not null ? 1 : 0;
            }

            return playing;
        }
    }

    /// <summary>Starts the burst of a shot that is gone.</summary>
    public void Add(in DepartedShot shot)
    {
        _bursts[_next] = new Burst(ShotTable.Of(shot.Number), shot.At, shot.Way, 0f);
        _next = (_next + 1) % _bursts.Length;
    }

    /// <summary>Ages every burst and drops those that are over.</summary>
    public void Advance(float dt)
    {
        for (int i = 0; i < _bursts.Length; i++)
        {
            if (_bursts[i].Kind is null)
            {
                continue;
            }

            float age = _bursts[i].Age + dt;
            _bursts[i] = age < ShotBurstPainter.Seconds ? _bursts[i] with { Age = age } : default;
        }
    }

    /// <summary>Paints them, and lights the ground under a young one.</summary>
    public void Draw(GeometryBatch batch, List<PointLight> lights, in ShotSettings settings)
    {
        foreach (Burst burst in _bursts)
        {
            if (burst.Kind is not { } kind)
            {
                continue;
            }

            Vector2 at = burst.At + ShotPainter.Height;
            PixelSurface surface = new(batch);
            ShotBurstPainter.Paint(ref surface, kind, at, burst.Way, burst.Age, in settings);
            float left = 1f - (burst.Age / ShotBurstPainter.Seconds);
            if (kind.Element != Element.Plain && ShotGlow.TryOf(kind, hostile: false, at, in settings, out PointLight light))
            {
                lights.Add(new PointLight(at, light.Radius * 1.4f, light.Color, light.Intensity * left));
            }
        }
    }

    /// <summary>Drops every burst.</summary>
    public void Forget() => System.Array.Clear(_bursts);

    private readonly record struct Burst(ShotKind? Kind, Vector2 At, Vector2 Way, float Age);
}
