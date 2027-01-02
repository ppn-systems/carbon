// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.App.Hud.Codex.Places;
using Carbon.App.Hud.Codex.Scenery;
using Carbon.App.Rendering.Camera;
using Carbon.App.Rendering.Cells;
using Carbon.App.Rendering.Common.LightingAndWeather;
using Carbon.App.Rendering.Common.Mines;
using Carbon.App.Rendering.Composition;
using Carbon.App.Rendering.World.Ruins;
using Carbon.App.Rendering.World.Terrain;
using Carbon.App.Rendering.World.Underground;
using Carbon.App.VectorArt.Compiled;
using Carbon.App.VectorArt.Painting;
using Carbon.Contracts.Maps.Building;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.OpenGL.States;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Graphics.Animation.Directions;
using Silk.NET.OpenGL;

namespace Carbon.ScreenshotTool.Sheets;

/// <summary>
/// The tall pieces of the ruins (prompt 481) in a studio scene on the ground of the underworld, in the game's dark: every
/// piece in both looks beside the hero (<c>ruin_pieces.bmp</c>), the same in solid black (<c>ruin_pieces_black.bmp</c>),
/// the hearth, column and bowl in all four regions (<c>ruin_regions.bmp</c>), and the codex's pictures of the ruins
/// (<c>ruin_codex.bmp</c>).
/// </summary>
internal sealed class RuinPieceSheet : IShowcaseSheet
{
    private const float TileSize = 32f;
    private const float Cell = TileSize / RuinPiecePainter.CellsPerTile;

    // Three screen pixels to a cell of a picture.
    private const float Zoom = 3f / Cell;
    private const int LightStep = 3;

    // The light a lantern gives with empty hands under the ground, and the embers' deep red.
    private static readonly ColorRgba s_lantern = new(255, 206, 150);
    private static readonly ColorRgba s_ember = new(0xC8, 0x30, 0x20);
    private static readonly BlendState s_doubled = new(
        BlendingFactor.DstColor, BlendingFactor.SrcColor, BlendingFactor.Zero, BlendingFactor.One);
    private static readonly BlendState s_silhouette = new(
        BlendingFactor.Zero, BlendingFactor.OneMinusSrcAlpha, BlendingFactor.Zero, BlendingFactor.One);

    private static readonly BiomeKind[] s_regions =
        [BiomeKind.GlowcapForest, BiomeKind.SunlessShore, BiomeKind.CrystalForest, BiomeKind.SeaOfFire];

    private static readonly RuinPieceKind[] s_all =
    [
        RuinPieceKind.HomeHearth, RuinPieceKind.RootColumn, RuinPieceKind.EmberBowl, RuinPieceKind.GatePillar,
        RuinPieceKind.MinersShelter, RuinPieceKind.LeftThing, RuinPieceKind.KneelingFigure,
    ];

    // The width of ground each takes, in world units.
    private static readonly float[] s_room = [106f, 74f, 108f, 82f, 112f, 50f, 54f];

    public void Draw(SheetSurface surface)
    {
        ChunkWorld2D world = new(new UnderworldWorldGenerator(1337UL), tileSize: TileSize);
        using ChunkTerrainRenderer terrain = new(surface.Device, surface.Art);
        HeroFigures heroes = new(surface);

        this.Pieces(surface, world, terrain, heroes, black: false);
        this.Pieces(surface, world, terrain, heroes, black: true);
        this.Regions(surface, world, terrain, heroes);
        Ascent(surface, world, terrain, heroes);
        CodexPages(surface);
        surface.Geometry.MinLineThickness = 0f;
    }

    private void Pieces(SheetSurface surface, ChunkWorld2D world, ChunkTerrainRenderer terrain, HeroFigures heroes, bool black)
    {
        heroes.BeginPage();
        RectangleF view = Room(world, BiomeKind.GlowcapForest, surface.Width / Zoom, surface.Height / Zoom);
        if (black)
        {
            surface.Clear(new ColorRgba(0x8C, 0x90, 0x9A));
        }
        else
        {
            UndergroundSheet.Render(terrain, world, in view);
        }

        List<PointLight> lights = [];
        surface.Geometry.Begin(Projection(in view), black ? s_silhouette : null);
        for (int look = 0; look < RuinPiecePainter.Looks; look++)
        {
            float x = view.X + 4f;
            float foot = view.Y + (look == 0 ? 160f : 338f);
            for (int i = 0; i < s_all.Length; i++)
            {
                heroes.Draw(heroes.Look(0, 0, 0), new Vector2(x + 8f, foot - 4f), Direction8.South, default);
                Vector2 at = new(x + 14f + (s_room[i] * 0.5f), foot);
                Stamp(surface, s_all[i], look, BiomeKind.GlowcapForest, at, lights);
                lights.Add(new PointLight(new Vector2(x + 8f, foot - 18f), 130f, s_lantern, 0.6f));
                x += 12f + s_room[i];
            }
        }

        surface.Geometry.End();
        if (!black)
        {
            Darken(surface, in view, BiomeKind.GlowcapForest, lights, surface.Width, surface.Height);
        }

        Title(surface, black ? "RUIN PIECES IN SOLID BLACK" : "RUIN PIECES, BOTH LOOKS (GLOWCAP FOREST)");
        surface.Save(black ? "ruin_pieces_black.bmp" : "ruin_pieces.bmp");
    }

