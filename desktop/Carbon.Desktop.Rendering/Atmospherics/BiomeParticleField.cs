// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Rendering.World.Terrain.Roofs;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building;

namespace Carbon.Desktop.Rendering.Atmospherics;

/// <summary>What the particles of one frame are drawn for.</summary>
/// <param name="Time">Animation clock in seconds.</param>
/// <param name="View">The part of the world the camera shows.</param>
/// <param name="Quality">The graphics preset.</param>
/// <param name="Night">How dark it is: 0 at noon, 1 at midnight.</param>
/// <param name="Rain">How hard it rains: falling snow takes the place of a biome's own flakes.</param>
/// <param name="Opacity">Outdoor visibility, 1 outdoors and 0 indoors.</param>
/// <param name="ReduceMotion">Half as many, half as fast.</param>
/// <param name="ReduceFlashes">Embers hold their light.</param>
internal readonly record struct ParticleScene(
    float Time, RectangleF View, GraphicsQuality Quality, float Night, float Rain, float Opacity, bool ReduceMotion, bool ReduceFlashes);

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

    private static readonly ColorRgba s_flakeShade = new(0x3E, 0x52, 0x8C);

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
        this.DrawBiome(batch, in scene, this.Fade.Current, blend, lights, in roofs);
        if (this.Fade.Previous != this.Fade.Current)
        {
            this.DrawBiome(batch, in scene, this.Fade.Previous, 1f - blend, lights, in roofs);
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

        return buildings is not null && buildings.IsRoofedAt(tx, ty);
    }

    private void DrawBiome(
        GeometryBatch batch, in ParticleScene scene, BiomeKind biome, float blend, List<PointLight> lights, in Roofs roofs)
    {
        float weight = blend * scene.Opacity;
        if (weight < MinLayerWeight)
        {
            return;
        }

        float area = scene.View.Width * scene.View.Height;
        foreach (ParticleShed shed in BiomeParticles.ShedBy(biome))
        {
            float shown = weight;
            if (shed.Kind == AmbientParticleKind.Snow)
            {
                // Snow that falls from the sky takes the place of the flakes the biome sheds by itself.
                shown *= Math.Clamp(1f - (scene.Rain * 3f), 0f, 1f);
            }

            if (shown < MinLayerWeight)
            {
                continue;
            }

            float count = BiomeParticles.CountFor(shed.PerScreen, scene.Quality, scene.ReduceMotion);
            if (shed.Kind == AmbientParticleKind.Sand)
            {
                this.DrawSand(batch, in scene, BiomeParticles.SlotsPerSquare(count / SandStreaks.RowsPerBand, area), shown, in roofs);
            }
            else
            {
                this.DrawMotes(batch, in scene, shed.Kind, BiomeParticles.SlotsPerSquare(count, area), shown, lights, in roofs);
            }
        }
    }

    private void DrawMotes(
        GeometryBatch batch, in ParticleScene scene, AmbientParticleKind kind, float slots, float shown, List<PointLight> lights, in Roofs roofs)
    {
        float pixel = BiomeParticles.CellOf(WildPixels.Of(batch));
        RectangleF view = scene.View;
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
                        kind, sx, sy, slot, scene.Time, scene.Rain, scene.ReduceMotion, scene.ReduceFlashes);
                    byte alpha = (byte)(particle.Color.A * Math.Min(1f, shown));
                    if (alpha == 0 || !Holds(in view, particle.Position) || roofs.Hide(particle.Position) || _quads + 4 > MaxQuads)
                    {
                        continue;
                    }

                    if (kind == AmbientParticleKind.Snow)
                    {
                        // A flake is white on white ground: a blue-violet cell under it, away from the light, sets it off.
                        this.Stamp(batch, particle.Position + new Vector2(pixel, pixel), particle.Shape, s_flakeShade with { A = (byte)(alpha * 0.45f) }, pixel);
                    }

                    this.Stamp(batch, particle.Position, particle.Shape, particle.Color with { A = alpha }, pixel);
                    if (glows && _lights < MaxLights)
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
            (int)MathF.Floor((view.X - BiomeParticles.Reach) / BiomeParticles.GridSize),
            (int)MathF.Floor((view.X + view.Width + BiomeParticles.Reach) / BiomeParticles.GridSize),
            (int)MathF.Floor((view.Y - BiomeParticles.Reach) / BiomeParticles.GridSize),
            (int)MathF.Floor((view.Y + view.Height + BiomeParticles.Reach) / BiomeParticles.GridSize));
    }

    private readonly record struct Roofs(BuildingGrid? Buildings, float TileSize, HousesInView? Houses)
    {
        public bool Hide(Vector2 position) => IsParticleHidden(1f, this.Buildings, position, this.TileSize, this.Houses);
    }
}
