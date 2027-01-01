// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Abstractions.World;
using Carbon.Application.World.Outposts;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Identity.Characters;
using Carbon.Contracts.Maps.Building;
using Carbon.Contracts.Social.Notices;
using Carbon.Creatures.Spawning;
using Carbon.Economy;
using Carbon.Economy.Currency;
using Carbon.Economy.Loot;
using Carbon.Maps.Building.Storage;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Landmarks.Outposts;
using Carbon.Maps.Streaming;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>An outpost in a real world: its garrison, its banner and what stays freed (ADR-205 D4 to D7).</summary>
public sealed class OutpostWorldTests : IDisposable
{
    private const float TileSize = 32f;
    private const int Second = 30;

    private static readonly string s_json =
        File.ReadAllText(Path.Combine(GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!, "outposts.json"));

    private static readonly OutpostDocument s_settings = OutpostRules.Load(s_json);

    private static readonly GameEconomy s_economy =
        GameEconomy.LoadFromDirectory(GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!);

    private readonly CarbonDatabase _db = CarbonDatabase.CreateInMemory();

    public void Dispose() => _db.Dispose();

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

    [Fact]
    public async Task Chest_IsFilledOnce_AndOpensOnlyForWhoFought_ThroughARestart()
    {
        (JourneyWorlds worlds, OutpostSite site) = await this.ArriveAsync().ConfigureAwait(true);
        OutpostPlace place = Place(worlds, site);
        Chest(worlds, site, out _, out _).Should().BeFalse("the chest is hidden while the banner stands");
        Free(worlds, place);

        Chest(worlds, site, out int x, out int y).Should().BeTrue();
        ChestState filled = Held(worlds, x, y);
        filled.IsEmpty.Should().BeFalse();
        filled.Openers.Should().Equal(StructureOwners.OwnerIdOf(worlds.Hero.SourceCharacter.Id));
        (await OpenAsync(worlds, x, y).ConfigureAwait(true)).Should().Be(OpStatus.Ok);

        await worlds.World.FlushDirtyPersistenceAsync().ConfigureAwait(true);
        (JourneyWorlds later, _) = await this.ArriveAsync().ConfigureAwait(true);

        ChestState kept = Held(later, x, y);
        kept.FilledAtUnixMs.Should().Be(filled.FilledAtUnixMs);
        kept.Slots.ToArray().Should().Equal(filled.Slots.ToArray());
        kept.Openers.Should().Equal(filled.Openers);
        (await OpenAsync(later, x, y).ConfigureAwait(true)).Should().Be(OpStatus.Forbidden, "another character did not fight there");
    }

    [Fact]
    public async Task Gold_OfTheChest_IsSharedOnceBetweenTwoFighters()
    {
        (JourneyWorlds worlds, OutpostSite site) = await this.ArriveAsync().ConfigureAwait(true);
        OutpostPlace place = Place(worlds, site);
        _ = place.Fighters.Add(worlds.Hero.SourceCharacter.Id);
        Guid friend = Guid.NewGuid();
        CharacterRecord record = new(
            friend, Guid.NewGuid(), "Friend", 1, new CharacterLook(1, 0, []), (site.TileX - 8) * TileSize, site.TileY * TileSize, 100f, 100f,
            0, [], ManualClock.DefaultStart, WorldId: "overworld");
        worlds.Directory.TryEnterWorld(JourneyWorlds.Conn + 1UL, record).Status.Should().Be(OpStatus.Ok);
        _ = place.Fighters.Add(friend);

        Free(worlds, place);

        GroundDrop[] piles = [.. worlds.World.LyingLoot.Entries.Where(drop => drop.CreditReason == CurrencyReason.Outpost)];
        piles.Select(pile => pile.OwnerCharacterId).Should().BeEquivalentTo([worlds.Hero.SourceCharacter.Id, friend]);
        piles.Max(pile => pile.CurrencyAmount).Should().BeInRange(1, piles.Min(pile => pile.CurrencyAmount) + 1);
        SwingAtBanner(worlds, place, swings: 3);
        worlds.World.LyingLoot.Entries.Count(drop => drop.CreditReason == CurrencyReason.Outpost).Should().Be(2);
    }

