// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Numerics;
using Carbon.App.Rendering.World.Actors.Badges;
using Carbon.App.Rendering.World.Actors.Poses;
using Carbon.App.Rendering.World.Terrain;
using Carbon.App.VectorArt.Animation.Poses;
using Carbon.App.VectorArt.Compiled.Rigs;
using Carbon.App.VectorArt.Rendering;
using Carbon.Contracts.Entities.Presence;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;

namespace Carbon.ScreenshotTool.Sheets;

/// <summary>
/// One page for each species of the underworld (<c>underworld_&lt;name&gt;.bmp</c>): its walk, blow and death on the
/// ground of its own region beside the hero, and for one that hides, how it lies and comes out. The tortoise has a page
/// more, in a lake of lava. Before any light.
/// </summary>
internal sealed class UnderworldBeastsSheet : IShowcaseSheet
{
    private const float TileSize = 32f;
    private const float Zoom = 2.4f;
    private const float RowHeight = 170f;
    private const float FirstRowY = 40f;
    private const int Columns = 8;
    private const float HeroColumn = 130f;

    private static readonly (ushort Archetype, string Name, BiomeKind Region)[] s_beasts =
    [
        (146, "glowcap_brute", BiomeKind.GlowcapForest),
        (147, "spore_drifter", BiomeKind.GlowcapForest),
        (148, "gloom_snapper", BiomeKind.SunlessShore),
        (149, "pale_wader", BiomeKind.SunlessShore),
        (150, "shard_stag", BiomeKind.CrystalForest),
        (151, "prism_weaver", BiomeKind.CrystalForest),
        (152, "magma_tortoise", BiomeKind.SeaOfFire),
        (153, "kiln_hound", BiomeKind.SeaOfFire),
    ];

    // Seconds since death of each column.
    private static readonly float[] s_deathAges = [0f, 0.08f, 0.11f, 0.14f, 0.17f, 0.2f, 0.23f, 0.7f];

    public void Draw(SheetSurface surface)
    {
        UnderworldWorldGenerator generator = new(1337UL, 0.0008f, TileSize);
        ChunkWorld2D below = new(generator, tileSize: TileSize);
        using ChunkTerrainRenderer terrain = new(surface.Device, surface.Art);
        HeroFigures hero = new(surface);
        Vector2 size = new(surface.Width / Zoom, surface.Height / Zoom);
        foreach ((ushort archetype, string name, BiomeKind region) in s_beasts)
        {
            if (!surface.Art.TryGetMonster(archetype, out CompiledVectorRig? rig))
            {
                continue;
            }

            surface.Clear(SheetColours.Page);
            Vector2 corner = OpenGround(generator, below, region, size);
            UndergroundSheet.Render(terrain, below, new RectangleF(corner.X, corner.Y, size.X, size.Y));
            this.DrawBeast(surface, hero, rig, name);
            if (name == "magma_tortoise")
            {
                surface.Clear(SheetColours.Page);
                Vector2 lake = Lake(generator, below, size);
                UndergroundSheet.Render(terrain, below, new RectangleF(lake.X, lake.Y, size.X, size.Y));
                DrawLurker(surface, hero, rig);
            }
        }
    }

    // The first window of the region's ground, going out from the origin, whose sampled tiles are all its floor.
    private static Vector2 OpenGround(UnderworldWorldGenerator generator, ChunkWorld2D world, BiomeKind region, Vector2 size)
    {
        int width = (int)(size.X / TileSize) + 1;
        int height = (int)(size.Y / TileSize) + 1;
        for (int ring = 0; ring < 200; ring++)
        {
            for (int side = -ring; side <= ring; side++)
            {
                foreach ((int x, int y) in new[] { (side, -ring), (side, ring), (-ring, side), (ring, side) })
                {
                    int tileX = x * width;
                    int tileY = y * height;
                    if (generator.RegionAt(tileX + (width / 2), tileY + (height / 2)) == region && IsFloor(world, region, tileX, tileY, width, height))
                    {
                        return new Vector2(tileX, tileY) * TileSize;
                    }
                }
            }
        }

        throw new InvalidOperationException($"No open ground of {region} near the origin.");
    }

