// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.App.Rendering.World.Props;
using Carbon.App.Rendering.World.Terrain;
using Carbon.App.VectorArt.Rendering;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Maps.Caverns;
using Carbon.Maps.Caverns.Hidden;
using Carbon.Maps.Caverns.Kinds;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;

namespace Carbon.ScreenshotTool.Sheets;

/// <summary>
/// A side chamber of each kind of mine (ADR-228 D11) as the world draws it before any light (<c>cracked_wall.bmp</c> from
/// <c>--showcase</c>): above with its cracked wall standing, below with the wall brought down.
/// </summary>
internal sealed class CrackedWallSheet : IShowcaseSheet
{
    private const float TileSize = 32f;
    private const int RowHeight = 350;
    private const int SearchCells = 40;

    public void Draw(SheetSurface surface)
    {
        using ChunkTerrainRenderer terrain = new(surface.Device, surface.Art);
        MineKind[] kinds = Enum.GetValues<MineKind>();
        surface.Clear(new Vector4(0f, 0f, 0f, 1f));
        int width = surface.Width / kinds.Length;
        for (int i = 0; i < kinds.Length; i++)
        {
            this.DrawKind(surface, terrain, kinds[i], i * width, 0, width, opened: false);
            this.DrawKind(surface, terrain, kinds[i], i * width, RowHeight, width, opened: true);
        }

        surface.Device.SetViewport(0, 0, (uint)surface.Width, (uint)surface.Height);
        SpriteBatch sprites = surface.Sprites;
        sprites.Begin(DepthSortMode.Immediate, transformMatrix: surface.Screen);
        for (int i = 0; i < kinds.Length; i++)
        {
            surface.Label($"{kinds[i]} MINE, CLOSED".ToUpperInvariant(), new Vector2((i * width) + 6f, 3f), SheetColours.Gold, 0.65f);
            surface.Label($"{kinds[i]} MINE, OPENED".ToUpperInvariant(), new Vector2((i * width) + 6f, RowHeight + 3f), SheetColours.Gold, 0.65f);
        }

        sprites.End();
        surface.Save("cracked_wall.bmp");
    }

    private void DrawKind(
        SheetSurface surface, ChunkTerrainRenderer terrain, MineKind kind, int left, int top, int width, bool opened)
    {
        ChunkWorld2D world = new(new CavernWorldGenerator(1337UL, 0.0008f, TileSize), tileSize: TileSize);
        HiddenChamberSite chamber = ChamberOf(world, kind);
        Vector2 size = new(width - 4, RowHeight - 4);
        Vector2 centre = new Vector2(
            (chamber.Floor.Min(t => t.TileX) + chamber.Floor.Max(t => t.TileX) + 1) * 0.5f,
            (Math.Min(chamber.Floor.Min(t => t.TileY), chamber.Wall.Min(t => t.TileY)) +
                Math.Max(chamber.Floor.Max(t => t.TileY), chamber.Wall.Max(t => t.TileY)) + 1) * 0.5f) * TileSize;
        RectangleF view = new(centre.X - (size.X * 0.5f), centre.Y - (size.Y * 0.5f), size.X, size.Y);
        if (opened)
        {
            foreach ((int x, int y) in chamber.Wall)
            {
                _ = world.Chunks.GetOrCreate(Chunk2D.ToChunkCoord(x), Chunk2D.ToChunkCoord(y));
                _ = world.PropEdits.Strikes.TryDamagePropAt(x, y, 100_000f, toolHarvestTier: 3, respawnAtTick: 0UL, out _);
            }
        }

        surface.Device.SetViewport(left + 2, surface.Height - top - RowHeight + 2, (uint)size.X, (uint)size.Y);
        UndergroundSheet.Render(terrain, world, in view);

        GeometryBatch geom = surface.Geometry;
        geom.MinLineThickness = HeroFigures.ArtPixel;
        geom.Begin(Matrix4x4.CreateOrthographicOffCenter(view.X, view.X + view.Width, view.Y + view.Height, view.Y, -1f, 1f));
        List<MapProp> props = [];
        foreach (Chunk2D chunk in world.Chunks.Active)
        {
            props.AddRange(chunk.Props);
        }

        foreach (MapProp prop in props.OrderBy(p => p.WorldPositionY))
        {
            if (!view.Contains(prop.WorldPosition) || HiddenChambers.HidesPoint(world, prop.WorldPosition))
            {
                continue;
            }

            MapProp drawn = prop;
            if (drawn.Type == MapPropKind.CrackedWall)
            {
                if (drawn.Destructibility.IsDestroyed)
                {
                    CrackedWallPainter.DrawRemnant(geom, in drawn, surface.Art, kind);
                }
                else
                {
                    CrackedWallPainter.Draw(geom, in drawn, surface.Art, kind, time: 1.3f, still: false);
                }
            }
            else if (drawn.Destructibility.IsDestroyed)
            {
                continue;
            }
            else if (drawn.Type == MapPropKind.GreatRock)
            {
                GreatRockPainter.Draw(geom, in drawn, surface.Art, kind);
            }
            else
            {
                VectorPropRenderer.DrawGround(geom, in drawn, surface.Art);
            }
        }

        // The hero stands before the wall, to give it its size.
        HeroFigures figures = new(surface);
        (int wallX, int wallY) = chamber.Wall[0];
        figures.Draw(figures.Look(0, 0, 1), Before(world, wallX, wallY), Direction8.North, default);
        geom.End();
        geom.MinLineThickness = 0f;
    }

    // The open tile beside the mouth that is not of the chamber.
    private static Vector2 Before(ChunkWorld2D world, int x, int y)
    {
        foreach ((int dx, int dy) in new[] { (0, 1), (-1, 0), (1, 0), (0, -1) })
        {
            if (!world.Generator.SampleTile(x + dx, y + dy).IsSolid && !HiddenChambers.Hides(world, x + dx, y + dy))
            {
                return new Vector2(x + (dx * 1.5f) + 0.5f, y + (dy * 1.5f) + 0.8f) * TileSize;
            }
        }

        return new Vector2(x + 0.5f, y + 1.8f) * TileSize;
    }

    // The first chamber of a mine of this kind, by cells from the origin outwards.
    private static HiddenChamberSite ChamberOf(ChunkWorld2D world, MineKind kind)
    {
        ICavernPocketSites sites = (ICavernPocketSites)world.Generator;
        for (int cellY = -SearchCells; cellY < SearchCells; cellY++)
        {
            for (int cellX = -SearchCells; cellX < SearchCells; cellX++)
            {
                CaveEntranceSite site = world.Generator.Caves!.GetCell(cellX, cellY);
                if (site.Exists && MineCatalog.Shipped.KindOf(site.SurfaceBiome) == kind &&
                    sites.HiddenChamberOf(cellX, cellY) is { } chamber)
                {
                    return chamber;
                }
            }
        }

        throw new InvalidOperationException($"No hidden chamber in a {kind} mine near the origin.");
    }
}
