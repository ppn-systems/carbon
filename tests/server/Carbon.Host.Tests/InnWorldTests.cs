// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.World.Admin;
using Carbon.Application.World.Admin;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Entities.Vitals;
using Carbon.Contracts.Maps.Building;
using Carbon.Contracts.Social.Notices;
using Carbon.Creatures.Spawning;
using Carbon.Maps.Generators;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Landmarks.Places;
using Carbon.Progression.Actors;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>A wayfarer inn in a real world: its keeper, its doors, its beds and its fire (ADR-212).</summary>
public sealed class InnWorldTests
{
    [Fact]
    public async Task Inn_WhenATravellerComesNear_IsKeptByOneInnkeeper()
    {
        (JourneyWorlds worlds, PlaceSite site, InnSites inns) = await ArriveAsync().ConfigureAwait(true);
        (int x, int y) = inns.KeeperTile(in site);

        worlds.Sink.Spawns.Select(spawn => spawn.Snapshot)
            .Where(snapshot => snapshot.Kind == EntityKind.Npc && snapshot.ArchetypeId == WorldActorCatalog.Innkeeper)
            .Select(snapshot => snapshot.NetworkId).Distinct().Should().ContainSingle();
        Piece(worlds, x, y).Category.Should().Be(StructureCategory.Floor, "the keeper stands on open floor");
    }

    [Fact]
    public async Task Inn_ForAStranger_OpensItsDoorAndKeepsItsWalls()
    {
        (JourneyWorlds worlds, PlaceSite site, _) = await ArriveAsync().ConfigureAwait(true);
        (int x, int y) = (site.TileX, site.TileY - 1);
        worlds.StandOn(site.TileX, site.TileY);
        Piece(worlds, x, y).Category.Should().Be(StructureCategory.Door);

        worlds.World.TryToggleDoor(JourneyWorlds.Conn, x, y).Status.Should().Be(OpStatus.Ok);
        worlds.World.TryDemolishStructure(JourneyWorlds.Conn, x - 1, y).Status.Should().NotBe(OpStatus.Ok);

        Piece(worlds, x - 1, y).Category.Should().Be(StructureCategory.Wall);
    }

    [Fact]
    public async Task SleepingAtTheInn_LeavesHomeAsItWas_AndTheScrollGoesThere()
    {
        (JourneyWorlds worlds, PlaceSite site, _) = await ArriveAsync().ConfigureAwait(true);
        (int sx, int sy) = worlds.World.Chunks.SpawnTile;
        (int hx, int hy) = JourneyWorlds.OpenGround(worlds.World, sx + 6, sy);
        worlds.PlaceOwned(hx, hy, StructureKind.WoodBed);
        Sleep(worlds, (hx, hy));
        Wake(worlds);
        HomesTold(worlds).Should().Be(1);

        (int bx, int by) = Pieces(worlds, site, StructureKind.WoodBed).First();
        Sleep(worlds, (bx, by));
        worlds.Hero.RestMode.Should().Be(RestMode.SleepingComfortable, "the bed is under the inn's roof");
        Wake(worlds);
        worlds.ReadScroll();

        HomesTold(worlds).Should().Be(1, "an inn's bed is nobody's home");
        worlds.TilesFrom((hx, hy)).Should().BeLessThanOrEqualTo(2);
    }

    [Fact]
    public async Task Inn_IsRoofedInside_AndItsFireKeepsMonstersFromAppearing()
    {
        (JourneyWorlds worlds, PlaceSite site, InnSites inns) = await ArriveAsync().ConfigureAwait(true);
        (int kx, int ky) = inns.KeeperTile(in site);
        (int fx, int fy) = Pieces(worlds, site, StructureKind.Campfire).Single();
        ChunkWorldSpawnSurface surface = new(worlds.World.Chunks, villageSafeMarginTiles: 0, caveExitSafeMarginTiles: 0);

        foreach ((int x, int y) in Pieces(worlds, site, StructureKind.WoodBed).Append((kx, ky)))
        {
            worlds.World.Chunks.Buildings.Roofs.IsRoofedAt(x, y).Should().BeTrue("rain and lightning stay out at ({0}, {1})", x, y);
        }

        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                surface.TrySampleSpawnBiome(new Vector2((fx + dx + 0.5f) * 32f, (fy + dy + 0.5f) * 32f), out _)
                    .Should().BeFalse();
            }
        }
    }

    [Fact]
    public void Locate_OfAnInn_AnswersTheNearestOne()
    {
        ProceduralWorldGenerator generator = new(1337UL);
        generator.Places[0].TryFindNearest(0, 0, 4, out PlaceSite site).Should().BeTrue();

        WorldAdminOutcome outcome = WorldLandmarkLocator.LocateTarget(generator, "inn", 0, 0);

        outcome.Status.Should().Be(OpStatus.Ok);
        outcome.Should().Be(new WorldAdminOutcome(
            OpStatus.Ok, nameof(PlaceKind.Inn), $"{site.TileX}", $"{site.TileY}",
            $"{(int)MathF.Round(MathF.Sqrt(((float)site.TileX * site.TileX) + ((float)site.TileY * site.TileY)))}"));
    }

    private static async Task<(JourneyWorlds Worlds, PlaceSite Site, InnSites Inns)> ArriveAsync()
    {
        JourneyWorlds worlds = await JourneyWorlds.StartAsync().ConfigureAwait(true);
        InnSites inns = (InnSites)((IPlaceWorld)worlds.World.Chunks.Generator).Places[0];
        (int sx, int sy) = worlds.World.Chunks.SpawnTile;
        inns.TryFindNearest(sx, sy, 4, out PlaceSite site).Should().BeTrue();
        worlds.StandOn(site.TileX, site.TileY + 1);
        Step(worlds, 4);
        return (worlds, site, inns);
    }

    private static StructureTile Piece(JourneyWorlds worlds, int x, int y)
    {
        worlds.World.Chunks.Buildings.TryGetStructure(x, y, out StructureTile tile).Should().BeTrue();
        return tile;
    }

    // The upper tile of each thing of a kind in the house and its yard.
    private static List<(int X, int Y)> Pieces(JourneyWorlds worlds, PlaceSite site, StructureKind kind)
    {
        List<(int X, int Y)> found = [];
        for (int y = site.TileY - 9; y <= site.TileY + 4; y++)
        {
            for (int x = site.TileX - 6; x <= site.TileX + 6; x++)
            {
                if (worlds.World.Chunks.Buildings.TryGetStructure(x, y, out StructureTile tile) && tile.Type == kind &&
                    !found.Contains((x, y - 1)))
                {
                    found.Add((x, y));
                }
            }
        }

        return found;
    }

    private static void Sleep(JourneyWorlds worlds, (int X, int Y) bed)
    {
        worlds.StandOn(bed.X, bed.Y);
        worlds.World.TrySetResting(JourneyWorlds.Conn, rest: true).Should().Be(OpStatus.Ok);
        worlds.Hero.RestBedTileX.Should().Be(bed.X);
    }

    private static void Wake(JourneyWorlds worlds)
    {
        worlds.World.TrySetResting(JourneyWorlds.Conn, rest: false).Should().Be(OpStatus.Ok);
        Step(worlds, 1);
    }

    private static int HomesTold(JourneyWorlds worlds) =>
        worlds.Sink.SystemNotices.Count(notice => notice.Kind == SystemNoticeKind.HomeSet);

    private static void Step(JourneyWorlds worlds, int ticks)
    {
        for (int i = 0; i < ticks; i++)
        {
            worlds.Directory.StepFixedTick();
        }
    }
}