    private static bool IsFloor(ChunkWorld2D world, BiomeKind region, int tileX, int tileY, int width, int height)
    {
        int open = 0;
        for (int y = tileY; y < tileY + height; y++)
        {
            for (int x = tileX; x < tileX + width; x++)
            {
                Chunk2D chunk = world.Chunks.GetOrCreate(Chunk2D.ToChunkCoord(x), Chunk2D.ToChunkCoord(y));
                MapTile tile = chunk.GetTile(x - (chunk.ChunkX * Chunk2D.Size), y - (chunk.ChunkY * Chunk2D.Size));
                open += tile.Biome == region && !tile.IsSolid ? 1 : 0;
            }
        }

        return open >= width * height * 0.8f;
    }

    // The first window of the Sea of Fire, going out from the origin, that is nearly all lava.
    private static Vector2 Lake(UnderworldWorldGenerator generator, ChunkWorld2D world, Vector2 size)
    {
        int width = (int)(size.X / TileSize) + 1;
        int height = (int)(size.Y / TileSize) + 1;
        for (int y = -600; y < 600; y += 4)
        {
            for (int x = -600; x < 600; x += 4)
            {
                if (generator.RegionAt(x + (width / 2), y + (height / 2)) != BiomeKind.SeaOfFire)
                {
                    continue;
                }

                int lava = 0;
                for (int dy = 0; dy < height; dy++)
                {
                    for (int dx = 0; dx < width; dx++)
                    {
                        MapTile tile = world.Ground.PeekTile(x + dx, y + dy);
                        lava += BiomeLand.IsLava(in tile) ? 1 : 0;
                    }
                }

                if (lava >= width * height * 0.9f)
                {
                    return new Vector2(x, y) * TileSize;
                }
            }
        }

        throw new InvalidOperationException("No lake of lava near the origin.");
    }

    // As the client draws the three moments: lying, coming up, and its blow on one who wades.
    private static void DrawLurker(SheetSurface surface, HeroFigures hero, CompiledVectorRig rig)
    {
        float middle = surface.Height * 0.62f / Zoom;
        float third = surface.Width / (3f * Zoom);
        surface.Geometry.MinLineThickness = HeroFigures.ArtPixel;
        surface.Geometry.Begin(Matrix4x4.CreateScale(Zoom, Zoom, 1f) * surface.Screen);
        VectorRigRenderer.DrawEntityRig(surface.Geometry, rig, new Vector2(third * 0.5f, middle), Direction8.West,
            "hidden", 0.68f, isNormalized: true, overlays: RigOverlay.HostileEyes);
        VectorRigRenderer.DrawEntityRig(surface.Geometry, rig, new Vector2(third * 1.5f, middle), Direction8.West,
            "emerge", 0.6f, isNormalized: true, overlays: RigOverlay.HostileEyes);
        hero.Draw(hero.Look(0, 1, 1), new Vector2((third * 2.5f) - 34f, middle), Direction8.East, default);
        VectorRigRenderer.DrawEntityRig(surface.Geometry, rig, new Vector2((third * 2.5f) + 14f, middle), Direction8.West,
            "attack_slam", 0.6f, isNormalized: true, overlays: RigOverlay.HostileEyes);
        surface.Geometry.End();
        surface.Geometry.MinLineThickness = 0f;
        surface.Sprites.Begin(DepthSortMode.Immediate, transformMatrix: surface.Screen);
        surface.Label("MAGMA TORTOISE IN A LAKE OF LAVA, BEFORE ANY LIGHT", new Vector2(16f, 12f), SheetColours.Gold, 1f);
        string[] moments = ["lying hidden", "coming up", "striking one who wades"];
        for (int i = 0; i < moments.Length; i++)
        {
            surface.Label(moments[i], new Vector2((i * surface.Width / 3f) + 16f, 40f), SheetColours.Cyan, 0.8f);
        }

        surface.Sprites.End();
        surface.Save("underworld_magma_tortoise_lake.bmp");
    }

