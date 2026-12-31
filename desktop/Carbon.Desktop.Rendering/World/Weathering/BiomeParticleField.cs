// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Rendering.Atmospherics.Biomes;
using Carbon.Desktop.Rendering.Atmospherics.Particles;
using Carbon.Desktop.Rendering.Atmospherics.Weather;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Desktop.Rendering.Common.Mines;
using Carbon.Desktop.Rendering.World.Terrain.Roofs;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Building;

namespace Carbon.Desktop.Rendering.World.Weathering;

/// <summary>
/// Draws the particles of the biome under the camera (<see cref="BiomeParticles"/>, <see cref="SandStreaks"/>),
/// cross-fading with <see cref="BiomeCrossFade"/> when it changes.
/// </summary>
internal sealed class BiomeParticleField
{
    /// <summary>The most point lights the glowing kinds add in one frame.</summary>
    public const int MaxLights = 8;

    /// <summary>The most quads a view holds: 1,000 vertices.</summary>
    public const int MaxQuads = 250;

    private const float MinLayerWeight = 0.02f;
    private const float LightRadius = 16f;
    private const float LightIntensity = 0.45f;

    // Of the lights a frame may hold, the share that is asked for, so the cap seldom cuts the far end of the view off.
    private const float LightShare = 0.75f;
    private const float SporeShadeShare = 0.4f;

    private static readonly ColorRgba s_sporeShade = new(0x10, 0x1C, 0x10);

    private int _quads;
    private int _lights;

    /// <summary>Gets the biome under the camera and how far it has faded in.</summary>
    public BiomeCrossFade Fade { get; } = new();

    /// <summary>Advances the cross-fade and the sampling clock by one frame.</summary>
    /// <returns><see langword="true"/> when the renderer should sample the biome under the camera now.</returns>
    public bool Advance(float dt) => this.Fade.Advance(dt);

    /// <summary>Draws the particles of the current and previous biome.</summary>
    /// <param name="batch">The world geometry batch.</param>
    /// <param name="scene">The frame.</param>
    /// <param name="lights">The frame's light list; glowing kinds append to it on High quality at night.</param>
    /// <param name="buildings">Building grid used to hide particles over roofed tiles.</param>
    /// <param name="tileSize">World tile edge when <paramref name="buildings"/> or <paramref name="houses"/> is given.</param>
    /// <param name="houses">Houses in view for roofed tile checks.</param>
    public void Draw(
        GeometryBatch batch,
        in ParticleScene scene,
        List<PointLight> lights,
        BuildingGrid? buildings = null,
        float tileSize = 0f,
        HousesInView? houses = null)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(lights);
        if (!this.Fade.HasBiome || scene.Opacity < MinLayerWeight)
        {
            return;
        }

        _quads = 0;
        _lights = 0;
        Roofs roofs = new(buildings, tileSize, houses);
        float blend = this.Fade.Blend;
        ReadOnlySpan<ParticleShed> current = BiomeParticles.ShedBy(this.Fade.Current);
        ReadOnlySpan<ParticleShed> previous = this.Fade.Previous != this.Fade.Current ? BiomeParticles.ShedBy(this.Fade.Previous) : [];
        foreach (ParticleShed shed in current)
        {
            // What both lands shed is one layer at full weight, not two that share it.
            float share = Sheds(previous, shed.Kind) ? 1f : blend;
            this.DrawShed(batch, in scene, shed, share, lights, in roofs);
        }

