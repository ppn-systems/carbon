// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Application.World.Outposts;
using Carbon.Application.World.Players;
using Carbon.Contracts.Maps.Building;
using Carbon.Contracts.Social.Notices;
using Carbon.Creatures.Spawning;
using Carbon.Testing;
using Carbon.Economy;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Landmarks.Outposts;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>An outpost in a real world: its garrison, its banner and what stays freed (ADR-205 D4 to D7).</summary>
public sealed class OutpostWorldTests
{
    private const float TileSize = 32f;
    private const int Second = 30;

    private static readonly string s_json =
        File.ReadAllText(Path.Combine(GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!, "outposts.json"));

    private static readonly OutpostDocument s_settings = OutpostRules.Load(s_json);

    private readonly MemoryDeltas _deltas = new();

    [Fact]
    public async Task PlayerComingNear_RaisesTheGarrisonAndItsNamedLeader_AndLeavingTakesThemAway()
    {
        (JourneyWorlds worlds, OutpostSite site) = await this.ArriveAsync().ConfigureAwait(true);
        OutpostPlace place = Place(worlds, site);

        int size = place.Guards.Count;
        size.Should().BeInRange(s_settings.MinGuards, s_settings.MaxGuards);
        worlds.World.Simulation.Entities.IsAlive(place.Leader).Should().BeTrue();
        worlds.StandOn(site.TileX - 15, site.TileY);
        Step(worlds, 2);
        worlds.Sink.Spawns.Select(spawn => spawn.Snapshot.Name).Should().Contain(name => name.StartsWith("outpost.", StringComparison.Ordinal));

        worlds.StandOn(site.TileX + 120, site.TileY);
        Step(worlds, Second * 2);
        place.Guards.Should().BeEmpty();
        place.Leader.Should().Be(Entity.Null);

        StandClear(worlds, site);
        Step(worlds, Second * 2);
        place.Guards.Should().HaveCount(size);
    }

    [Fact]
    public async Task Banner_IsUnharmedWhileTheLeaderLives_AndFallsAfter_FreeingThePlaceThroughARestart()
    {
        (JourneyWorlds worlds, OutpostSite site) = await this.ArriveAsync().ConfigureAwait(true);
        OutpostPlace place = Place(worlds, site);
        float whole = Banner(worlds, site).CurrentDurability;

        SwingAtBanner(worlds, place, swings: 1);
        Banner(worlds, site).CurrentDurability.Should().Be(whole);
        worlds.Sink.SystemNotices.Should().Contain(notice => notice.Kind == SystemNoticeKind.BannerStillHeld);

        Kill(worlds, place.Leader);
        Step(worlds, 2);
        place.State.Status.Should().Be(OutpostStatus.Leaderless);
        SwingAtBanner(worlds, place, swings: 400);

        place.State.Status.Should().Be(OutpostStatus.Freed);
        worlds.World.Chunks.HasFallen(site.TileX, site.TileY).Should().BeTrue();
        float before = Spread(worlds, place);
        Step(worlds, Second * 2);
        Spread(worlds, place).Should().BeGreaterThan(before, "the guards run from the fallen banner");
        Step(worlds, Second * 6);
        place.Guards.Should().BeEmpty();
        worlds.Sink.SystemNotices.Should().Contain(notice => notice.Kind == SystemNoticeKind.OutpostFreed);

        await worlds.World.FlushDirtyPersistenceAsync().ConfigureAwait(true);
        (JourneyWorlds later, _) = await this.ArriveAsync().ConfigureAwait(true);

        later.World.Chunks.HasFallen(site.TileX, site.TileY).Should().BeTrue();
        later.World.Chunks.Buildings.TryGetStructure(site.TileX, site.TileY, out StructureTile gone);
        gone.Type.Should().NotBe(StructureKind.WarBanner);
        Place(later, site).Guards.Should().BeEmpty();
        Place(later, site).Leader.Should().Be(Entity.Null);
    }

