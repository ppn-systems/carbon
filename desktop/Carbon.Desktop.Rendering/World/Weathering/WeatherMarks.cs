// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Desktop.Rendering.World.Frame;
using Carbon.Desktop.Rendering.World.Terrain.Roofs;
using Carbon.Desktop.Rendering.World.Weathering.Trails;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Weathering;

/// <summary>
/// What the weather leaves that is drawn every frame, each part by its own class: on the ground the puddles and prints,
/// above it the drips, breath and steam. Low draws only the still puddles and, of nature's own motion, nothing.
/// </summary>
internal sealed class WeatherMarks
{
    // Sand wetter than this still holds a print as wet sand does.
    private const float WetSand = 0.2f;

    private readonly Walkers _walkers = new();

    /// <summary>Gets the puddles.</summary>
    public PuddleLayer Puddles { get; } = new();

    /// <summary>Gets the prints in snow, sand and mud.</summary>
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

    /// <summary>Finds who walks the soft ground or the snow and fills the trail, before anything of the frame is drawn.</summary>
    public void Advance(in WorldFrame frame, IVectorArtLibrary? art, in FigureViews views, in HeroViews own)
    {
        SkyFrame sky = frame.Sky;
        RectangleF view = frame.View.Rect;
        _walkers.Collect(in views, in own, art, in view, frame.Downed, sky.Time);
        this.Puddles.Follow(frame.Chunks, sky.Ground.Puddles);
        this.Drips.Begin(in view, sky.Rich && !sky.ReduceMotion ? sky.Ground.SinceRain : float.PositiveInfinity);
        this.Caps.Snow = sky.Ground.Snow;
        if (sky.Rich)
        {
            this.Prints.Step(_walkers.All, frame.Dt, sky.Ground.SinceRain <= 0f, sky.Ground.Sand > WetSand, view);
        }
    }

    /// <summary>Draws what lies flat on the ground, before the shades of the sky so that every shade falls on it.</summary>
    public void DrawGround(in WorldFrame frame, GeometryBatch batch, ColorRgba skyTint)
    {
        SkyFrame sky = frame.Sky;
        RectangleF view = frame.View.Rect;
        this.Puddles.Draw(batch, in view, skyTint, sky.Night, sky.ReduceMotion || !sky.Rich ? 0f : sky.Time);
        if (sky.Rich)
        {
            PrintPainter.Draw(batch, this.Prints.Prints, in view);
        }
    }

    /// <summary>Draws the light the puddles give back, once the lamps of the ground are collected.</summary>
    public void DrawGleams(in WorldFrame frame, GeometryBatch batch, List<PointLight> lights)
    {
        ArgumentNullException.ThrowIfNull(lights);
        SkyFrame sky = frame.Sky;
        PlayerLightProfile carried = frame.HeroLight;

        // The hero's own lantern is hung by the lighting pass, later: it is lent for the gleams and taken back.
        int lit = lights.Count;
        HeroLantern.Collect(lights, frame.Hero, in carried, coreless: false, in sky);
        this.Puddles.DrawGleams(batch, frame.View.Rect, CollectionsMarshal.AsSpan(lights), sky.Night);
        lights.RemoveRange(lit, lights.Count - lit);
    }

    /// <summary>Draws what is in the air: the drips of the places gathered this frame, breath and steam.</summary>
    public void DrawAir(in WorldFrame frame, GeometryBatch batch, Houses? houses, IWorldTerrainView terrain)
    {
        SkyFrame sky = frame.Sky;
        if (!sky.Rich || terrain.WorldKind == Carbon.Contracts.Common.Worlds.WorldKind.Dungeon)
        {
            return;
        }

        RectangleF view = frame.View.Rect;
        if (!sky.ReduceMotion && sky.Ground.Wet > 0f)
        {
            if (houses is not null)
            {
                this.Drips.AddEaves(houses, frame.TileSize, in view);
            }

            this.Drips.TakeCrowns();
            this.Drips.Draw(batch, frame.Chunks, this.Puddles, sky.Ground.SinceRain, sky.Time);
        }

        BreathPainter.Draw(batch, _walkers.All, sky.Time, sky.Wind, sky.ReduceMotion);
        SteamPainter.Draw(batch, this.Puddles, frame.TileSize, in view, sky.Ground.SunOnWet, sky.Time, sky.Wind, sky.ReduceMotion);
    }
}
