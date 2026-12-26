// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Rendering.World.Terrain;
using Carbon.Desktop.Rendering.World.Underground;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Caverns;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Rift;
using Carbon.Maps.Streaming;
using Carbon.Maps.Tower;

namespace Carbon.ScreenshotTool.Sheets;

/// <summary>
/// The places under the ground as they are baked, before any light (<c>underground.bmp</c> from <c>--showcase</c>): the four
/// landmarks of a cave, the crypt wall, the seals of the four rift rooms and of the tower, and the walls of an arena.
/// </summary>
internal sealed class UndergroundSheet : IShowcaseSheet
{
    private const float TileSize = 32f;
    private const float Zoom = 1.5f;
    private const int Columns = 4;
    private const int PanelHeight = 260;
    private const int LabelHeight = 18;
    private const int SearchSquares = 30;

    public void Draw(SheetSurface surface)
    {
        ChunkWorld2D caves = new(new CavernWorldGenerator(1337UL, 0.0008f, TileSize), tileSize: TileSize);
        ChunkWorld2D tower = Arenas(rift: false);
        ChunkWorld2D rift = Arenas(rift: true);
        using ChunkTerrainRenderer terrain = new(surface.Device, surface.Art);

        List<(string Title, ChunkWorld2D World, Vector2 Centre)> panels = new();
        foreach (CaveLandmark landmark in Landmarks(caves))
        {
            Vector2 centre = new((landmark.TileX + (landmark.Width * 0.5f)) * TileSize, (landmark.TileY + 1.5f) * TileSize);
            panels.Add(($"CAVE: {landmark.Kind}".ToUpperInvariant(), caves, centre));
        }

        for (int room = 0; room < RiftArenaLayout.RoomsPerZone; room++)
        {
            (int x, int y) = RiftArenaLayout.GetOrigin(0, room);
            panels.Add(($"RIFT ROOM {room + 1}", rift, new Vector2(x + 10, y + 10) * TileSize));
        }

        (int tx, int ty) = TowerArenaLayout.GetOrigin(0);
        panels.Add(("TOWER SEAL", tower, new Vector2(tx + 10, ty + 10) * TileSize));
        panels.Add(("TOWER NORTH WEST", tower, new Vector2(tx + 3, ty + 1) * TileSize));
        panels.Add(("RIFT SOUTH EAST", rift, new Vector2(17, 18) * TileSize));

        if (CryptChest(caves) is { } chest)
        {
            panels.Add(("CRYPT: WARDENS BEHIND THE CHEST", caves, chest - new Vector2(0f, 11f * TileSize)));
        }

        surface.Clear(new Vector4(0f, 0f, 0f, 1f));
        int panelWidth = surface.Width / Columns;
        for (int i = 0; i < panels.Count; i++)
        {
            int px = i % Columns * panelWidth;
            int py = i / Columns * PanelHeight;
            surface.Device.SetViewport(px + 2, surface.Height - py - PanelHeight + 2, (uint)(panelWidth - 4), PanelHeight - LabelHeight);
            Vector2 size = new Vector2(panelWidth - 4, PanelHeight - LabelHeight) / Zoom;
            Render(terrain, panels[i].World, new RectangleF(
                panels[i].Centre.X - (size.X * 0.5f), panels[i].Centre.Y - (size.Y * 0.5f), size.X, size.Y));
        }

        surface.Device.SetViewport(0, 0, (uint)surface.Width, (uint)surface.Height);
        SpriteBatch sprites = surface.Sprites;
        sprites.Begin(DepthSortMode.Immediate, transformMatrix: surface.Screen);
        for (int i = 0; i < panels.Count; i++)
        {
            Vector2 at = new((i % Columns * panelWidth) + 6f, (i / Columns * PanelHeight) + 2f);
            surface.Label(panels[i].Title, at, SheetColours.White, 0.65f);
        }

        sprites.End();
        surface.Save("underground.bmp");
    }

    internal static void Render(ChunkTerrainRenderer terrain, ChunkWorld2D world, in RectangleF view)
    {
        int x0 = Chunk2D.ToChunkCoord((int)MathF.Floor(view.X / TileSize));
        int y0 = Chunk2D.ToChunkCoord((int)MathF.Floor(view.Y / TileSize));
        int x1 = Chunk2D.ToChunkCoord((int)MathF.Floor((view.X + view.Width) / TileSize));
        int y1 = Chunk2D.ToChunkCoord((int)MathF.Floor((view.Y + view.Height) / TileSize));
        for (int cy = y0; cy <= y1; cy++)
        {
            for (int cx = x0; cx <= x1; cx++)
            {
                _ = world.Chunks.GetOrCreate(cx, cy);
            }
        }

        terrain.InvalidateAll();
        terrain.Prepare(world, in view);
        terrain.Begin(Matrix4x4.CreateOrthographicOffCenter(view.X, view.X + view.Width, view.Y + view.Height, view.Y, -1f, 1f));
        for (int cy = y0; cy <= y1; cy++)
        {
            for (int cx = x0; cx <= x1; cx++)
            {
                terrain.RenderChunk(world.Chunks.GetOrCreate(cx, cy));
            }
        }

        terrain.End();
    }

    // The first landmark of each kind east of the origin.
    private static IEnumerable<CaveLandmark> Landmarks(ChunkWorld2D caves)
    {
        WorldRock rock = new(caves);
        HashSet<CaveLandmarkKind> seen = new();
        for (int sy = 0; sy < SearchSquares && seen.Count < 4; sy++)
        {
            for (int sx = 0; sx < SearchSquares && seen.Count < 4; sx++)
            {
                if (CaveLandmarks.TryFind(sx, sy, in rock, out CaveLandmark landmark) && seen.Add(landmark.Kind))
                {
                    yield return landmark;
                }
            }
        }
    }

    // The chest of the first great hall east of the origin.
    internal static Vector2? CryptChest(ChunkWorld2D caves)
    {
        ICavernPocketSites sites = (ICavernPocketSites)caves.Generator;
        for (int cellY = 0; cellY < SearchSquares; cellY++)
        {
            for (int cellX = 0; cellX < SearchSquares; cellX++)
            {
                if (sites.TryGetPocketGrandHall(cellX, cellY, out _, out (int TileX, int TileY) chest))
                {
                    return new Vector2(chest.TileX + 0.5f, chest.TileY) * TileSize;
                }
            }
        }

        return null;
    }

    internal static ChunkWorld2D Arenas(bool rift) =>
        new(new TowerGenerator(1337UL, 0.0008f, TileSize, StructureCatalog.LoadEmbedded(), rift), tileSize: TileSize);
}