        foreach (ParticleShed shed in previous)
        {
            if (!Sheds(current, shed.Kind))
            {
                this.DrawShed(batch, in scene, shed, 1f - blend, lights, in roofs);
            }
        }
    }

    /// <summary>
    /// Draws the air of a place under the ground, inside the same number of quads: none of it fades with a land, and none
    /// of it gives a light.
    /// </summary>
    public void DrawUnder(GeometryBatch batch, in ParticleScene scene, UndergroundSpot spot, List<PointLight> lights)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(lights);
        _quads = 0;
        _lights = 0;
        Roofs roofs = new(null, 0f, null);
        foreach (ParticleShed shed in BiomeParticles.ShedUnder(spot.Place, spot.Mine))
        {
            // Low holds a third of the air and none of the wisps.
            if (shed.Kind == AmbientParticleKind.Wisp && scene.Quality == GraphicsQuality.Low)
            {
                continue;
            }

            float count = BiomeParticles.CountFor(shed.PerScreen, scene.Quality, scene.ReduceMotion);
            if (shed.Kind == AmbientParticleKind.CaveDrip)
            {
                this.DrawDrips(batch, in scene, count);
            }
            else
            {
                this.DrawMotes(batch, in scene, shed.Kind, count, scene.Opacity, lights, in roofs);
            }
        }
    }

    // A drop falls forty units in a moment, leaves a ring that opens and is gone, and its place waits for the next.
    private void DrawDrips(GeometryBatch batch, in ParticleScene scene, float count)
    {
        const float Fall = 40f;
        const float FallShare = 0.16f;
        const float RingShare = 0.14f;
        float pixel = BiomeParticles.CellOf(WildPixels.Of(batch));
        RectangleF view = scene.View;
        float slots = BiomeParticles.SlotsPerSquare(count, view.Width * view.Height);
        float pace = scene.ReduceMotion ? 0.5f : 1f;
        Squares squares = Squares.Around(view);
        for (int sy = squares.Top; sy <= squares.Bottom; sy++)
        {
            for (int sx = squares.Left; sx <= squares.Right; sx++)
            {
                for (int slot = 0; slot < slots; slot++)
                {
                    if (!BiomeParticles.IsTaken(AmbientParticleKind.CaveDrip, sx, sy, slot, slots))
                    {
                        continue;
                    }

                    (Vector2 landing, float part) = BiomeParticles.Drip(sx, sy, slot, scene.Time * pace);
                    if (!Holds(in view, landing) || _quads + 5 > MaxQuads)
                    {
                        continue;
                    }

                    Vector2 foot = WildPixels.Snap(landing, pixel);
                    ColorRgba color = BiomeParticles.DripColor;
                    if (part < FallShare)
                    {
                        float fallen = part / FallShare;
                        Vector2 at = WildPixels.Snap(foot - new Vector2(0f, Fall * (1f - (fallen * fallen))), pixel);
                        WildPixels.Block(batch, at, 0, -1, 1, 2, color, pixel);
                        _quads++;
                    }
                    else if (part < FallShare + RingShare)
                    {
                        float spread = (part - FallShare) / RingShare;
                        int reach = 1 + (int)(spread * 2f);
                        ColorRgba ring = color with { A = (byte)(color.A * (1f - spread)) };
                        WildPixels.Block(batch, foot, -reach, 0, 1, 1, ring, pixel);
                        WildPixels.Block(batch, foot, reach, 0, 1, 1, ring, pixel);
                        WildPixels.Block(batch, foot, -reach + 1, -1, (reach * 2) - 1, 1, ring, pixel);
                        WildPixels.Block(batch, foot, -reach + 1, 1, (reach * 2) - 1, 1, ring, pixel);
                        _quads += 4;
                    }
                }
            }
        }
    }

    internal static bool IsParticleHidden(float opacityScale, BuildingGrid? buildings, Vector2 position, float tileSize, HousesInView? houses = null)
    {
        if (opacityScale < MinLayerWeight)
        {
            return true;
        }

        if (tileSize <= 0f)
        {
            return false;
        }

        int tx = (int)MathF.Floor(position.X / tileSize);
        int ty = (int)MathF.Floor(position.Y / tileSize);
        if (houses is not null)
        {
            return houses.IsRoofedTile(tx, ty);
        }

        return buildings is not null && buildings.Roofs.IsRoofedAt(tx, ty);
    }

    private static bool Sheds(ReadOnlySpan<ParticleShed> sheds, AmbientParticleKind kind)
    {
        foreach (ParticleShed shed in sheds)
        {
            if (shed.Kind == kind)
            {
                return true;
            }
        }

        return false;
    }

    private void DrawShed(
        GeometryBatch batch, in ParticleScene scene, ParticleShed shed, float share, List<PointLight> lights, in Roofs roofs)
    {
        float shown = share * scene.Opacity;
        if (shed.Kind == AmbientParticleKind.Snow)
        {
            // Snow that falls from the sky takes the place of the flakes the biome sheds by itself.
            shown *= Math.Clamp(1f - (scene.Rain * 3f), 0f, 1f);
        }

        if (shown < MinLayerWeight)
        {
            return;
        }

        float area = scene.View.Width * scene.View.Height;
        float count = BiomeParticles.CountFor(shed.PerScreen, scene.Quality, scene.ReduceMotion);
        if (shed.Kind == AmbientParticleKind.Sand)
        {
            this.DrawSand(batch, in scene, BiomeParticles.SlotsPerSquare(count / SandStreaks.RowsPerBand, area), shown, in roofs);
        }
        else
        {
            this.DrawMotes(batch, in scene, shed.Kind, count, shown, lights, in roofs);
        }
    }

    private void DrawMotes(
        GeometryBatch batch, in ParticleScene scene, AmbientParticleKind kind, float count, float shown, List<PointLight> lights, in Roofs roofs)
    {
        float pixel = BiomeParticles.CellOf(WildPixels.Of(batch));
        RectangleF view = scene.View;
        float slots = BiomeParticles.SlotsPerSquare(count, view.Width * view.Height);

        // Which motes glow is their own, so the lights lie all over the view and stay with their motes.
        float glowing = LightShare * MaxLights / MathF.Max(1f, count);
        bool glows = scene.Quality == GraphicsQuality.High && scene.Night > 0.5f &&
            kind is AmbientParticleKind.Embers or AmbientParticleKind.Spores;
        Squares squares = Squares.Around(view);
        for (int sy = squares.Top; sy <= squares.Bottom; sy++)
        {
            for (int sx = squares.Left; sx <= squares.Right; sx++)
            {
                for (int slot = 0; slot < slots; slot++)
                {
                    if (!BiomeParticles.IsTaken(kind, sx, sy, slot, slots))
                    {
                        continue;
                    }

                    Particle particle = BiomeParticles.Sample(
                        kind, sx, sy, slot, scene.Time, kind is AmbientParticleKind.Petals or AmbientParticleKind.Leaves ? scene.LeafWind : scene.Wind,
                        scene.ReduceMotion, scene.ReduceFlashes);
                    byte alpha = (byte)(particle.Color.A * Math.Min(1f, shown));
                    if (alpha == 0 || !Holds(in view, particle.Position) || roofs.Hide(particle.Position) || _quads + 4 > MaxQuads)
                    {
                        continue;
                    }

                    if (kind == AmbientParticleKind.Spores)
                    {
                        // A spore is green on green: a faint cell under it, away from the light, sets it off.
                        this.Stamp(batch, particle.Position + new Vector2(pixel, pixel), particle.Shape, s_sporeShade with { A = (byte)(alpha * SporeShadeShare) }, pixel);
                    }

                    this.Stamp(batch, particle.Position, particle.Shape, particle.Color with { A = alpha }, pixel);
                    if (glows && particle.Pick < glowing && _lights < MaxLights)
                    {
                        ColorRgba c = particle.Color;
                        lights.Add(new PointLight(particle.Position, LightRadius, new ColorRgba(c.R, c.G, c.B), LightIntensity * shown));
                        _lights++;
                    }
                }
            }
        }
    }

    private void DrawSand(GeometryBatch batch, in ParticleScene scene, float bands, float shown, in Roofs roofs)
    {
        float pixel = BiomeParticles.CellOf(WildPixels.Of(batch));
        RectangleF view = scene.View;
        Squares squares = Squares.Around(view);
        for (int sy = squares.Top; sy <= squares.Bottom; sy++)
        {
            for (int sx = squares.Left; sx <= squares.Right; sx++)
            {
                for (int band = 0; band < bands; band++)
                {
                    if (!BiomeParticles.IsTaken(AmbientParticleKind.Sand, sx, sy, band, bands))
                    {
                        continue;
                    }

                    for (int row = 0; row < SandStreaks.RowsPerBand; row++)
                    {
                        SandStreak streak = SandStreaks.Sample(sx, sy, band, row, scene.Time, scene.ReduceMotion, pixel);
                        byte alpha = (byte)(streak.Color.A * Math.Min(1f, shown));
                        if (alpha == 0 || !Holds(in view, streak.Position) || roofs.Hide(streak.Position) || _quads + 2 > MaxQuads)
                        {
                            continue;
                        }

                        Vector2 at = WildPixels.Snap(streak.Position, pixel);
                        ColorRgba color = streak.Color with { A = alpha };
                        WildPixels.Block(batch, at, 0, 0, streak.Lead, 1, color, pixel);
                        WildPixels.Block(batch, at, streak.Lead + streak.Gap, 0, streak.Tail, 1, color, pixel);
                        _quads += 2;
                    }
                }
            }
        }
    }

    private void Stamp(GeometryBatch batch, Vector2 position, MoteShape shape, ColorRgba color, float pixel)
    {
        Vector2 at = WildPixels.Snap(position, pixel);
        ((int columns, int rows), (int column, int row, int moreColumns, int moreRows)) = MoteShapes.Blocks(shape);
        WildPixels.Block(batch, at, 0, 0, columns, rows, color, pixel);
        _quads++;
        if (moreColumns > 0)
        {
            WildPixels.Block(batch, at, column, row, moreColumns, moreRows, color, pixel);
            _quads++;
        }
    }

    private static bool Holds(in RectangleF view, Vector2 at) =>
        at.X >= view.X && at.X <= view.X + view.Width && at.Y >= view.Y && at.Y <= view.Y + view.Height;

    // The squares whose particles can reach the view.
    private readonly record struct Squares(int Left, int Right, int Top, int Bottom)
    {
        public static Squares Around(in RectangleF view) => new(
            (int)MathF.Floor((view.X - BiomeParticles.Overhang) / BiomeParticles.GridSize),
            (int)MathF.Floor((view.X + view.Width + BiomeParticles.Overhang) / BiomeParticles.GridSize),
            (int)MathF.Floor((view.Y - BiomeParticles.Overhang) / BiomeParticles.GridSize),
            (int)MathF.Floor((view.Y + view.Height + BiomeParticles.Overhang) / BiomeParticles.GridSize));
    }

    private readonly record struct Roofs(BuildingGrid? Buildings, float TileSize, HousesInView? Houses)
    {
        public bool Hide(Vector2 position) => IsParticleHidden(1f, this.Buildings, position, this.TileSize, this.Houses);
    }
}
