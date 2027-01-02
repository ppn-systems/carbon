// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Admin;
using Carbon.Application.World.Admin.Navigation;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Entities.Vitals;
using Carbon.Contracts.Identity.Characters;
using Carbon.Contracts.Maps.Building;
using Carbon.Contracts.Social.Notices;
using Carbon.Creatures;
using Carbon.Creatures.Scaling;
using Carbon.Creatures.Spawning;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Landmarks.Places;
using Carbon.Progression.Actors;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;
using Carbon.Testing;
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
    public async Task Quest_OfTheInnBed_IsNotMetByABedOfOnesOwn()
    {
        (JourneyWorlds worlds, PlaceSite site, _) = await ArriveAsync().ConfigureAwait(true);
        (int sx, int sy) = worlds.World.Chunks.SpawnTile;
        (int hx, int hy) = JourneyWorlds.OpenGround(worlds.World, sx + 6, sy);
        worlds.PlaceOwned(hx, hy, StructureKind.WoodBed);
        worlds.Hero.Quest = QuestWorldFixture.QuestAt("storm_inn");

        Sleep(worlds, (hx, hy));
        Wake(worlds);
        worlds.Hero.Quest.Progress.Should().Be(0L, "a bed of one's own is no inn's");
        Sleep(worlds, Pieces(worlds, site, StructureKind.WoodBed).First());

        worlds.Hero.Quest.Progress.Should().Be(1L);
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
    public async Task Innkeeper_UnderAPlayersAndAMonstersBlows_IsLeftWhole()
    {
        (JourneyWorlds worlds, _, _) = await ArriveAsync().ConfigureAwait(true);
        WorldSimulation simulation = worlds.World.Simulation;
        ulong keeperId = Keepers(worlds).Single();
        simulation.TryGetEntityByNetworkId(keeperId, out Entity keeper).Should().BeTrue();
        Vector2 at = simulation.Entities.GetTransform(keeper).Position;
        float whole = simulation.Entities.GetHealth(keeper).Current;
        worlds.StandAt(at + new Vector2(20f, 0f));
        Entity monster = SpawnMonster(simulation, "gnoll_warchief", at - new Vector2(16f, 0f));
        float monsterWhole = simulation.Entities.GetHealth(monster).Current;
        float heroWhole = simulation.Entities.GetHealth(worlds.Hero.Entity).Current;

        bool monsterStruck = false;
        bool heroStruck = false;
        for (int i = 0; i < 300 && !(monsterStruck && heroStruck); i++)
        {
            _ = worlds.Directory.EnqueueAttackInput(JourneyWorlds.Conn, keeperId, at, 0);
            worlds.Directory.StepFixedTick();
            monsterStruck |= simulation.Entities.GetHealth(monster).Current < monsterWhole;
            heroStruck |= simulation.Entities.GetHealth(worlds.Hero.Entity).Current < heroWhole;
        }

        monsterStruck.Should().BeTrue("the traveller's blows went through where the keeper stands");
        heroStruck.Should().BeTrue("the monster struck from the other side of him");
        simulation.Entities.GetHealth(keeper).Current.Should().Be(whole);
    }

    [Fact]
    public async Task Inn_WhenLeftAndComeBackTo_HasTheSameOneKeeper()
    {
        (JourneyWorlds worlds, PlaceSite site, _) = await ArriveAsync().ConfigureAwait(true);
        (int cx, int cy) = (Chunk2D.ToChunkCoord(site.TileX), Chunk2D.ToChunkCoord(site.TileY));

        worlds.StandOn(site.TileX + 2000, site.TileY);
        Step(worlds, 90);
        worlds.World.Chunks.Chunks.TryGet(cx, cy, out _).Should().BeFalse("the inn's ground was let go");
        worlds.StandOn(site.TileX, site.TileY + 1);
        Step(worlds, 90);

        Keepers(worlds).Should().ContainSingle();
    }

    [Fact]
    public async Task Inn_ForAStranger_KeepsItsCounterAndWallsFromBlowsAndBuilding()
    {
        (JourneyWorlds worlds, PlaceSite site, _) = await ArriveAsync().ConfigureAwait(true);
        (int x, int y) = Pieces(worlds, site, StructureKind.InnCounter).First();
        (int doorX, int doorY) = (site.TileX, site.TileY - 1);
        worlds.StandOn(x, y + 1);
        worlds.Hero.Inventory.SetSlot(0, new ItemSlot(StarterGameCatalog.WoodHammer, 1, 0UL, 120f));
        worlds.Hero.Inventory.SetSlot(1, new ItemSlot(StarterGameCatalog.WoodLog, 40));
        worlds.Hero.Inventory.SetSlot(2, new ItemSlot(StarterGameCatalog.WoodAxe, 1, 0UL, 120f));
        worlds.World.TrySelectHotbarSlot(JourneyWorlds.Conn, 0).Should().Be(OpStatus.Ok);
        StructureTile counter = Piece(worlds, x, y);

        ValueTask<WorldMutationOutcome> build = worlds.World.SubmitPlaceStructureAsync(JourneyWorlds.Conn, x, y, StructureKind.WoodWall);
        Step(worlds, 1);
        (await build.ConfigureAwait(true)).Status.Should().NotBe(OpStatus.Ok, "nothing is built over the counter");
        worlds.World.TryDemolishStructure(JourneyWorlds.Conn, x, y).Status.Should().NotBe(OpStatus.Ok);
        worlds.World.TryDemolishStructure(JourneyWorlds.Conn, doorX, doorY).Status.Should().NotBe(OpStatus.Ok);

        // The same swings bite into a counter the traveller owns.
        (int ox, int oy) = JourneyWorlds.OpenGround(worlds.World, site.TileX + 12, site.TileY);
        worlds.PlaceOwned(ox, oy, StructureKind.WoodWall);
        worlds.World.TrySelectHotbarSlot(JourneyWorlds.Conn, 2).Should().Be(OpStatus.Ok);
        float ownWhole = Piece(worlds, ox, oy).CurrentDurability;
        worlds.StandOn(ox - 1, oy);
        Swing(worlds, ox, oy);
        Piece(worlds, ox, oy).CurrentDurability.Should().BeLessThan(ownWhole, "the axe marks a wall of one's own");
        worlds.StandOn(x, y + 1);
        Swing(worlds, x, y);

        Piece(worlds, x, y).CurrentDurability.Should().Be(counter.CurrentDurability);
        Piece(worlds, x, y).Type.Should().Be(StructureKind.InnCounter);
        Piece(worlds, doorX, doorY).Category.Should().Be(StructureCategory.Door);
    }

    [Fact]
    public async Task InnBed_AlreadySleptIn_IsNotGivenToASecondTraveller()
    {
        const ulong second = JourneyWorlds.Conn + 1UL;
        (JourneyWorlds worlds, PlaceSite site, _) = await ArriveAsync().ConfigureAwait(true);
        (int bx, int by) = Pieces(worlds, site, StructureKind.WoodBed).First();
        Sleep(worlds, (bx, by));
        CharacterRecord other = new(
            Guid.NewGuid(), Guid.NewGuid(), "Guest", 1, new CharacterLook(1, 0, []), (bx + 0.5f) * 32f, (by + 0.5f) * 32f,
            100f, 100f, 0, [], ManualClock.DefaultStart, WorldId: "overworld");
        worlds.Directory.TryEnterWorld(second, other).Status.Should().Be(OpStatus.Ok);
        worlds.World.Players.TryGetByConnection(second, out PlayerState? guest).Should().BeTrue();
        worlds.World.Simulation.Entities.SetTransform(guest!.Entity, new Transform2D(new Vector2((bx + 0.5f) * 32f, (by + 0.5f) * 32f)));

        _ = worlds.World.TrySetResting(second, rest: true);

        bool sharesTheBed = guest.RestMode is RestMode.Sleeping or RestMode.SleepingComfortable &&
            guest.RestBedTileX == worlds.Hero.RestBedTileX && guest.RestBedTileY == worlds.Hero.RestBedTileY;
        sharesTheBed.Should().BeFalse();
    }

    private static List<ulong> Keepers(JourneyWorlds worlds) =>
    [
        .. worlds.Sink.Spawns.Select(spawn => spawn.Snapshot)
            .Where(snapshot => snapshot.Kind == EntityKind.Npc && snapshot.ArchetypeId == WorldActorCatalog.Innkeeper)
            .Select(snapshot => snapshot.NetworkId).Distinct(),
    ];

    private static Entity SpawnMonster(WorldSimulation simulation, string id, Vector2 at)
    {
        CreatureContent creatures = TestCreatures.WithoutWanderers();
        ushort index = creatures.Catalog.GetIndex(id);
        ScaledMonsterStats stats = new MonsterScaling(creatures.Spawning).Compute(0f, false, creatures.Catalog.GetDefinition(index));
        return MonsterFactory.Spawn(
            simulation, creatures.Catalog,
            new MonsterBirth(index, at, stats, creatures.Spawning.MonsterLayer, creatures.Spawning.TargetLayerMask));
    }

    private static void Swing(JourneyWorlds worlds, int tileX, int tileY)
    {
        for (int i = 0; i < 90; i++)
        {
            _ = worlds.Directory.EnqueueAttackInput(JourneyWorlds.Conn, 0UL, new Vector2((tileX + 0.5f) * 32f, (tileY + 0.5f) * 32f), 0);
            worlds.Directory.StepFixedTick();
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
