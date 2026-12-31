// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Abstractions.Configuration.Launch;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Hud.Common.Labels;
using Carbon.Desktop.Hud.Elements.Bars;
using Carbon.Desktop.Hud.Elements.Trackers;
using Carbon.Desktop.Hud.Minimap;
using Carbon.Desktop.Hud.Minimap.Land;
using Carbon.Desktop.Networking.Session;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Caverns;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Streaming;
using Carbon.Progression.Actors;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Minimap marker placement, the per-chunk terrain cache and its invalidation, and the HUD column layout.</summary>
public sealed class MinimapTests
{
    private const ulong Seed = 1337UL;
    private const float TileSize = 32f;
    private static readonly RectangleF s_map = new(1000f, 100f, 180f, 180f);

    /// <summary>The roles the shipped NPC archetypes have (what MultiplayerSession reports).</summary>
    private static readonly CatalogNpcLookup s_npcs = new();

    [Fact]
    public void Project_ViewCentreAndEdge_LandOnMapCentreAndEdge()
    {
        MinimapView view = new(100.5f, -40.5f, 30f, s_map);

        view.Project(100.5f, -40.5f).Should().Be(s_map.Center, "the player's tile is the map centre");
        view.Project(130.5f, -40.5f).X.Should().BeApproximately(s_map.Right, 1e-3f, "radius tiles east is the right edge");
        view.Project(100.5f, -70.5f).Y.Should().BeApproximately(s_map.Y, 1e-3f, "north is up");
    }

    [Fact]
    public void Collect_ActorsInView_ArePlacedAtTheirTileAndClassified()
    {
        Vector2 player = new(100.5f * TileSize, 200.5f * TileSize);
        MinimapView view = MinimapView.Create(player, TileSize, 1, s_map);
        List<RemoteEntityView> remotes =
        [
            Actor(1, EntityKind.Monster, player + new Vector2(5f * TileSize, 0f)),
            Actor(2, EntityKind.Player, player + new Vector2(0f, -8f * TileSize)),
            Actor(3, EntityKind.Npc, player + new Vector2(-3f * TileSize, 2f * TileSize), WorldActorCatalog.MasterBlacksmith),
            Actor(4, EntityKind.Npc, player + new Vector2(-6f * TileSize, 0f), WorldActorCatalog.VillageMerchant),
            Actor(5, EntityKind.Npc, player + new Vector2(2f * TileSize, 2f * TileSize), WorldActorCatalog.VillageGuard),
            Actor(6, EntityKind.LootDrop, player + new Vector2(1f * TileSize, 0f)),
            Actor(7, EntityKind.Monster, player + new Vector2(500f * TileSize, 0f)),
        ];
        Span<MinimapIcon> icons = stackalloc MinimapIcon[16];

        int count = MinimapIconCollector.Collect(null, remotes, s_npcs, lockedTargetNetworkId: 1, in view, TileSize, icons);

        count.Should().Be(5, "loot and the far monster are not on the map");
        float ppt = view.PixelsPerTile;
        icons[0].Should().Be(new MinimapIcon(MinimapIconKind.Monster, s_map.Center + new Vector2(5f * ppt, 0f), IsLockedTarget: true));
        icons[1].Should().Be(new MinimapIcon(MinimapIconKind.Player, s_map.Center + new Vector2(0f, -8f * ppt)));
        icons[2].Kind.Should().Be(MinimapIconKind.Blacksmith);
        icons[2].Position.Should().Be(s_map.Center + new Vector2(-3f * ppt, 2f * ppt));
        icons[3].Kind.Should().Be(MinimapIconKind.Trader);
        icons[4].Kind.Should().Be(MinimapIconKind.Npc);
    }

