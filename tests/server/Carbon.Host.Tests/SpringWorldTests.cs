// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Abstractions.World.Admin;
using Carbon.Application.World.Admin.Navigation;
using Carbon.Application.World.Players;
using Carbon.Combat.Statuses;
using Carbon.Combat.Statuses.Config;
using Carbon.Contracts.Common;
using Carbon.Contracts.Identity.Characters;
using Carbon.Contracts.Maps.Building;
using Carbon.Creatures;
using Carbon.Creatures.Scaling;
using Carbon.Creatures.Spawning;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Generators;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Landmarks.Places;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Survival.Components;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>Soaking in a hot spring of a real world (ADR-213 D3 and D4).</summary>
public sealed class SpringWorldTests
{
    // Ten seconds of the server's thirty ticks.
    private const int SoakTicks = 10 * 30;

    private const string Warmth = "thermal_ease";
    private const string Vigor = "shrine_vigor";

    [Fact]
    public async Task Soak_AfterTenSecondsOfStandingStill_FillsRestRemovesFrostbiteAndWarms()
    {
        (JourneyWorlds worlds, _) = await StandInTheWaterAsync().ConfigureAwait(true);
        Weary(worlds, worlds.Hero);
        Step(worlds, SoakTicks - 40);
        _ = worlds.World.StatusRules.Apply(worlds.Hero.Entity, "frostbite", StatusSource.Monster);
        Step(worlds, 35);

        RestOf(worlds, worlds.Hero).Should().BeLessThan(20f);
        Has(worlds, worlds.Hero, Warmth).Should().BeFalse();
        Has(worlds, worlds.Hero, "frostbite").Should().BeTrue();

        Step(worlds, 10);

        NeedsComponent needs = worlds.World.Simulation.Entities.GetComponent<NeedsComponent>(worlds.Hero.Entity);
        needs.Rest.Should().BeApproximately(needs.RestMax, 0.1f);
        Has(worlds, worlds.Hero, Warmth).Should().BeTrue();
        Has(worlds, worlds.Hero, "frostbite").Should().BeFalse();
        SecondsLeft(worlds, Warmth).Should().BeInRange(895f, 900f);
        worlds.Sink.Soaks.Should().Equal(10_000U, 0U);
    }

    [Fact]
    public async Task Soak_ByAStep_StartsAgain()
    {
        (JourneyWorlds worlds, _) = await StandInTheWaterAsync().ConfigureAwait(true);
        Step(worlds, SoakTicks / 2);

        worlds.StandAt(worlds.Position + new Vector2(12f, 0f));
        Step(worlds, SoakTicks - 5);

        Has(worlds, worlds.Hero, Warmth).Should().BeFalse();
        Step(worlds, 10);
        Has(worlds, worlds.Hero, Warmth).Should().BeTrue();
    }

    [Fact]
    public async Task Soak_ByABlow_StartsAgain()
    {
        (JourneyWorlds worlds, _) = await StandInTheWaterAsync().ConfigureAwait(true);
        Step(worlds, SoakTicks / 2);
        float whole = HealthOf(worlds);
        Entity monster = SpawnMonster(worlds, worlds.Position - new Vector2(16f, 0f));
        for (int i = 0; i < SoakTicks / 3 && HealthOf(worlds) >= whole; i++)
        {
            Step(worlds, 1);
        }

        HealthOf(worlds).Should().BeLessThan(whole, "the monster struck the bather");
        worlds.World.Simulation.DespawnEntity(monster);
        worlds.Sink.Soaks.Should().Contain(0U, "the count was called off");
        Step(worlds, SoakTicks - 60);
        Has(worlds, worlds.Hero, Warmth).Should().BeFalse("the first half no longer counts");

        Step(worlds, 90);

        Has(worlds, worlds.Hero, Warmth).Should().BeTrue();
    }

