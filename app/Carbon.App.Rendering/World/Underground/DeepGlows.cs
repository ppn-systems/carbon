// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.App.Rendering.Cells;
using Carbon.App.Rendering.Common.LightingAndWeather;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;

namespace Carbon.App.Rendering.World.Underground;

/// <summary>
/// What the liquids of the underworld give: the orange of lava and its bursting bubbles, the cold glow at the rim of a
/// lake of the Glowcap Forest, the glints on the clear water of the Crystal Forest and, now and then, one ring on the
/// still black water of the Sunless Shore. Each square of the ground is read once. Allocation-free once the squares in view
/// are known.
/// </summary>
internal sealed class DeepGlows
{
    /// <summary>The side of a square in tiles.</summary>
    public const int Square = 4;

    private const int Most = 1024;
    private const float Margin = 200f;
    private const float Cell = 1.5f;
    private const uint PickSalt = 73u;

    private static readonly ColorRgba s_lavaLight = new(0xFF, 0x7A, 0x22);
    private static readonly ColorRgba s_bubble = new(0xFF, 0xC8, 0x50);
    private static readonly ColorRgba s_bubbleRim = new(0xFF, 0x7A, 0x16);
    private static readonly ColorRgba s_capLight = new(0x48, 0xE8, 0xD0);
    private static readonly ColorRgba s_capSpeck = new(0xB4, 0xFF, 0xEC);
    private static readonly ColorRgba s_crystalLight = new(0xA8, 0x90, 0xFF);
    private static readonly ColorRgba s_glint = new(0xEE, 0xE6, 0xFF);
    // Without the richer light the banks stack into a haze over the hero, so they give less.
    private const float LowBank = 0.4f;

    private static readonly ColorRgba s_ring = new(0x60, 0x70, 0x90);

    private readonly Dictionary<(int X, int Y), DeepGlowSquare> _squares = new(Most);
    private ChunkWorld2D? _world;

    /// <summary>Draws what stirs in view and adds its light.</summary>
    public void Draw(
        GeometryBatch batch, ChunkWorld2D world, List<PointLight> lights, in RectangleF view, float time, bool reduceMotion,
        bool rich, bool collectLights)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(lights);
        if (world.Generator is not UnderworldWorldGenerator deep)
        {
            return;
        }

        if (!ReferenceEquals(world, _world) || _squares.Count >= Most)
        {
            _world = world;
            _squares.Clear();
        }