    [Fact]
    public async Task Collect_NpcRolesFromTheSession_MarkTradersAndBlacksmiths()
    {
        // The minimap reads NPC roles through the session (INpcCapabilityLookup), like the trade and forge prompts.
        MultiplayerSession session = new(new ServerOptions(), new PathOptions());
        try
        {
            Vector2 player = new(0.5f * TileSize, 0.5f * TileSize);
            MinimapView view = MinimapView.Create(player, TileSize, 1, s_map);
            List<RemoteEntityView> remotes =
            [
                Actor(1, EntityKind.Npc, player + new Vector2(TileSize, 0f), WorldActorCatalog.MasterBlacksmith),
                Actor(2, EntityKind.Npc, player + new Vector2(-TileSize, 0f), WorldActorCatalog.GeneralTrader),
                Actor(3, EntityKind.Npc, player + new Vector2(0f, TileSize), WorldActorCatalog.ShrineKeeper),
            ];
            MinimapIcon[] icons = new MinimapIcon[4];

            MinimapIconCollector.Collect(null, remotes, session, 0, in view, TileSize, icons).Should().Be(3);

            icons[0].Kind.Should().Be(MinimapIconKind.Blacksmith);
            icons[1].Kind.Should().Be(MinimapIconKind.Trader);
            icons[2].Kind.Should().Be(MinimapIconKind.Npc);
            session.Sky.IsNight.Should().BeNull("offline there is no server clock, so the HUD clock hides");
        }
        finally
        {
            await session.DisposeAsync().ConfigureAwait(true);
        }
    }

    [Fact]
    public void Prepare_OneChunk_UploadsItsBakedGroundAsAPictureWithNoFog()
    {
        ProceduralWorldGenerator generator = new(Seed);
        ChunkWorld2D world = new(generator);
        world.UpdateAroundPosition(Vector2.Zero, chunkRadius: 2, evictionRadius: 4);
        RecordingSink sink = new();

        new MinimapTerrainCache().Prepare(world, null, (0, 0, 0, 0), sink, 1).Should().Be(1);

        world.Chunks.TryGet(0, 0, out Chunk2D? chunk).Should().BeTrue();
        byte[] ground = new byte[ChunkPicture.PixelByteCount];
        byte[] biomes = new byte[Chunk2D.Size * Chunk2D.Size];
        ChunkBaker.Bake(chunk!, world, null, ground, biomes);
        byte[] expected = new byte[ChunkPicture.PixelByteCount];
        ChunkPicture.Compose(new ChunkGround(ground, biomes, 0, 0, ExploredNeighbours.All), expected);
        sink.Last.Should().Equal(expected);
    }

    [Fact]
    public void Collect_ActorJustOutsideTheMapEdge_IsNotClampedOntoTheMap()
    {
        Vector2 player = new(0.5f * TileSize, 0.5f * TileSize);
        MinimapView view = MinimapView.Create(player, TileSize, 0, s_map);
        List<RemoteEntityView> remotes = [Actor(1, EntityKind.Monster, player + new Vector2((view.RadiusTiles + 1f) * TileSize, 0f))];
        Span<MinimapIcon> icons = stackalloc MinimapIcon[4];

        MinimapIconCollector.Collect(null, remotes, s_npcs, 0, in view, TileSize, icons).Should().Be(0, "only what fits the map is drawn, never pinned to the edge");
    }

    [Fact]
    public void Collect_StreamedVillage_GetsOneMarkerAtItsCentre()
    {
        ProceduralWorldGenerator generator = new(Seed);
        ChunkWorld2D world = new(generator);
        PointOfInterest village = FindVillage(generator);
        Vector2 nearby = new((village.TileX + 6.5f) * TileSize, (village.TileY + 4.5f) * TileSize);
        world.UpdateAroundPosition(nearby, chunkRadius: 3, evictionRadius: 400);
        MinimapView view = MinimapView.Create(nearby, TileSize, 1, s_map);
        Span<MinimapIcon> icons = stackalloc MinimapIcon[32];

        int count = MinimapIconCollector.Collect(world, [], s_npcs, 0, in view, TileSize, icons);

        icons[..count].ToArray().Should().ContainSingle(i => i.Kind == MinimapIconKind.Village, "a village overlapping several chunks is still one marker")
            .Which.Position.Should().Be(view.Project(village.TileX + 0.5f, village.TileY + 0.5f));
    }