    private void Regions(SheetSurface surface, ChunkWorld2D world, ChunkTerrainRenderer terrain, HeroFigures heroes)
    {
        heroes.BeginPage();
        int width = surface.Width / 2;
        int height = surface.Height / 2;
        for (int r = 0; r < s_regions.Length; r++)
        {
            BiomeKind region = s_regions[r];
            int left = r % 2 * width;
            int top = r / 2 * height;
            surface.Device.SetViewport(left, surface.Height - top - height, (uint)width, (uint)height);
            RectangleF view = Room(world, region, width / Zoom, height / Zoom);
            UndergroundSheet.Render(terrain, world, in view);
            List<PointLight> lights = [];
            surface.Geometry.Begin(Projection(in view));
            float x = view.X + 12f;
            float foot = view.Y + 160f;
            ReadOnlySpan<int> three = [0, 1, 2];
            foreach (int i in three)
            {
                heroes.Draw(heroes.Look(0, 0, 0), new Vector2(x + 8f, foot - 4f), Direction8.South, default);
                Stamp(surface, s_all[i], 0, region, new Vector2(x + 10f + (s_room[i] * 0.5f), foot), lights);
                lights.Add(new PointLight(new Vector2(x + 8f, foot - 18f), 130f, s_lantern, 0.6f));
                x += 8f + s_room[i];
            }

            surface.Geometry.End();
            Darken(surface, in view, region, lights, width, height);
        }

        surface.Device.SetViewport(0, 0, (uint)surface.Width, (uint)surface.Height);
        surface.Sprites.Begin(DepthSortMode.Immediate, transformMatrix: surface.Screen);
        for (int r = 0; r < s_regions.Length; r++)
        {
            surface.Label(
                s_regions[r].ToString().ToUpperInvariant(),
                new Vector2((r % 2 * width) + 8f, (r / 2 * height) + 6f), SheetColours.White, 0.8f);
        }

        surface.Sprites.End();
        surface.Save("ruin_regions.bmp");
    }

    // The way up as the game draws it: its art, its beam and its light, on the ground of every region.
    private static void Ascent(SheetSurface surface, ChunkWorld2D world, ChunkTerrainRenderer terrain, HeroFigures heroes)
    {
        if (!surface.Art.TryGetStructure((byte)StructureKind.DeepAscent, out CompiledStructureArt? art))
        {
            return;
        }

        heroes.BeginPage();
        int width = surface.Width / s_regions.Length;
        int height = surface.Height / 2;
        for (int r = 0; r < s_regions.Length; r++)
        {
            surface.Device.SetViewport(r * width, surface.Height - height, (uint)width, (uint)height);
            RectangleF view = Room(world, s_regions[r], width / Zoom, height / Zoom);
            UndergroundSheet.Render(terrain, world, in view);
            List<PointLight> lights = [];
            (int tx, int ty) = ((int)((view.X + (view.Width * 0.6f)) / TileSize), (int)((view.Y + (view.Height * 0.6f)) / TileSize));
            Vector2 corner = new(tx * TileSize, ty * TileSize);
            surface.Geometry.Begin(Projection(in view));
            ShapeListPainter.Draw(surface.Geometry, art.Shapes, corner, 1f, 1f);
            ViewBounds bounds = new(view.X, view.Y, view.Right, view.Bottom);
            DeepWayLights.Draw(surface.Geometry, lights, [], [(tx, ty)], TileSize, in bounds, 0f, reduceMotion: true, collectLights: true);
            Vector2 foot = corner + new Vector2(-30f, 28f);
            heroes.Draw(heroes.Look(0, 0, 0), foot, Direction8.South, default);
            lights.Add(new PointLight(foot - new Vector2(0f, 14f), 130f, s_lantern, 0.6f));
            surface.Geometry.End();
            Darken(surface, in view, s_regions[r], lights, width, height);
        }

        surface.Device.SetViewport(0, 0, (uint)surface.Width, (uint)surface.Height);
        Title(surface, "THE DEEP ASCENT");
        surface.Save("ruin_ascent.bmp");
    }

    // The codex's pictures of the ruins and of a broken wall, at the size of a page.
    private static void CodexPages(SheetSurface surface)
    {
        string[] places = ["left_home", "miners_camp", "root_temple", "broken_watchtower"];
        surface.Clear(new ColorRgba(0x0E, 0x13, 0x1F));
        surface.Geometry.Begin(surface.Screen);
        GeometryCellCanvas cells = new(surface.Geometry);
        for (int i = 0; i < places.Length; i++)
        {
            CodexPlace place = Array.Find(CodexPlaces.All, p => p.Id == places[i])!;
            RectangleF box = new(40f + (i % 2 * 420f), 60f + (i / 2 * 300f), 380f, 260f);
            CodexScenePainter.Draw(surface.Geometry, surface.Art, place.Scene, in box, dim: false, cells);
        }

        surface.Geometry.End();
        Title(surface, "THE CODEX: A HOME, A CAMP, A TEMPLE, A BROKEN TOWER");
        surface.Save("ruin_codex.bmp");
    }