    [Fact]
    public async Task Soak_OfTwoBathersAtOnce_EasesBoth()
    {
        const ulong second = JourneyWorlds.Conn + 1UL;
        (JourneyWorlds worlds, _) = await StandInTheWaterAsync().ConfigureAwait(true);
        Vector2 at = worlds.Position;
        CharacterRecord other = new(
            Guid.NewGuid(), Guid.NewGuid(), "Guest", 1, new CharacterLook(1, 0, []), at.X, at.Y,
            100f, 100f, 0, [], ManualClock.DefaultStart, WorldId: "overworld");
        worlds.Directory.TryEnterWorld(second, other).Status.Should().Be(OpStatus.Ok);
        worlds.World.Players.TryGetByConnection(second, out PlayerState? guest).Should().BeTrue();
        worlds.World.Simulation.Entities.SetTransform(guest!.Entity, new Transform2D(at + new Vector2(32f, 0f)));

        Step(worlds, SoakTicks + 5);

        Has(worlds, worlds.Hero, Warmth).Should().BeTrue();
        Has(worlds, guest, Warmth).Should().BeTrue();
    }

    [Fact]
    public async Task Soak_Done_IsNotCountedAgainUntilTheBatherMoves()
    {
        (JourneyWorlds worlds, _) = await StandInTheWaterAsync().ConfigureAwait(true);

        Step(worlds, SoakTicks * 3);

        worlds.Sink.Soaks.Should().Equal(10_000U, 0U);
        worlds.StandAt(worlds.Position + new Vector2(12f, 0f));
        Step(worlds, 3);
        worlds.Sink.Soaks.Should().Equal(10_000U, 0U, 10_000U);
    }

    [Fact]
    public async Task Warmth_AndTheShrinesVigor_ReplaceEachOtherWhicheverCameFirst()
    {
        (JourneyWorlds worlds, _) = await StandInTheWaterAsync().ConfigureAwait(true);
        _ = worlds.World.StatusRules.Apply(worlds.Hero.Entity, Vigor, StatusSource.None);

        Step(worlds, SoakTicks + 5);

        Has(worlds, worlds.Hero, Warmth).Should().BeTrue();
        Has(worlds, worlds.Hero, Vigor).Should().BeFalse();

        _ = worlds.World.StatusRules.Apply(worlds.Hero.Entity, Vigor, StatusSource.None);

        Has(worlds, worlds.Hero, Vigor).Should().BeTrue();
        Has(worlds, worlds.Hero, Warmth).Should().BeFalse();
    }

    [Fact]
    public async Task Warmth_AfterSigningInAgain_IsStillThere()
    {
        (JourneyWorlds worlds, _) = await StandInTheWaterAsync().ConfigureAwait(true);
        Step(worlds, SoakTicks + 5);

        worlds.SignOutAndIn();

        Has(worlds, worlds.Hero, Warmth).Should().BeTrue();
    }

    [Fact]
    public async Task Pool_IsDryGroundToTheWorld_AndItsLanternKeepsMonstersFromAppearing()
    {
        (JourneyWorlds worlds, PlaceSite site) = await StandInTheWaterAsync().ConfigureAwait(true);
        (int left, int top) = SpringSites.PoolTile(in site);
        ChunkWorldSpawnSurface surface = new(worlds.World.Chunks, villageSafeMarginTiles: 0, caveExitSafeMarginTiles: 0);

        for (int y = top; y < top + SpringPool.Height; y++)
        {
            for (int x = left; x < left + SpringPool.Width; x++)
            {
                worlds.World.Chunks.Chunks.LoadTile(x, y).Biome.Should().BeOneOf(BiomeKind.FrozenTundra, BiomeKind.AlpinePeaks);
                worlds.World.Chunks.NavGrid.IsWalkable(x, y).Should().BeTrue("nobody sticks on the pool at ({0}, {1})", x, y);
            }
        }

        int lantern = Enumerable.Range(left - 1, SpringPool.Width + 2)
            .Single(x => worlds.World.Chunks.Buildings.TryGetStructure(x, top + 1, out StructureTile piece) &&
                piece.Type == StructureKind.SpringLantern);
        surface.TrySampleSpawnBiome(new Vector2((lantern + 0.5f) * 32f, (top + 2.5f) * 32f), out _).Should().BeFalse();
        worlds.Hero.SwimState.Should().Be(SwimState.Walking);
    }