    [Fact]
    public void Prepare_VisibleChunks_BakesEachOnceAndOnlyDirtyOnesAgain()
    {
        ChunkWorld2D world = StreamedWorld(out (int X, int Y) centre);
        RecordingSink sink = new();
        MinimapTerrainCache cache = new();
        (int, int, int, int) range = (centre.X - 1, centre.Y - 1, centre.X + 1, centre.Y + 1);

        cache.Prepare(world, null, range, sink, maxBakes: 100).Should().Be(9);
        cache.Prepare(world, null, range, sink, maxBakes: 100).Should().Be(0, "nothing changed, so nothing is re-baked");

        cache.Invalidate(centre.X, centre.Y);
        cache.Invalidate(centre.X + 50, centre.Y); // not cached: nothing to re-bake
        cache.IsDirty(centre.X, centre.Y).Should().BeTrue();
        cache.TryGetSlot(centre.X, centre.Y, out _, out _).Should().BeTrue("the stale pixels stay on screen until the re-bake");
        sink.Uploads.Clear();

        cache.Prepare(world, null, range, sink, maxBakes: 100).Should().Be(1, "only the dirty chunk is re-baked");
        sink.Uploads.Should().Equal([(centre.X & 7, centre.Y & 7)]);
        cache.IsDirty(centre.X, centre.Y).Should().BeFalse();
    }

    [Fact]
    public void Prepare_BakeBudgetAndUnstreamedChunks_AreRespected()
    {
        ChunkWorld2D world = StreamedWorld(out (int X, int Y) centre);
        RecordingSink sink = new();
        MinimapTerrainCache cache = new();

        cache.Prepare(world, null, (centre.X - 1, centre.Y - 1, centre.X + 1, centre.Y + 1), sink, maxBakes: 2).Should().Be(2, "a frame bakes at most its budget");
        cache.Prepare(world, null, (centre.X + 40, centre.Y, centre.X + 41, centre.Y), sink, maxBakes: 100)
            .Should().Be(0, "chunks the client has not streamed are never generated for the minimap");
        cache.TryGetSlot(centre.X + 40, centre.Y, out _, out _).Should().BeFalse();
    }

    [Fact]
    public void Prepare_SlotReusedByAnotherChunk_BakesTheNewChunk()
    {
        ChunkWorld2D world = StreamedWorld(out (int X, int Y) centre, radius: 5);
        RecordingSink sink = new();
        MinimapTerrainCache cache = new();
        (int, int, int, int) first = (centre.X - 4, centre.Y, centre.X - 4, centre.Y);
        (int, int, int, int) wrapped = (centre.X + 4, centre.Y, centre.X + 4, centre.Y); // 8 chunks east: same ring slot

        cache.Prepare(world, null, first, sink, 10).Should().Be(1);
        cache.Prepare(world, null, wrapped, sink, 10).Should().Be(1, "the slot now belongs to another chunk");
        cache.TryGetSlot(centre.X - 4, centre.Y, out _, out _).Should().BeFalse("the evicted chunk is no longer drawn from the slot");
    }

    [Fact]
    public void Prepare_BakedPixels_InlandTilesUseThePaletteWithLedgesAcrossChunkEdges()
    {
        ChunkWorld2D world = StreamedWorld(out (int X, int Y) centre);
        world.Chunks.TryGet(centre.X, centre.Y, out Chunk2D? chunk).Should().BeTrue();
        byte[] baked = new byte[Chunk2D.Size * Chunk2D.Size * 4];
        ChunkBaker.Bake(chunk!, world, null, baked);

        int checkedTiles = 0;
        for (int ly = 0; ly < Chunk2D.Size; ly++)
        {
            for (int lx = 0; lx < Chunk2D.Size; lx++)
            {
                int wx = (centre.X * Chunk2D.Size) + lx;
                int wy = (centre.Y * Chunk2D.Size) + ly;
                if (!IsPlainTile(world, chunk!, wx, wy, lx, ly))
                {
                    continue;
                }

                MapTile tile = chunk!.GetTile(lx, ly);
                LedgeHeights heights = new(
                    world.Ground.PeekTile(wx, wy - 1).HeightLevel,
                    world.Ground.PeekTile(wx, wy - 2).HeightLevel,
                    world.Ground.PeekTile(wx - 1, wy).HeightLevel,
                    world.Ground.PeekTile(wx - 2, wy).HeightLevel,
                    world.Ground.PeekTile(wx, wy + 1).HeightLevel,
                    world.Ground.PeekTile(wx + 1, wy).HeightLevel);
                ColorRgba expected = LedgeShading.Shade(MinimapPalette.GetTileColor(in tile, null), tile.HeightLevel, in heights, IsWater(tile), wx, wy);
                Pixel(baked, lx, ly).Should().Be(expected, $"tile ({lx},{ly})");
                checkedTiles++;
            }
        }

        checkedTiles.Should().BeGreaterThan(200, "most of a chunk is plain terrain");
    }

