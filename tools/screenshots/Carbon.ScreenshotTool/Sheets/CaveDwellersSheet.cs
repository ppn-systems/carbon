// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Rendering.World.Terrain;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.OpenGL.States;
using Carbon.Maps.Generators;
using Carbon.Maps.Rift;
using Carbon.Maps.Streaming;
using Carbon.Maps.Tower;
using Silk.NET.OpenGL;

namespace Carbon.ScreenshotTool.Sheets;

/// <summary>
/// Every dweller of the cavern on each floor under the ground, before any light, and in solid black so that the shape
/// alone is judged (<c>underground_dwellers.bmp</c>).
/// </summary>
internal sealed class CaveDwellersSheet : IShowcaseSheet
{
    private const float TileSize = 32f;
    private const int RowHeight = 150;
    private const int LabelHeight = 30;
    private const float RigHeight = 70f;

    private static readonly (ushort Archetype, string Name)[] s_dwellers =
    [
        (101, "wild_slime"),
        (109, "slime_king"),
        (102, "rock_golem"),
        (104, "ash_wraith"),
        (105, "skeleton_archer"),
        (107, "crimson_demon"),
        (121, "dune_scorpion"),
        (124, "cinder_salamander"),
        (141, "blood_bat"),
        (142, "crypt_spider"),
        (143, "bone_stalker"),
        (144, "abyss_gazer"),
        (145, "crypt_warden"),
    ];

    // Draws black where the rig is and leaves the rest as it was.
    private static readonly BlendState s_black = new(
        BlendingFactor.Zero, BlendingFactor.OneMinusSrcAlpha, BlendingFactor.Zero, BlendingFactor.One);

    public void Draw(SheetSurface surface)
    {
        ChunkWorld2D caves = new(new CavernWorldGenerator(1337UL, 0.0008f, TileSize), tileSize: TileSize);
        using ChunkTerrainRenderer terrain = new(surface.Device, surface.Art);
        (int rx, int ry) = RiftArenaLayout.GetOrigin(0, 1);
        (int tx, int ty) = TowerArenaLayout.GetOrigin(0);
        Vector2 cave = UndergroundSheet.CryptChest(caves) ?? Vector2.Zero;
        (string Title, ChunkWorld2D World, Vector2 Centre)[] floors =
        [
            ("CRYPT", caves, cave),
            ("RIFT", UndergroundSheet.Arenas(rift: true), new Vector2(rx + 10, ry + 4) * TileSize),
            ("TOWER", UndergroundSheet.Arenas(rift: false), new Vector2(tx + 10, ty + 4) * TileSize),
        ];

        surface.Clear(new Vector4(0.55f, 0.55f, 0.6f, 1f));
        for (int row = 0; row < floors.Length; row++)
        {
            surface.Device.SetViewport(0, surface.Height - ((row + 1) * RowHeight) - LabelHeight, (uint)surface.Width, RowHeight);
            Vector2 size = new(surface.Width, RowHeight);
            UndergroundSheet.Render(terrain, floors[row].World, new RectangleF(
                floors[row].Centre.X - (size.X * 0.5f), floors[row].Centre.Y - (size.Y * 0.5f), size.X, size.Y));
        }

        surface.Device.SetViewport(0, 0, (uint)surface.Width, (uint)surface.Height);
        float column = (float)surface.Width / s_dwellers.Length;
        for (int row = 0; row <= floors.Length; row++)
        {
            surface.Geometry.Begin(surface.Screen, row == floors.Length ? s_black : BlendState.NonPremultiplied);
            for (int i = 0; i < s_dwellers.Length; i++)
            {
                if (surface.Art.TryGetMonster(s_dwellers[i].Archetype, out CompiledVectorRig? rig))
                {
                    Vector2 foot = new((i + 0.5f) * column, LabelHeight + (row * RowHeight) + (RowHeight * 0.82f));
                    VectorRigRenderer.DrawEntityRig(
                        surface.Geometry, rig, foot, Direction8.South, "idle", 0.25f, isNormalized: false, targetHeightOverride: RigHeight);
                }
            }

            surface.Geometry.End();
        }

        surface.Sprites.Begin(DepthSortMode.Immediate, transformMatrix: surface.Screen);
        for (int i = 0; i < s_dwellers.Length; i++)
        {
            surface.Label(s_dwellers[i].Name, new Vector2((i * column) + 2f, 6f), SheetColours.White, 0.5f);
        }

        for (int row = 0; row < floors.Length; row++)
        {
            surface.Label(floors[row].Title, new Vector2(6f, LabelHeight + (row * RowHeight) + 2f), SheetColours.White, 0.6f);
        }

        surface.Sprites.End();
        surface.Save("underground_dwellers.bmp");
    }
}