        float side = Square * world.TileSize;
        float clock = reduceMotion ? 0f : time;
        for (int sy = Index(view.Y - Margin, side); sy <= Index(view.Y + view.Height + Margin, side); sy++)
        {
            for (int sx = Index(view.X - Margin, side); sx <= Index(view.X + view.Width + Margin, side); sx++)
            {
                if (!_squares.TryGetValue((sx, sy), out DeepGlowSquare square))
                {
                    square = Read(world, deep, sx, sy);
                    _squares[(sx, sy)] = square;
                }

                if (!square.IsLive)
                {
                    continue;
                }

                // Each square breathes in its own time.
                float phase = CellHash.Unit(sx, sy, PickSalt) * MathF.Tau;
                if (collectLights)
                {
                    Light(lights, in square, clock, phase, rich ? 1f : LowBank);
                }

                if (rich)
                {
                    Stir(batch, in square, world.TileSize, clock, phase);
                }
            }
        }
    }

    private static void Light(List<PointLight> lights, in DeepGlowSquare square, float time, float phase, float bank)
    {
        float breath = 0.9f + (0.1f * MathF.Sin((time * 1.1f) + phase));
        if (square.Lava > 0)
        {
            float share = square.Lava / (float)(Square * Square);
            lights.Add(new PointLight(
                square.LavaMiddle, 96f + (56f * share), s_lavaLight, (0.28f + (0.42f * share)) * breath, Coreless: true, Unnaming: true));
        }

        if (square.Bank == 0)
        {
            return;
        }

        if (square.Region == BiomeKind.GlowcapForest)
        {
            lights.Add(new PointLight(square.BankMiddle, 88f, s_capLight, 0.34f * bank * breath, Unnaming: true));
        }
        else if (square.Region == BiomeKind.CrystalForest)
        {
            lights.Add(new PointLight(square.BankMiddle, 88f, s_crystalLight, 0.32f * bank * breath, Unnaming: true));
        }
    }

    private static void Stir(GeometryBatch batch, in DeepGlowSquare square, float tileSize, float time, float phase)
    {
        if (square.Lava >= 3)
        {
            Bubble(batch, square.First, time, phase);
            if (square.Lava >= 9)
            {
                Bubble(batch, square.Second, time + 1.7f, phase * 2f);
            }
        }

        if (square.Bank == 0)
        {
            return;
        }

        if (square.Region == BiomeKind.GlowcapForest)
        {
            Rim(batch, in square, tileSize, time, phase);
        }
        else if (square.Region == BiomeKind.CrystalForest)
        {
            Glint(batch, square.First, time, phase);
            Glint(batch, square.Second, time + 1.3f, phase * 3f);
        }
        else if (square.Region == BiomeKind.SunlessShore)
        {
            Ring(batch, square.Second, time, phase);
        }
    }

    // A bubble swells on the lava, bursts into a ring and is gone.
    private static void Bubble(GeometryBatch batch, Vector2 at, float time, float phase)
    {
        float turn = ((time / 2.6f) + (phase / MathF.Tau)) % 1f;
        if (turn < 0.55f)
        {
            float size = Cell * (1f + MathF.Floor(turn * 7f));
            batch.FillRectangle(new RectangleF(at.X - (size * 0.5f), at.Y - (size * 0.5f), size, size), s_bubbleRim);
            batch.FillRectangle(new RectangleF(at.X - (size * 0.25f), at.Y - (size * 0.5f), size * 0.5f, size * 0.5f), s_bubble);
            return;
        }

        if (turn < 0.75f)
        {
            float reach = 5f + ((turn - 0.55f) * 40f);
            ColorRgba spark = s_bubble with { A = (byte)(255f * (0.75f - turn) * 5f) };
            batch.FillRectangle(new RectangleF(at.X - reach, at.Y, Cell * 2f, Cell), spark);
            batch.FillRectangle(new RectangleF(at.X + reach - Cell, at.Y, Cell * 2f, Cell), spark);
            batch.FillRectangle(new RectangleF(at.X, at.Y - reach, Cell, Cell * 2f), spark);
        }
    }

    // Bright specks lie along the edge where the water meets the caps' ground.
    private static void Rim(GeometryBatch batch, in DeepGlowSquare square, float tileSize, float time, float phase)
    {
        Vector2 out01 = square.BankSide / tileSize;
        Vector2 along = new(-out01.Y, out01.X);
        Vector2 edge = square.First + (square.BankSide * 0.5f);
        for (int i = 0; i < 4; i++)
        {
            float shine = 0.6f + (0.4f * MathF.Sin((time * 1.4f) + phase + (i * 2.1f)));
            Vector2 at = edge + (along * ((i - 1.5f) * 8f)) - (out01 * (2f + ((i & 1) * 3f)));
            batch.FillRectangle(new RectangleF(at.X, at.Y, Cell * 2f, Cell), s_capSpeck with { A = (byte)(230f * shine) });
            batch.FillRectangle(new RectangleF(at.X - Cell, at.Y - Cell, Cell * 4f, Cell * 3f), s_capLight with { A = (byte)(60f * shine) });
        }
    }

    private static void Glint(GeometryBatch batch, Vector2 at, float time, float phase)
    {
        float turn = ((time / 3.2f) + (phase / MathF.Tau)) % 1f;
        float shine = MathF.Max(0f, 1f - (MathF.Abs(turn - 0.3f) * 5f));

        // Held still, a glint is a faint one.
        byte alpha = (byte)(90f + (160f * shine));
        batch.FillRectangle(new RectangleF(at.X - (Cell * 2f), at.Y, Cell * 5f, Cell), s_glint with { A = alpha });
        batch.FillRectangle(new RectangleF(at.X, at.Y - (Cell * 2f), Cell, Cell * 5f), s_glint with { A = (byte)(alpha * shine) });
    }

    // One drop in a long while: the water of the shore is otherwise still.
    private static void Ring(GeometryBatch batch, Vector2 at, float time, float phase)
    {
        float turn = ((time / 9f) + (phase / MathF.Tau)) % 1f;
        if (turn > 0.2f)
        {
            return;
        }

        float reach = 3f + (turn * 60f);
        ColorRgba line = s_ring with { A = (byte)(200f * (1f - (turn * 5f))) };
        batch.FillRectangle(new RectangleF(at.X - reach, at.Y - (reach * 0.5f), reach * 2f, Cell), line);
        batch.FillRectangle(new RectangleF(at.X - reach, at.Y + (reach * 0.5f), reach * 2f, Cell), line);
        batch.FillRectangle(new RectangleF(at.X - reach - Cell, at.Y - (reach * 0.5f), Cell, reach), line);
        batch.FillRectangle(new RectangleF(at.X + reach, at.Y - (reach * 0.5f), Cell, reach), line);
    }

    private static DeepGlowSquare Read(ChunkWorld2D world, UnderworldWorldGenerator deep, int squareX, int squareY)
    {
        float tileSize = world.TileSize;
        int left = squareX * Square;
        int top = squareY * Square;
        int lava = 0;
        int bank = 0;
        Vector2 lavaSum = default;
        Vector2 bankSum = default;
        Vector2 side = default;
        Vector2 bankFirst = default;
        Vector2 first = default;
        Vector2 second = default;
        int liquid = 0;
        int start = (int)(CellHash.Of(squareX, squareY, PickSalt) % (Square * Square));
        for (int i = 0; i < Square * Square; i++)
        {
            int at = (start + (i * 7)) % (Square * Square);
            int x = left + (at % Square);
            int y = top + (at / Square);
            MapTile tile = world.Ground.PeekTile(x, y);
            bool molten = BiomeLand.IsLava(in tile);
            if (!molten && !WaterWading.IsWater(tile.Biome))
            {
                continue;
            }

            Vector2 middle = new((x + 0.5f) * tileSize, (y + 0.5f) * tileSize);
            if (liquid++ == 0)
            {
                first = middle;
            }

            second = liquid <= 5 ? middle : second;
            if (molten)
            {
                lava++;
                lavaSum += middle;
                continue;
            }

            if (TryDrySide(world, x, y, out Vector2 dry))
            {
                if (bank++ == 0)
                {
                    side = dry * tileSize;
                    bankFirst = middle;
                }

                bankSum += middle;
            }
        }

        return new DeepGlowSquare(
            deep.RegionAt(left + (Square / 2), top + (Square / 2)), lava, lava > 0 ? lavaSum / lava : default, bank,
            bank > 0 ? bankSum / bank : default, side, bank > 0 ? bankFirst : first, second);
    }

    private static bool TryDrySide(ChunkWorld2D world, int x, int y, out Vector2 side)
    {
        ReadOnlySpan<(int X, int Y)> sides = [(0, -1), (0, 1), (-1, 0), (1, 0)];
        foreach ((int dx, int dy) in sides)
        {
            MapTile near = world.Ground.PeekTile(x + dx, y + dy);
            if (!WaterWading.IsWater(near.Biome))
            {
                side = new Vector2(dx, dy);
                return true;
            }
        }

        side = default;
        return false;
    }

    private static int Index(float at, float side) => (int)MathF.Floor(at / side);
}