    [Fact]
    public void BakeChunk_ShoreAndBuildings_AreDrawnOverTheTerrain()
    {
        ProceduralWorldGenerator generator = new(Seed);
        ChunkWorld2D world = new(generator);
        PointOfInterest village = FindVillage(generator);
        world.UpdateAroundPosition(new Vector2(village.TileX * TileSize, village.TileY * TileSize), chunkRadius: 3, evictionRadius: 400);

        // A 5 x 5 stone room (walls round a floor) inside the village's chunk (so no tile sits on a chunk edge).
        int roomX = (Chunk2D.ToChunkCoord(village.TileX) * Chunk2D.Size) + 12;
        int roomY = (Chunk2D.ToChunkCoord(village.TileY) * Chunk2D.Size) + 12;
        for (int dy = 0; dy < 5; dy++)
        {
            for (int dx = 0; dx < 5; dx++)
            {
                bool edge = dx is 0 or 4 || dy is 0 or 4;
                world.Buildings.ForcePlaceStructure(roomX + dx, roomY + dy, edge ? StructureKind.StoneWall : StructureKind.StoneFloor);
            }
        }

        byte[] pixels = new byte[Chunk2D.Size * Chunk2D.Size * 4];
        int shore = 0;
        int buildings = 0;
        for (int cy = Chunk2D.ToChunkCoord(village.TileY) - 2; cy <= Chunk2D.ToChunkCoord(village.TileY) + 2; cy++)
        {
            for (int cx = Chunk2D.ToChunkCoord(village.TileX) - 2; cx <= Chunk2D.ToChunkCoord(village.TileX) + 2; cx++)
            {
                world.Chunks.TryGet(cx, cy, out Chunk2D? chunk).Should().BeTrue();
                ChunkBaker.Bake(chunk!, world, null, pixels);
                for (int ly = 1; ly < Chunk2D.Size - 1; ly++)
                {
                    for (int lx = 1; lx < Chunk2D.Size - 1; lx++)
                    {
                        int wx = (cx * Chunk2D.Size) + lx;
                        int wy = (cy * Chunk2D.Size) + ly;
                        ColorRgba pixel = Pixel(pixels, lx, ly);
                        if (world.Buildings.TryGetStructure(wx, wy, out StructureTile structure) && structure.IsOccupied && !structure.IsDestroyed)
                        {
                            pixel.Should().BeOneOf([MinimapPalette.Roof, MinimapPalette.Wall, MinimapPalette.Paving], $"building tile ({wx},{wy})");

                            buildings++;
                            continue;
                        }

                        MapTile tile = chunk!.GetTile(lx, ly);
                        if (!IsWater(tile) && (IsWater(chunk.GetTile(lx + 1, ly)) || IsWater(chunk.GetTile(lx - 1, ly)) ||
                            IsWater(chunk.GetTile(lx, ly + 1)) || IsWater(chunk.GetTile(lx, ly - 1))))
                        {
                            LedgeHeights heights = new(
                                chunk.GetTile(lx, ly - 1).HeightLevel,
                                world.Ground.PeekTile(wx, wy - 2).HeightLevel,
                                chunk.GetTile(lx - 1, ly).HeightLevel,
                                world.Ground.PeekTile(wx - 2, wy).HeightLevel,
                                chunk.GetTile(lx, ly + 1).HeightLevel,
                                chunk.GetTile(lx + 1, ly).HeightLevel);
                            ColorRgba plain = LedgeShading.Shade(MinimapPalette.GetTileColor(in tile, null), tile.HeightLevel, in heights, water: false, wx, wy);
                            (pixel.R + pixel.G + pixel.B).Should().BeLessThan(plain.R + plain.G + plain.B, $"shore tile ({wx},{wy}) is shaded");
                            shore++;
                        }
                    }
                }
            }
        }

        buildings.Should().Be(25, "every tile of the room is drawn as a building");
        shore.Should().BeGreaterThan(0, "a river village has a shoreline nearby");
    }