    [Fact]
    public async Task FreedNotice_ReachesOnlyThoseNearTheBanner()
    {
        (JourneyWorlds worlds, OutpostSite site) = await this.ArriveAsync().ConfigureAwait(true);
        CharacterRecord record = new(
            Guid.NewGuid(), Guid.NewGuid(), "Far", 1, new CharacterLook(1, 0, []), (site.TileX - 200) * TileSize, site.TileY * TileSize,
            100f, 100f, 0, [], ManualClock.DefaultStart, WorldId: "overworld");
        worlds.Directory.TryEnterWorld(JourneyWorlds.Conn + 1UL, record).Status.Should().Be(OpStatus.Ok);

        Free(worlds, Place(worlds, site));
        Step(worlds, 2);

        worlds.Sink.SystemNotices.Where(notice => notice.Kind == SystemNoticeKind.OutpostFreed)
            .SelectMany(notice => notice.Recipients).Should().Equal(JourneyWorlds.Conn);
    }

    [Fact]
    public async Task Quest_OfAnOutpost_CountsForAFighterToldOfItsFallAndNotBeforeIt()
    {
        (JourneyWorlds worlds, OutpostSite site) = await this.ArriveAsync().ConfigureAwait(true);
        OutpostPlace place = Place(worlds, site);
        worlds.Hero.Quest = QuestWorldFixture.QuestAt("land_breathes");

        Kill(worlds, place.Leader);
        Step(worlds, 2);
        worlds.Hero.Quest.Progress.Should().Be(0L, "a fallen leader frees nothing yet");
        SwingAtBanner(worlds, place, swings: 400);
        Step(worlds, 2);

        worlds.Hero.Quest.Progress.Should().Be(1L);
    }

    [Fact]
    public async Task Quest_OfASeaChest_IsNotMetByTheChestOfAnOutpost()
    {
        (JourneyWorlds worlds, OutpostSite site) = await this.ArriveAsync().ConfigureAwait(true);
        OutpostPlace place = Place(worlds, site);
        worlds.Hero.Quest = QuestWorldFixture.QuestAt("far_chest");
        Free(worlds, place);
        Chest(worlds, site, out int x, out int y).Should().BeTrue();

        (await OpenAsync(worlds, x, y).ConfigureAwait(true)).Should().Be(OpStatus.Ok);

        worlds.Hero.Quest.Progress.Should().Be(0L);
    }

    private static void Free(JourneyWorlds worlds, OutpostPlace place)
    {
        Kill(worlds, place.Leader);
        Step(worlds, 2);
        SwingAtBanner(worlds, place, swings: 400);
        place.State.Status.Should().Be(OutpostStatus.Freed);
    }

    private static bool Chest(JourneyWorlds worlds, OutpostSite site, out int x, out int y)
    {
        for (y = site.TileY - OutpostLayouts.Reach; y <= site.TileY + OutpostLayouts.Reach; y++)
        {
            for (x = site.TileX - OutpostLayouts.Reach; x <= site.TileX + OutpostLayouts.Reach; x++)
            {
                if (worlds.World.Chunks.Buildings.TryGetStructure(x, y, out StructureTile tile) && tile.Type == StructureKind.OldChest)
                {
                    return true;
                }
            }
        }

        x = 0;
        return false;
    }

    private static ChestState Held(JourneyWorlds worlds, int x, int y)
    {
        worlds.World.Chunks.TryGetDelta(Chunk2D.ToChunkCoord(x), Chunk2D.ToChunkCoord(y), out ChunkDelta? delta).Should().BeTrue();
        delta!.Contents.TryGetChest(Chunk2D.ToLocalCoord(x), Chunk2D.ToLocalCoord(y), out ChestState? chest).Should().BeTrue();
        return chest!;
    }

    private static async Task<OpStatus> OpenAsync(JourneyWorlds worlds, int x, int y)
    {
        worlds.StandOn(x - 1, y);
        ValueTask<WorldMutationOutcome> open = worlds.World.Storage.SubmitChestOpenAsync(JourneyWorlds.Conn, x, y, open: true);
        Step(worlds, 2);
        return (await open.ConfigureAwait(true)).Status;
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
        worlds.World.OutpostPlaces!.TryGet(site.TileX, site.TileY, out OutpostPlace? place).Should().BeTrue();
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

        worlds.World.OutpostPlaces!.TryGet(site.TileX, site.TileY, out _).Should().BeFalse("who looks on finds no place (ADR-202 D11)");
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
            configure: d => d with { Economy = s_economy, Outposts = settings ?? s_settings, ChunkDeltaStore = _db.ChunkDeltas, WorldRows = _db.WorldRows })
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
}