    [Fact]
    public async Task Banner_StruckOnAnEarlierVisit_IsWholeWithTheGarrison()
    {
        (JourneyWorlds worlds, OutpostSite site) = await this.ArriveAsync(
            OutpostRules.Load(s_json.Replace("\"refillSeconds\": 900", "\"refillSeconds\": 2", StringComparison.Ordinal))).ConfigureAwait(true);
        OutpostPlace place = Place(worlds, site);
        float whole = Banner(worlds, site).CurrentDurability;
        Kill(worlds, place.Leader);
        Step(worlds, 2);
        SwingAtBanner(worlds, place, swings: 1);
        Banner(worlds, site).CurrentDurability.Should().BeLessThan(whole);

        worlds.StandOn(site.TileX + 120, site.TileY);
        Step(worlds, Second * 5);
        StandClear(worlds, site);
        Step(worlds, Second * 2);

        place.State.Status.Should().Be(OutpostStatus.Held);
        Banner(worlds, site).CurrentDurability.Should().Be(whole);
    }

    [Fact]
    public async Task Ground_OfAnOutpost_TakesNoWanderingMonster()
    {
        (JourneyWorlds worlds, OutpostSite site) = await this.ArriveAsync().ConfigureAwait(true);
        ChunkWorldSpawnSurface surface = new(worlds.World.Chunks, villageSafeMarginTiles: 0, caveExitSafeMarginTiles: 0);
        const int reach = OutpostLayouts.Reach;

        for (int dy = -reach; dy <= reach; dy++)
        {
            for (int dx = -reach; dx <= reach; dx++)
            {
                surface.TrySampleSpawnBiome(new Vector2((site.TileX + dx + 0.5f) * TileSize, (site.TileY + dy + 0.5f) * TileSize), out _)
                    .Should().BeFalse();
            }
        }
    }

    [Fact]
    public async Task Step_WithAGarrisonOutAndNothingHappening_AllocatesNothing()
    {
        (JourneyWorlds worlds, _) = await this.ArriveAsync().ConfigureAwait(true);
        OutpostGarrisons garrisons = worlds.World.Outposts!;

        AllocationResult window = AllocationProbe.Measure(iterations: 300, warmupIterations: 300, _ =>
        {
            garrisons.StepLocked();
            garrisons.NameLocked();
        });

        window.Bytes.Should().Be(0);
    }

    private static float Spread(JourneyWorlds worlds, OutpostPlace place) => place.Guards
        .Where(worlds.World.Simulation.Entities.IsAlive)
        .Sum(guard => Vector2.Distance(worlds.World.Simulation.Entities.GetTransform(guard).Position, place.Centre));

    private static StructureTile Banner(JourneyWorlds worlds, OutpostSite site)
    {
        worlds.World.Chunks.Buildings.TryGetStructure(site.TileX, site.TileY, out StructureTile banner).Should().BeTrue();
        banner.Type.Should().Be(StructureKind.WarBanner);
        return banner;
    }

    private static OutpostPlace Place(JourneyWorlds worlds, OutpostSite site)
    {
        worlds.World.Outposts!.TryGet(site.TileX, site.TileY, out OutpostPlace? place).Should().BeTrue();
        return place!;
    }

    // Far enough that no guard's aggression reaches, near enough to raise the garrison.
    private static void StandClear(JourneyWorlds worlds, OutpostSite site) => worlds.StandOn(site.TileX - 35, site.TileY);

    private static void Step(JourneyWorlds worlds, int ticks)
    {
        for (int i = 0; i < ticks; i++)
        {
            Heal(worlds);
            worlds.Directory.StepFixedTick();
        }
    }

    private static void Heal(JourneyWorlds worlds)
    {
        ref HealthComponent health = ref worlds.World.Simulation.Entities.GetHealth(worlds.Hero.Entity);
        health = health with { Current = health.Max };
    }

    private static void Kill(JourneyWorlds worlds, Entity monster)
    {
        ref HealthComponent health = ref worlds.World.Simulation.Entities.GetHealth(monster);
        health = health with { Current = 0f };
    }

