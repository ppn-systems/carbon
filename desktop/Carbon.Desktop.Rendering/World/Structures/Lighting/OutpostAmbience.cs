// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Landmarks.Outposts;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.World.Structures.Lighting;

/// <summary>
/// What hangs over a held outpost, told apart at first sight (ADR-205 D13): the black smoke of a gnoll camp, the cold light
/// of a broken watchtower, the embers of an ashen altar. It ends with the banner, which is seen to sink and fall.
/// </summary>
internal sealed class OutpostAmbience
{
    private const int Tracked = 4;
    private const float FallSeconds = 1.2f;
    private const float LieSeconds = 1.0f;

    private static readonly ColorRgba s_soot = new(34, 28, 28, 180);
    private static readonly ColorRgba s_sootLit = new(96, 84, 80, 150);
    private static readonly ColorRgba s_coldMote = new(176, 220, 255, 220);
    private static readonly ColorRgba s_ember = new(255, 132, 42, 235);
    private static readonly ColorRgba s_pole = new(63, 42, 20, 255);
    private static readonly ColorRgba s_cloth = new(153, 27, 27, 255);

    private static readonly StationLight s_coldLight = new(new Vector2(16f, 8f), 210f, 0.85f, new ColorRgba(110, 170, 255), 0.04f);
    private static readonly StationLight s_emberLight = new(new Vector2(16f, 20f), 180f, 0.80f, new ColorRgba(255, 92, 40), 0.09f);

    private readonly VisibleStructureEffectIndex _index = new(StructureKind.WarBanner);
    private readonly (OutpostKind Kind, Vector2 Corner)[] _over = new (OutpostKind, Vector2)[Tracked];
    private int _overCount;
    private float _tileSize;
    private FireScene _scene;
    private readonly (int Tx, int Ty)[] _standing = new (int, int)[Tracked];
    private ChunkWorld2D? _world;
    private int _count;
    private (int Tx, int Ty) _falling;
    private float _fellAt = float.NegativeInfinity;

    /// <summary>
    /// Adds the lights of the held places in view and notes what <see cref="DrawAbove"/> draws. Call in the ground pass.
    /// </summary>
    public void Find(ChunkWorld2D chunkWorld, List<PointLight> lights, in RectangleF view, in FireScene scene)
    {
        ArgumentNullException.ThrowIfNull(chunkWorld);
        _overCount = 0;
        _tileSize = chunkWorld.TileSize;
        _scene = scene;
        if (chunkWorld.Generator is not IOutpostSites { Outposts: { } outposts })
        {
            return;
        }

        if (!ReferenceEquals(_world, chunkWorld))
        {
            _world = chunkWorld;
            _count = 0;
            _fellAt = float.NegativeInfinity;
        }

        _ = _index.Refresh(chunkWorld);
        ReadOnlySpan<(int Tx, int Ty)> banners = _index.GetSpan(StructureKind.WarBanner);
        this.NoteFallen(chunkWorld, scene.Time);
        float tileSize = chunkWorld.TileSize;
        foreach ((int tx, int ty) in banners)
        {
            this.Remember(tx, ty);
            (int cellX, int cellY) = OutpostResolver.Grid.CellOfTile(tx, ty);
            if (outposts.TryPeekCell(cellX, cellY, out OutpostSite site) && site.TileX == tx && site.TileY == ty)
            {
                Vector2 corner = new(tx * tileSize, ty * tileSize);
                Light(site.Kind, corner, tileSize / 32f, lights, in view, in scene);
                if (_overCount < Tracked)
                {
                    _over[_overCount++] = (site.Kind, corner);
                }
            }
        }
    }

    /// <summary>Draws smoke, motes, embers and a falling banner over everything that stands, once after each <see cref="Find"/>.</summary>
    public void DrawAbove(GeometryBatch batch)
    {
        ArgumentNullException.ThrowIfNull(batch);
        FireScene scene = _scene;
        if (scene.Rich)
        {
            for (int i = 0; i < _overCount; i++)
            {
                DrawOver(batch, _over[i].Kind, _over[i].Corner, _tileSize / 32f, in scene);
            }

            this.DrawFall(batch, _tileSize, in scene);
        }

        _overCount = 0;
    }

    private static float SeedOf(Vector2 corner) => AmbientAnimator.Hash01(2053u, (int)corner.X + (int)(corner.Y * 31f));

    private static void Light(
        OutpostKind kind, Vector2 corner, float scale, List<PointLight> lights, in RectangleF view, in FireScene scene)
    {
        if (kind != OutpostKind.GnollCamp && scene.CollectLights)
        {
            StationLight light = kind == OutpostKind.BrokenWatchtower ? s_coldLight : s_emberLight;
            StationLights.Shine(lights, in light, corner + (light.Offset * scale), scene.Time, SeedOf(corner), scene.SteadyLight, in view);
        }
    }