    [Fact]
    public void Locate_OfAHotSpring_AnswersTheNearestOne()
    {
        ProceduralWorldGenerator generator = new(1337UL);
        Springs(generator).TryFindNearest(0, 0, 4, out PlaceSite site).Should().BeTrue();

        WorldAdminOutcome outcome = WorldLandmarkLocator.LocateTarget(generator, "hotspring", 0, 0);

        outcome.Should().Be(new WorldAdminOutcome(
            OpStatus.Ok, nameof(PlaceKind.HotSpring), $"{site.TileX}", $"{site.TileY}",
            $"{(int)MathF.Round(MathF.Sqrt(((float)site.TileX * site.TileX) + ((float)site.TileY * site.TileY)))}"));
    }

    private static PlaceSites Springs(IPlaceWorld places) => places.Places.Single(sites => sites.Kind == PlaceKind.HotSpring);

    private static async Task<(JourneyWorlds Worlds, PlaceSite Site)> StandInTheWaterAsync()
    {
        JourneyWorlds worlds = await JourneyWorlds.StartAsync().ConfigureAwait(true);
        PlaceSites springs = Springs((IPlaceWorld)worlds.World.Chunks.Generator);
        (int sx, int sy) = worlds.World.Chunks.SpawnTile;
        springs.TryFindNearest(sx, sy, 4, out PlaceSite site).Should().BeTrue();
        (int left, int top) = SpringSites.PoolTile(in site);
        worlds.StandOn(left + 3, top + 2);
        worlds.Directory.StepFixedTick();
        return (worlds, site);
    }

    private static Entity SpawnMonster(JourneyWorlds worlds, Vector2 at)
    {
        CreatureContent creatures = TestCreatures.WithoutWanderers();
        ushort index = creatures.Catalog.GetIndex("gnoll_warchief");
        ScaledMonsterStats stats = new MonsterScaling(creatures.Spawning).Compute(0f, false, creatures.Catalog.GetDefinition(index));
        return MonsterFactory.Spawn(
            worlds.World.Simulation, creatures.Catalog,
            new MonsterBirth(index, at, stats, creatures.Spawning.MonsterLayer, creatures.Spawning.TargetLayerMask));
    }

    private static float SecondsLeft(JourneyWorlds worlds, string effect)
    {
        worlds.World.StatusRules.Catalog.TryGetByKey(effect, out StatusEffectDefinition definition).Should().BeTrue();
        worlds.World.StatusRules.TryGetBuffer(worlds.Hero.Entity, out StatusEffectBuffer buffer).Should().BeTrue();
        buffer.TryGet(definition.Id, out ActiveStatusEffect active).Should().BeTrue();
        return active.Time.RemainingTicks / 30f;
    }

    private static void Weary(JourneyWorlds worlds, PlayerState player)
    {
        ref NeedsComponent needs = ref worlds.World.Simulation.Entities.GetComponent<NeedsComponent>(player.Entity);
        needs.Rest = 10f;
    }

    private static float RestOf(JourneyWorlds worlds, PlayerState player) =>
        worlds.World.Simulation.Entities.GetComponent<NeedsComponent>(player.Entity).Rest;

    private static float HealthOf(JourneyWorlds worlds) => worlds.World.Simulation.Entities.GetHealth(worlds.Hero.Entity).Current;

    private static bool Has(JourneyWorlds worlds, PlayerState player, string effect) =>
        worlds.World.StatusRules.HasActiveKey(player.Entity, effect);

    private static void Step(JourneyWorlds worlds, int ticks)
    {
        for (int i = 0; i < ticks; i++)
        {
            worlds.Directory.StepFixedTick();
        }
    }
}