    [Fact]
    public void Collect_VillageJustOffTheMap_IsPinnedToTheRimInItsDirection()
    {
        ProceduralWorldGenerator generator = new(Seed);
        ChunkWorld2D world = new(generator);
        PointOfInterest village = FindVillage(generator);
        Vector2 player = new((village.TileX + 60.5f) * TileSize, (village.TileY + 0.5f) * TileSize);
        world.UpdateAroundPosition(player, chunkRadius: 4, evictionRadius: 400);
        MinimapView view = MinimapView.Create(player, TileSize, MinimapView.DefaultZoomLevel, s_map);
        MinimapIcon[] icons = new MinimapIcon[64];

        int count = MinimapIconCollector.Collect(world, [], s_npcs, 0, in view, TileSize, icons);

        MinimapIcon hint = icons[..count].Should().ContainSingle(i => i.Kind == MinimapIconKind.Village && i.IsRimHint).Subject;
        Vector2 centre = new(s_map.X + (s_map.Width * 0.5f), s_map.Y + (s_map.Height * 0.5f));
        hint.Position.X.Should().BeLessThan(centre.X, "the village lies west of the player");
        (hint.Position - centre).Length().Should().BeApproximately((s_map.Width * 0.5f) - MinimapIconCollector.RimHintInset, 0.5f);
    }

    [Fact]
    public void PrepareAndCollect_SteadyState_AllocateNothing()
    {
        // Next to a village, so the point-of-interest loop has work to do.
        ProceduralWorldGenerator generator = new(Seed);
        ChunkWorld2D world = new(generator);
        PointOfInterest village = FindVillage(generator);
        Vector2 player = new((village.TileX + 6.5f) * TileSize, (village.TileY + 4.5f) * TileSize);
        world.UpdateAroundPosition(player, chunkRadius: 3, evictionRadius: 400);
        int centreX = Chunk2D.ToChunkCoord(village.TileX);
        int centreY = Chunk2D.ToChunkCoord(village.TileY);
        RecordingSink sink = new() { Record = false };
        MinimapTerrainCache cache = new();
        MinimapView view = MinimapView.Create(player, TileSize, 1, s_map);
        List<RemoteEntityView> remotes = [Actor(1, EntityKind.Monster, player + new Vector2(TileSize, 0f))];
        MinimapIcon[] icons = new MinimapIcon[64];
        _ = cache.Prepare(world, null, view.VisibleChunks(), sink, 100);
        MinimapIconCollector.Collect(world, remotes, s_npcs, 0, in view, TileSize, icons).Should().BeGreaterThan(1, "the village and the monster are on the map");

        AllocationResult window = AllocationProbe.Measure(200, warmupIterations: 200, i =>
        {
            cache.Invalidate(centreX, centreY);
            _ = cache.Prepare(world, null, view.VisibleChunks(), sink, 3);
            _ = MinimapIconCollector.Collect(world, remotes, s_npcs, 0, in view, TileSize, icons);
        });

        window.Bytes.Should().Be(0, $"the minimap runs every frame (AGENTS.md rule 4) ({window})");
    }