    private static void DrawOver(GeometryBatch batch, OutpostKind kind, Vector2 corner, float scale, in FireScene scene)
    {
        float seed = SeedOf(corner);
        if (kind == OutpostKind.GnollCamp)
        {
            Smoke(batch, corner + (new Vector2(-70f, -30f) * scale), scene.Cell, scene.Time, seed, in scene);
            Smoke(batch, corner + (new Vector2(96f, 40f) * scale), scene.Cell, scene.Time, seed + 0.43f, in scene);
        }
        else if (kind == OutpostKind.BrokenWatchtower)
        {
            Motes(batch, corner + (new Vector2(16f, 16f) * scale), scale, scene, seed, s_coldMote, count: 22, seconds: 6f, rise: 46f);
        }
        else
        {
            Motes(batch, corner + (new Vector2(16f, 24f) * scale), scale, scene, seed, s_ember, count: 34, seconds: 2.6f, rise: 92f);
        }
    }

    // A column of soot, seen from far off: thick billows that swell as they climb and lean with the wind.
    private static void Smoke(GeometryBatch batch, Vector2 from, float cell, float time, float seed, in FireScene scene)
    {
        const int puffs = 34;
        for (int i = 0; i < puffs; i++)
        {
            float age = AmbientAnimator.Frac((time / 7f) + (i / (float)puffs) + seed);
            float own = AmbientAnimator.Hash01(541u, i);
            float radius = cell * (3.5f + (age * 10f) + (own * 3f));
            float sway = ((own - 0.5f) * (6f + (age * 26f))) + (MathF.Sin((age * 6f) + (own * 6f)) * 4f);
            float lean = (age * age * 40f) + sway + SmokeDrift.Of(scene.Wind, from, age * 4f);
            Vector2 at = from + new Vector2(lean, -age * 165f);
            float fade = MathF.Min(1f, age * 8f) * (1f - age);
            batch.FillCircle(at, radius, s_soot.WithAlphaFactor(fade), 10);
            batch.FillCircle(at - new Vector2(radius * 0.25f, radius * 0.3f), radius * 0.55f, s_sootLit.WithAlphaFactor(fade * 0.7f), 8);
        }
    }

    // Small lights that climb out of the ground all about the middle of the place.
    private static void Motes(
        GeometryBatch batch, Vector2 middle, float scale, FireScene scene, float seed, ColorRgba color, int count, float seconds,
        float rise)
    {
        for (int i = 0; i < count; i++)
        {
            float own = AmbientAnimator.Hash01(977u, i + (int)(seed * 4096f));
            float age = AmbientAnimator.Frac((scene.Time / seconds) + own);
            float turn = i * 2.39996f;
            float out_ = (18f + (110f * AmbientAnimator.Hash01(313u, i))) * scale;
            Vector2 at = middle + new Vector2(MathF.Cos(turn) * out_, (MathF.Sin(turn) * out_ * 0.7f) - (age * rise * scale));
            float side = scene.Cell * (i % 3 == 0 ? 3f : 2f);
            batch.FillRectangle(new RectangleF(at.X, at.Y, side, side), color.WithAlphaFactor(MathF.Sin(age * MathF.PI)));
        }
    }

    private void Remember(int tx, int ty)
    {
        for (int i = 0; i < _count; i++)
        {
            if (_standing[i] == (tx, ty))
            {
                return;
            }
        }

        if (_count < Tracked)
        {
            _standing[_count++] = (tx, ty);
        }
    }

    // A banner gone from a chunk still loaded has fallen; one whose chunk was let go has only passed from sight.
    private void NoteFallen(ChunkWorld2D chunkWorld, float time)
    {
        for (int i = _count - 1; i >= 0; i--)
        {
            (int tx, int ty) = _standing[i];
            bool loaded = chunkWorld.Chunks.TryGet(Chunk2D.ToChunkCoord(tx), Chunk2D.ToChunkCoord(ty), out _);
            if (loaded && chunkWorld.Buildings.TryGetStructure(tx, ty, out StructureTile tile) && tile.Type == StructureKind.WarBanner)
            {
                continue;
            }

            if (loaded)
            {
                _falling = (tx, ty);
                _fellAt = time;
            }

            _standing[i] = _standing[--_count];
        }
    }

    // The pole tips over about its foot, the cloth with it, lies a moment and is gone.
    private void DrawFall(GeometryBatch batch, float tileSize, in FireScene scene)
    {
        float since = scene.Time - _fellAt;
        if (since < 0f || since >= FallSeconds + LieSeconds)
        {
            return;
        }

        float scale = tileSize / 32f;
        float down = MathF.Min(1f, since / FallSeconds);
        float angle = down * down * MathF.PI * 0.5f;
        float alpha = since < FallSeconds ? 1f : 1f - ((since - FallSeconds) / LieSeconds);
        Vector2 foot = new Vector2(_falling.Tx * tileSize, _falling.Ty * tileSize) + (new Vector2(16f, 29f) * scale);
        Vector2 along = new(MathF.Sin(angle), -MathF.Cos(angle));
        Vector2 across = new(-along.Y, along.X);
        Vector2 head = foot + (along * 27f * scale);
        Vector2 hem = foot + (along * 10f * scale);
        Vector2 half = across * 8f * scale;
        ColorRgba cloth = s_cloth.WithAlphaFactor(alpha);
        batch.DrawLine(foot, head, s_pole.WithAlphaFactor(alpha), 2f * scale);
        batch.FillTriangle(head - half, head + half, hem + half, cloth);
        batch.FillTriangle(head - half, hem + half, hem - half, cloth);
    }
}
