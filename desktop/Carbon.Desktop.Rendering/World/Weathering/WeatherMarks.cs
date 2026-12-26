// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.World.Terrain.Roofs;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.World.Weathering;

/// <summary>
/// What the weather leaves that is drawn every frame, each part by its own class: on the ground the puddles and prints,
/// above it the drips, breath and steam. Low draws only the still puddles and, of nature's own motion, nothing.
/// </summary>
internal sealed class WeatherMarks
{
    private readonly Walkers _walkers = new();

    /// <summary>Gets the puddles.</summary>
    public PuddleLayer Puddles { get; } = new();

    /// <summary>Gets the prints in the snow.</summary>
    public PrintTrail Prints { get; } = new();

    /// <summary>Gets the drips.</summary>
    public Drips Drips { get; } = new();

    /// <summary>Gets the snow on top of what stands.</summary>
    public SnowCaps Caps { get; } = new();

    /// <summary>Forgets what belongs to the world left behind.</summary>
    public void Clear()
    {
        this.Prints.Clear();
        this.Drips.Begin(default, float.PositiveInfinity);
    }

    /// <summary>Finds who stands in the snow and fills the trail, before anything of the frame is drawn.</summary>
    public void Advance(
        IWorldReadModel world, IVectorArtLibrary? art, in RectangleF view, in SkyFrame sky, bool previewDowned, float seconds)
    {
        _walkers.Collect(world, art, in view, previewDowned, sky.Time);
        this.Puddles.Follow(world.ChunkWorld, sky.Ground.Puddles);
        this.Drips.Begin(in view, sky.Rich && !sky.ReduceMotion ? sky.Ground.SinceRain : float.PositiveInfinity);
        this.Caps.Snow = sky.Ground.Snow;
        if (sky.Rich)
        {
            this.Prints.Step(_walkers.All, seconds, sky.Ground.SinceRain <= 0f);
        }
    }

    /// <summary>Draws what lies flat on the ground, before the shades of the sky so that every shade falls on it.</summary>
    public void DrawGround(GeometryBatch batch, in RectangleF view, in SkyFrame sky, ColorRgba skyTint)
    {
        this.Puddles.Draw(batch, in view, skyTint, sky.Night, sky.ReduceMotion || !sky.Rich ? 0f : sky.Time);
        if (sky.Rich)
        {
            this.Prints.Draw(batch, in view);
        }
    }

    /// <summary>Draws the light the puddles give back, once the lamps of the ground are collected.</summary>
    public void DrawGleams(GeometryBatch batch, in RectangleF view, ReadOnlySpan<PointLight> lights, in SkyFrame sky) =>
        this.Puddles.DrawGleams(batch, in view, lights, sky.Night);

    /// <summary>Draws what is in the air: the drips of the places gathered this frame, breath and steam.</summary>
    public void DrawAir(GeometryBatch batch, ChunkWorld2D world, Houses? houses, in RectangleF view, in SkyFrame sky)
    {
        if (!sky.Rich)
        {
            return;
        }

        if (!sky.ReduceMotion && sky.Ground.Wet > 0f)
        {
            if (houses is not null)
            {
                this.Drips.AddEaves(houses, world.TileSize, in view);
            }

            this.Drips.TakeCrowns();
            this.Drips.Draw(batch, world, this.Puddles, sky.Ground.SinceRain, sky.Time);
        }

        BreathPainter.Draw(batch, _walkers.All, sky.Time, sky.ReduceMotion);
        SteamPainter.Draw(batch, this.Puddles, world.TileSize, in view, sky.Ground.SunOnWet, sky.Time, sky.ReduceMotion);
    }
}