    private void DrawBeast(SheetSurface surface, HeroFigures hero, CompiledVectorRig rig, string name)
    {
        bool hides = rig.TryGetAnimation("hidden", out _);
        string blow = rig.TryGetAnimation("attack_slam", out _) ? "attack_slam"
            : rig.TryGetAnimation("attack_cast", out _) ? "attack_cast"
            : rig.TryGetAnimation("attack_leap", out _) ? "attack_leap"
            : "attack";
        string[] rows = hides ? ["walk", blow, "death", "hidden, emerge"] : ["walk", blow, "death"];
        float cell = (surface.Width - HeroColumn) / Columns;
        MonsterDeathTimeline timeline = MonsterDeathTimeline.For(MonsterRank.Normal, false);

        surface.Geometry.MinLineThickness = HeroFigures.ArtPixel;
        surface.Geometry.Begin(Matrix4x4.CreateScale(Zoom, Zoom, 1f) * surface.Screen);
        for (int row = 0; row < rows.Length; row++)
        {
            float footY = FirstRowY + ((row + 0.78f) * RowHeight);
            hero.Draw(hero.Look(0, 1, 1), new Vector2(HeroColumn * 0.5f, footY) / Zoom, Direction8.East, default);
            for (int col = 0; col < Columns; col++)
            {
                Vector2 foot = new Vector2(HeroColumn + ((col + 0.5f) * cell), footY) / Zoom;
                float share = col / (float)(Columns - 1);
                if (row == 0 && rig.TryGetAnimation("walk", out CompiledVectorAnimation? walk))
                {
                    VectorRigRenderer.DrawEntityRig(surface.Geometry, rig, foot, Direction8.West, "walk", col * walk.Duration / Columns, isNormalized: false);
                }
                else if (row == 1)
                {
                    VectorRigRenderer.DrawEntityRig(surface.Geometry, rig, foot, Direction8.West, blow, share, isNormalized: true);
                }
                else if (row == 2)
                {
                    float age = s_deathAges[col];
                    MonsterDeathFrame frame = MonsterDeathPose.Sample(age, rig.DeathStyle, in timeline, reduceMotion: false);
                    if (frame.Opacity > 0f)
                    {
                        DyingMonsterPresenter.DrawBody(surface.Geometry, rig, surface.Art, foot, -Vector2.UnitX, Vector2.UnitX,
                            rig.WorldHeight, new FallenPose("idle", 0.3f, false), in frame,
                            RigOverlay.Fallen | (age < timeline.LandSeconds ? RigOverlay.HostileEyes : RigOverlay.Still));
                    }
                }
                else if (row == 3)
                {
                    VectorRigRenderer.DrawEntityRig(surface.Geometry, rig, foot, Direction8.West,
                        col < 2 ? "hidden" : "emerge", col < 2 ? col * 0.4f : (col - 2) / 5f, isNormalized: col >= 2);
                }
            }
        }

        surface.Geometry.End();
        surface.Geometry.MinLineThickness = 0f;
        surface.Sprites.Begin(DepthSortMode.Immediate, transformMatrix: surface.Screen);
        surface.Label(string.Create(CultureInfo.InvariantCulture, $"{name.ToUpperInvariant()} ON ITS OWN GROUND, BEFORE ANY LIGHT"), new Vector2(16f, 12f), SheetColours.Gold, 1f);
        for (int row = 0; row < rows.Length; row++)
        {
            surface.Label(rows[row], new Vector2(8f, FirstRowY + (row * RowHeight) + 4f), SheetColours.Cyan, 0.8f);
        }

        surface.Sprites.End();
        surface.Save($"underworld_{name}.bmp");
    }
}