    [Fact]
    public void BiomeColors_FromTheArtLibrary_AreDistinctPerBiome()
    {
        VectorArtLibrary art = VectorArtLibrary.LoadOrDefault() ?? throw new InvalidOperationException("resources/art must be available");
        BiomeKind[] biomes = Enum.GetValues<BiomeKind>();
        for (int i = 0; i < biomes.Length; i++)
        {
            for (int j = i + 1; j < biomes.Length; j++)
            {
                ColorRgba a = MinimapPalette.GetBiomeColor(biomes[i], art);
                ColorRgba b = MinimapPalette.GetBiomeColor(biomes[j], art);
                int distance = Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B);
                distance.Should().BeGreaterThan(36, $"{biomes[i]} and {biomes[j]} must read differently on the minimap");
            }
        }
    }

    [Fact]
    public void HudComposition_MainHud_DrawsTheClockAndMinimap() =>
        HudLists.Of(c => c.MainHud).Should().Contain([typeof(ClockElement), typeof(MinimapElement)]);

    [Theory]
    [InlineData(0, 0, "0, 0")]
    [InlineData(42, -17, "42, -17")]
    [InlineData(-120, 305, "-120, 305")]
    public void FormatCoordinates_FormatsTilePairsWithoutAllocating(int tileX, int tileY, string expected)
    {
        Span<char> buffer = stackalloc char[32];
        TileCoordinateText.Format(tileX, tileY, buffer).ToString().Should().Be(expected);
    }

    private static RemoteEntityView Actor(ulong id, EntityKind kind, Vector2 position, ushort archetype = 0) =>
        new(id, kind, string.Empty, position, Vector2.Zero, 8f, 10f, 10f, ArchetypeId: archetype);

    private static bool IsWater(in MapTile tile) => tile.Biome is BiomeKind.ShallowWater or BiomeKind.DeepOcean;

    private static ColorRgba Pixel(byte[] pixels, int lx, int ly)
    {
        int o = ((ly * Chunk2D.Size) + lx) * 4;
        return new ColorRgba(pixels[o], pixels[o + 1], pixels[o + 2], pixels[o + 3]);
    }

    // Plain: no water edge, no tree canopy and no building on or around the tile.
    private static bool IsPlainTile(ChunkWorld2D world, Chunk2D chunk, int wx, int wy, int lx, int ly)
    {
        bool water = IsWater(world.Ground.PeekTile(wx, wy));
        if (IsWater(world.Ground.PeekTile(wx + 1, wy)) != water || IsWater(world.Ground.PeekTile(wx - 1, wy)) != water ||
            IsWater(world.Ground.PeekTile(wx, wy + 1)) != water || IsWater(world.Ground.PeekTile(wx, wy - 1)) != water ||
            world.Buildings.TryGetStructure(wx, wy, out _))
        {
            return false;
        }

        foreach (Carbon.Maps.Props.MapProp prop in chunk.Props)
        {
            if (prop.LocalTileX == lx && prop.LocalTileY == ly && Carbon.Maps.Props.MapProp.IsTree(prop.Type))
            {
                return false;
            }
        }

        return true;
    }

    private static ChunkWorld2D StreamedWorld(out (int X, int Y) centreChunk, int radius = 2)
    {
        ChunkWorld2D world = new(new ProceduralWorldGenerator(Seed));
        (int tx, int ty) = world.SpawnTile;
        world.UpdateAroundPosition(new Vector2((tx + 0.5f) * world.TileSize, (ty + 0.5f) * world.TileSize), chunkRadius: radius, evictionRadius: 400);
        centreChunk = (Chunk2D.ToChunkCoord(tx), Chunk2D.ToChunkCoord(ty));
        return world;
    }

    private static PointOfInterest FindVillage(ProceduralWorldGenerator generator)
    {
        for (int r = 0; r < 12; r++)
        {
            for (int sy = -r; sy <= r; sy++)
            {
                for (int sx = -r; sx <= r; sx++)
                {
                    PointOfInterest poi = generator.Landmarks.GetSite(sx, sy);
                    if (poi.Type is PointOfInterestKind.RiverVillage or PointOfInterestKind.DesertVillage or PointOfInterestKind.SnowVillage or PointOfInterestKind.SwampVillage)
                    {
                        return poi;
                    }
                }
            }
        }

        throw new InvalidOperationException("seed 1337 has a village within 12 sites of the origin");
    }

    [Fact]
    public void Collect_OverworldCaveEntrance_EmitsCaveEntranceMarkerAndRimHint()
    {
        ProceduralWorldGenerator generator = new(Seed);
        CaveEntranceSite site = FindCaveSite(generator.Caves);
        ChunkWorld2D world = new(generator);
        Vector2 nearPos = new((site.TileX + 5.5f) * TileSize, (site.TileY + 3.5f) * TileSize);
        world.UpdateAroundPosition(nearPos, chunkRadius: 4, evictionRadius: 400);

        MinimapView nearView = MinimapView.Create(nearPos, TileSize, 1, s_map);
        Span<MinimapIcon> nearIcons = stackalloc MinimapIcon[32];
        int nearCount = MinimapIconCollector.Collect(world, [], s_npcs, 0, in nearView, TileSize, nearIcons);
        nearIcons[..nearCount].ToArray().Should().ContainSingle(i => i.Kind == MinimapIconKind.CaveEntrance && !i.IsRimHint)
            .Which.Position.Should().Be(nearView.Project(site.TileX + 0.5f, site.TileY + 0.5f));

        Vector2 rimPos = new((site.TileX + 55.5f) * TileSize, (site.TileY + 0.5f) * TileSize);
        MinimapView rimView = MinimapView.Create(rimPos, TileSize, 1, s_map);
        Span<MinimapIcon> rimIcons = stackalloc MinimapIcon[32];
        int rimCount = MinimapIconCollector.Collect(world, [], s_npcs, 0, in rimView, TileSize, rimIcons);
        MinimapIcon rimIcon = rimIcons[..rimCount].ToArray().Should().ContainSingle(i => i.Kind == MinimapIconKind.CaveEntrance).Subject;
        rimIcon.IsRimHint.Should().BeTrue();
        (rimIcon.Position - s_map.Center).Length().Should().BeApproximately((s_map.Width * 0.5f) - MinimapIconCollector.RimHintInset, 0.1f);
    }

    [Fact]
    public void Collect_UndergroundCavern_EmitsCaveExitMarkerNearLadderAndRimDirectionDeepInCavern()
    {
        CavernWorldGenerator cavern = new(Seed);
        CaveEntranceSite site = FindCaveSite(cavern.Caves);
        ChunkWorld2D world = new(cavern);

        Vector2 nearPos = new((site.TileX + 4.5f) * TileSize, (site.TileY + 2.5f) * TileSize);
        MinimapView nearView = MinimapView.Create(nearPos, TileSize, 1, s_map);
        Span<MinimapIcon> nearIcons = stackalloc MinimapIcon[8];
        int nearCount = MinimapIconCollector.Collect(world, [], s_npcs, 0, in nearView, TileSize, nearIcons);
        nearIcons[..nearCount].ToArray().Should().ContainSingle(i => i.Kind == MinimapIconKind.CaveExit && !i.IsRimHint)
            .Which.Position.Should().Be(nearView.Project(site.TileX + 0.5f, site.TileY + 0.5f));

        Vector2 deepPos = new((site.TileX + 55.5f) * TileSize, (site.TileY + 45.5f) * TileSize);
        MinimapView deepView = MinimapView.Create(deepPos, TileSize, 1, s_map);
        Span<MinimapIcon> deepIcons = stackalloc MinimapIcon[8];
        int deepCount = MinimapIconCollector.Collect(world, [], s_npcs, 0, in deepView, TileSize, deepIcons);
        MinimapIcon exitRim = deepIcons[..deepCount].ToArray().Should().ContainSingle(i => i.Kind == MinimapIconKind.CaveExit).Subject;
        exitRim.IsRimHint.Should().BeTrue();
        (exitRim.Position - s_map.Center).Length().Should().BeApproximately((s_map.Width * 0.5f) - MinimapIconCollector.RimHintInset, 0.1f);
    }

    private static CaveEntranceSite FindCaveSite(CaveEntranceResolver resolver)
    {
        for (int cy = -5; cy <= 5; cy++)
        {
            for (int cx = -5; cx <= 5; cx++)
            {
                CaveEntranceSite site = resolver.GetCell(cx, cy);
                if (site.Exists)
                {
                    return site;
                }
            }
        }

        throw new InvalidOperationException("seed 1337 has an active cave entrance within 5 cells of origin");
    }

    private sealed class CatalogNpcLookup : INpcCapabilityLookup
    {
        public NpcCapabilities GetNpcCapabilities(ushort archetypeId) => NpcCatalog.Embedded.GetSpec(archetypeId).Capabilities;
    }

    private sealed class RecordingSink : IMinimapTextureSink
    {
        public List<(int X, int Y)> Uploads { get; } = [];

        public byte[] Last { get; } = new byte[Chunk2D.Size * Chunk2D.Size * 4];

        public bool Record { get; init; } = true;

        public void UploadChunk(int slotX, int slotY, ReadOnlySpan<byte> rgba)
        {
            if (this.Record)
            {
                this.Uploads.Add((slotX, slotY));
            }

            rgba.CopyTo(this.Last);
        }
    }
}