    private static void Title(SheetSurface surface, string title)
    {
        surface.Geometry.MinLineThickness = HeroFigures.ArtPixel;
        surface.Sprites.Begin(DepthSortMode.Immediate, transformMatrix: surface.Screen);
        surface.Label(title, new Vector2(16f, 10f), SheetColours.Gold, 1.0f);
        surface.Sprites.End();
    }

    // The picture of a piece with its foot on the ground at a point, and the light it gives.
    private static void Stamp(SheetSurface surface, RuinPieceKind kind, int look, BiomeKind region, Vector2 foot, List<PointLight> lights)
    {
        RuinPicture picture = RuinPiecePainter.Compose(kind, look);
        RuinPalette palette = RuinPalette.Of(region);
        GeometryCellCanvas canvas = new(surface.Geometry)
        {
            CellSize = Cell,
            Origin = foot - (new Vector2(picture.AnchorX, picture.Foot) * Cell),
        };
        foreach (ref readonly RuinRun run in picture.Runs)
        {
            canvas.Fill(run.X, run.Y, run.Width, run.Height, palette[run.Ink]);
        }

        if (kind == RuinPieceKind.EmberBowl)
        {
            lights.Add(new PointLight(foot - new Vector2(0f, 14f), 80f, s_ember, 0.5f));
        }
        else if (kind == RuinPieceKind.GatePillar)
        {
            lights.Add(new PointLight(foot - new Vector2(0f, 38f), 45f, s_ember, 0.35f));
        }
    }

    // The composite of the game's light map: the ambient of the region and every light, over what was drawn.
    private static void Darken(
        SheetSurface surface, in RectangleF view, BiomeKind region, List<PointLight> lights, int width, int height)
    {
        Vector3 air = DeepLooks.Of(region).Air;
        surface.Geometry.Begin(Matrix4x4.CreateOrthographicOffCenter(0f, width, height, 0f, -1f, 1f), s_doubled);
        for (int y = 0; y < height; y += LightStep)
        {
            for (int x = 0; x < width; x += LightStep)
            {
                Vector2 at = new(view.X + ((x + 1.5f) / Zoom), view.Y + ((y + 1.5f) / Zoom));
                Vector3 light = air;
                foreach (PointLight lamp in lights)
                {
                    float distance = Vector2.Distance(at, lamp.Position) / lamp.Radius;
                    if (distance < 1f)
                    {
                        float share = 2f * 0.7f * lamp.Intensity * WorldLightingPass.LampFalloff(distance);
                        light += new Vector3(lamp.Color.R, lamp.Color.G, lamp.Color.B) * (share / 255f);
                    }
                }

                light = Vector3.Clamp(light * 0.5f, Vector3.Zero, Vector3.One);
                surface.Geometry.FillRectangle(
                    new RectangleF(x, y, LightStep, LightStep),
                    new ColorRgba((byte)(light.X * 255f), (byte)(light.Y * 255f), (byte)(light.Z * 255f)));
            }
        }

        surface.Geometry.End();
    }

    private static Matrix4x4 Projection(in RectangleF view) =>
        Matrix4x4.CreateOrthographicOffCenter(view.X, view.X + view.Width, view.Y + view.Height, view.Y, -1f, 1f);

    // The first stretch of a region's dry ground that fills a view, or the driest one found.
    private static RectangleF Room(ChunkWorld2D world, BiomeKind region, float width, float height)
    {
        int columns = (int)(width / TileSize) + 1;
        int rows = (int)(height / TileSize) + 1;
        (int X, int Y) best = default;
        int most = -1;
        for (int ring = 0; ring < 60 && most < columns * rows; ring++)
        {
            for (int ty = -ring; ty <= ring && most < columns * rows; ty++)
            {
                for (int tx = -ring; tx <= ring; tx++)
                {
                    if (Math.Max(Math.Abs(tx), Math.Abs(ty)) != ring)
                    {
                        continue;
                    }

                    int dry = Dry(world, region, tx * 24, ty * 24, columns, rows);
                    if (dry > most)
                    {
                        (best, most) = ((tx * 24, ty * 24), dry);
                    }

                    if (most == columns * rows)
                    {
                        break;
                    }
                }
            }
        }

        return new RectangleF(best.X * TileSize, best.Y * TileSize, width, height);
    }

    private static int Dry(ChunkWorld2D world, BiomeKind region, int x, int y, int columns, int rows)
    {
        int dry = 0;
        for (int row = 0; row < rows; row++)
        {
            for (int column = 0; column < columns; column++)
            {
                ChunkTile at = ChunkTile.Of(x + column, y + row);
                MapTile tile = world.Chunks.GetOrCreate(at.ChunkX, at.ChunkY).GetTile(at.LocalX, at.LocalY);
                if (tile.Biome != region || !tile.IsDryGround)
                {
                    return dry;
                }

                dry++;
            }
        }

        return dry;
    }
}