    // A swing meets a monster in reach first, so the garrison is kept out of the way.
    private static void SendAway(JourneyWorlds worlds, OutpostPlace place)
    {
        foreach (Entity monster in place.Guards.Append(place.Leader).Where(worlds.World.Simulation.Entities.IsAlive))
        {
            worlds.World.Simulation.Entities.SetTransform(
                monster, new Transform2D(place.Centre + new Vector2(0f, 20f * TileSize)));
        }
    }

    private static void SwingAtBanner(JourneyWorlds worlds, OutpostPlace place, int swings)
    {
        OutpostSite site = place.Site;
        for (int i = 0; i < swings && !worlds.World.Chunks.HasFallen(site.TileX, site.TileY); i++)
        {
            SendAway(worlds, place);
            worlds.StandAt(new Vector2((site.TileX - 0.4f) * TileSize, (site.TileY + 0.5f) * TileSize));
            worlds.Directory.EnqueueAttackInput(JourneyWorlds.Conn, 0UL, place.Centre, 0);
            Step(worlds, Second);
        }
    }

    // A world of the same seed and the same stored chunks, with the traveller come near the first outpost.
    [Fact]
    public async Task Onlooker_ComingNear_RaisesNoGarrison()
    {
        (JourneyWorlds worlds, OutpostSite site) = await this.ArriveAsync(looksOn: true).ConfigureAwait(true);

        worlds.World.Outposts!.TryGet(site.TileX, site.TileY, out _).Should().BeFalse("who looks on finds no place (ADR-202 D11)");
    }

    [Fact]
    public async Task Onlooker_StayingBehind_KeepsNoGarrisonOutAndCountsForNoFight()
    {
        (JourneyWorlds worlds, OutpostSite site) = await this.ArriveAsync().ConfigureAwait(true);
        OutpostPlace place = Place(worlds, site);
        PlayerState hero = worlds.Hero;
        hero.SourceCharacter = hero.SourceCharacter with { LifeEndedOnDay = 1 };
        worlds.World.Players.Withdraw(hero);

        Kill(worlds, place.Guards[0]);
        Step(worlds, 2);
        place.Fighters.Should().BeEmpty("who looks on has fought at no fall");

        Step(worlds, Second * 2);
        place.Guards.Should().BeEmpty("who looks on keeps no garrison out");
    }

    private async Task<(JourneyWorlds Worlds, OutpostSite Site)> ArriveAsync(OutpostDocument? settings = null, bool looksOn = false)
    {
        JourneyWorlds worlds = await JourneyWorlds.StartAsync(
            enters: (hero, _) => looksOn ? hero with { LifeEndedOnDay = 1 } : hero,
            configure: d => d with { Outposts = settings ?? s_settings, ChunkDeltaStore = _deltas, WorldRows = new InMemoryWorldRowsStore(chunks: _deltas) })
            .ConfigureAwait(true);
        IOutpostSites sites = (IOutpostSites)worlds.World.Chunks.Generator;
        OutpostSite site = Enumerable.Range(0, 8).Select(cell => sites.Outposts.GetCell(cell, 1)).First(found => found.Exists);
        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                _ = worlds.World.Chunks.Chunks.GetOrCreate(Chunk2D.ToChunkCoord(site.TileX) + dx, Chunk2D.ToChunkCoord(site.TileY) + dy);
            }
        }

        StandClear(worlds, site);
        Step(worlds, Second * 2);
        return (worlds, site);
    }

    private sealed class MemoryDeltas : IChunkDeltaStore
    {
        private readonly ConcurrentDictionary<(string World, int X, int Y), ChunkDeltaRecord> _rows = new();

        public Task<IReadOnlyList<ChunkDeltaRecord>> LoadAllAsync(CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<ChunkDeltaRecord>>([.. _rows.Values]);

        public Task SaveBatchAsync(IReadOnlyList<ChunkDeltaRecord> deltas, CancellationToken ct = default)
        {
            foreach (ChunkDeltaRecord delta in deltas)
            {
                _rows[(delta.WorldId, delta.ChunkX, delta.ChunkY)] = delta;
            }

            return Task.CompletedTask;
        }
    }
}
