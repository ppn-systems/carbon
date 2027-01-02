// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Commerce;
using Carbon.Application.World.SeaPlaces;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Identity.Characters;
using Carbon.Creatures.Components;
using Carbon.Economy;
using Carbon.Economy.Currency;
using Carbon.Economy.Loot;
using Carbon.Maps.Building.Storage;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Landmarks.Places;
using Carbon.Maps.Streaming;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>A wreck in a real world: its guards, its chest and the two hours between fills (ADR-211 D3, D4).</summary>
public sealed class SeaPlaceWorldTests : IDisposable
{
    private const ulong Conn = JourneyWorlds.Conn;
    private const int Second = 30;
    private const int TileSize = 32;

    private static readonly GameEconomy s_economy =
        GameEconomy.LoadFromDirectory(GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!);

    private readonly CarbonDatabase _db = CarbonDatabase.CreateInMemory();
    private readonly Carbon.Application.Data.Stores.World.ChunkDeltaStore _deltas;
    private readonly ManualClock _time = new();

    public SeaPlaceWorldTests() => _deltas = _db.ChunkDeltas;

    public void Dispose() => _db.Dispose();

    [Fact]
    public async Task PlayerComingNear_RaisesThreeToFiveGuardsOneAChampion_AndLeavingTakesThemAway()
    {
        (JourneyWorlds worlds, SeaSites sites, PlaceSite site) = await this.ArriveAsync().ConfigureAwait(true);
        SeaPlace place = Place(worlds, site);

        place.Left.Should().BeInRange(3, 5);
        place.Guards.Count.Should().Be(place.Left - 1);
        worlds.World.Simulation.Entities.GetComponent<MonsterComponent>(place.Champion).Rank.Should().Be(MonsterRank.Champion);
        int left = place.Left;

        worlds.StandOn(site.TileX - 80, site.TileY);
        Step(worlds, Second * 2);
        place.Guards.Should().BeEmpty();
        place.Champion.Should().Be(Entity.Null);

        StandClear(worlds, site);
        Step(worlds, Second * 2);
        place.Left.Should().Be(left, "nobody fell");
        place.Guards.Count.Should().Be(left - 1);
        sites.ChestTile(in site).Should().NotBe((site.TileX, site.TileY));
    }

    [Fact]
    public async Task Chest_IsShutWhileOneGuardLives_AndAnyoneOpensItOnceAllFell()
    {
        (JourneyWorlds worlds, SeaSites sites, PlaceSite site) = await this.ArriveAsync().ConfigureAwait(true);
        SeaPlace place = Place(worlds, site);
        (int x, int y) = sites.ChestTile(in site);
        (await OpenAsync(worlds, x, y).ConfigureAwait(true)).Should().Be(OpStatus.Conflict);

        foreach (Entity guard in place.Guards.ToArray())
        {
            Kill(worlds, guard);
        }

        Step(worlds, 2);
        (await OpenAsync(worlds, x, y).ConfigureAwait(true)).Should().Be(OpStatus.Conflict, "the champion lives");

        Kill(worlds, place.Champion);
        Step(worlds, 2);
        Held(worlds, x, y).IsEmpty.Should().BeFalse();

        // Who never fought comes first.
        CharacterRecord record = new(
            Guid.NewGuid(), Guid.NewGuid(), "Late", 1, new CharacterLook(1, 0, []), (x - 1.5f) * TileSize, (y + 0.5f) * TileSize, 100f, 100f,
            0, [], ManualClock.DefaultStart, WorldId: "overworld");
        worlds.Directory.TryEnterWorld(Conn + 1UL, record).Status.Should().Be(OpStatus.Ok);
        ValueTask<WorldMutationOutcome> open = worlds.World.Storage.SubmitChestOpenAsync(Conn + 1UL, x, y, open: true);
        Step(worlds, 2);
        (await open.ConfigureAwait(true)).Status.Should().Be(OpStatus.Ok);
    }

    [Fact]
    public async Task Chest_Emptied_FillsAgainOnlyAfterTwoHoursAndANewFall()
    {
        (JourneyWorlds worlds, SeaSites sites, PlaceSite site) = await this.ArriveAsync().ConfigureAwait(true);
        SeaPlace place = Place(worlds, site);
        (int x, int y) = sites.ChestTile(in site);
        FellAll(worlds, place);
        await EmptyAsync(worlds, x, y).ConfigureAwait(true);
        Held(worlds, x, y).IsEmpty.Should().BeTrue();

        _time.Advance(TimeSpan.FromHours(2) - TimeSpan.FromSeconds(1));
        StandClear(worlds, site);
        Step(worlds, Second * 2);
        place.Guards.Should().BeEmpty("the two hours are not over");
        Held(worlds, x, y).IsEmpty.Should().BeTrue();

        _time.Advance(TimeSpan.FromSeconds(1));
        Step(worlds, Second * 2);
        place.Left.Should().BeInRange(3, 5, "the guards are back");
        Held(worlds, x, y).IsEmpty.Should().BeTrue("they have to fall first");
        (await OpenAsync(worlds, x, y).ConfigureAwait(true)).Should().Be(OpStatus.Conflict);

        FellAll(worlds, place);
        Held(worlds, x, y).IsEmpty.Should().BeFalse();
    }

    [Fact]
    public async Task Chest_WithSomethingLeft_IsLetAlone()
    {
        (JourneyWorlds worlds, SeaSites sites, PlaceSite site) = await this.ArriveAsync().ConfigureAwait(true);
        SeaPlace place = Place(worlds, site);
        (int x, int y) = sites.ChestTile(in site);
        FellAll(worlds, place);
        StoredItemSlot[] held = Held(worlds, x, y).Slots.ToArray();

        _time.Advance(TimeSpan.FromHours(3));
        StandClear(worlds, site);
        Step(worlds, Second * 2);
        FellAll(worlds, place);

        Held(worlds, x, y).Slots.ToArray().Should().Equal(held);
    }

    [Fact]
    public async Task Chest_AfterARestart_HoldsTheSame_AndItsGuardsStayDownUntilTheTwoHoursAreOver()
    {
        (JourneyWorlds worlds, SeaSites sites, PlaceSite site) = await this.ArriveAsync().ConfigureAwait(true);
        (int x, int y) = sites.ChestTile(in site);
        FellAll(worlds, Place(worlds, site));
        ChestState filled = Held(worlds, x, y);
        await worlds.World.FlushDirtyPersistenceAsync().ConfigureAwait(true);

        (JourneyWorlds later, _, _) = await this.ArriveAsync().ConfigureAwait(true);
        ChestState kept = Held(later, x, y);
        kept.FilledAtUnixMs.Should().Be(filled.FilledAtUnixMs);
        kept.Slots.ToArray().Should().Equal(filled.Slots.ToArray());
        Place(later, site).Guards.Should().BeEmpty();
        (await OpenAsync(later, x, y).ConfigureAwait(true)).Should().Be(OpStatus.Ok);

        _time.Advance(TimeSpan.FromHours(2));
        StandClear(later, site);
        Step(later, Second * 2);
        Place(later, site).Left.Should().BeInRange(3, 5);
    }

    [Fact]
    public async Task Gold_OfTheChest_IsSharedOnceBetweenTwoThere()
    {
        (JourneyWorlds worlds, _, PlaceSite site) = await this.ArriveAsync().ConfigureAwait(true);
        CharacterRecord record = new(
            Guid.NewGuid(), Guid.NewGuid(), "Friend", 1, new CharacterLook(1, 0, []), (site.TileX - 8) * TileSize, site.TileY * TileSize,
            100f, 100f, 0, [], ManualClock.DefaultStart, WorldId: "overworld");
        worlds.Directory.TryEnterWorld(Conn + 1UL, record).Status.Should().Be(OpStatus.Ok);

        SeaPlace place = Place(worlds, site);
        worlds.StandOn(site.TileX + 8, site.TileY);
        FellAll(worlds, place);
        Step(worlds, Second);

        GroundDrop[] piles = [.. worlds.World.LyingLoot.Entries.Where(drop => drop.CreditReason == CurrencyReason.Treasure)];
        piles.Should().HaveCount(2);
        piles.Max(pile => pile.CurrencyAmount).Should().BeInRange(1, piles.Min(pile => pile.CurrencyAmount) + 1);
    }

    [Fact]
    public async Task Quest_OfASeaChest_CountsOnOpeningAFilledOne_OncePerFilling()
    {
        (JourneyWorlds worlds, SeaSites sites, PlaceSite site) = await this.ArriveAsync().ConfigureAwait(true);
        SeaPlace place = Place(worlds, site);
        (int x, int y) = sites.ChestTile(in site);
        worlds.Hero.Quest = QuestWorldFixture.QuestAt("far_chest");

        (await OpenAsync(worlds, x, y).ConfigureAwait(true)).Should().Be(OpStatus.Conflict);
        FellAll(worlds, place);
        worlds.Hero.Quest.Progress.Should().Be(0L, "beating the guards is not opening the chest");
        (await OpenAsync(worlds, x, y).ConfigureAwait(true)).Should().Be(OpStatus.Ok);
        worlds.Hero.Quest.Progress.Should().Be(1L);

        worlds.Hero.Quest = QuestWorldFixture.QuestAt("far_chest");
        (await OpenAsync(worlds, x, y).ConfigureAwait(true)).Should().Be(OpStatus.Ok);
        worlds.Hero.Quest.Progress.Should().Be(0L, "the same filling counted already");

        await EmptyAsync(worlds, x, y).ConfigureAwait(true);
        _time.Advance(TimeSpan.FromHours(2));
        StandClear(worlds, site);
        Step(worlds, Second * 2);
        FellAll(worlds, place);
        (await OpenAsync(worlds, x, y).ConfigureAwait(true)).Should().Be(OpStatus.Ok);

        worlds.Hero.Quest.Progress.Should().Be(1L, "a new filling counts again");
    }

    [Fact]
    public async Task Quest_OfASeaChest_StillCountsAFillingOpenedBeforeTheQuestWasTaken()
    {
        (JourneyWorlds worlds, SeaSites sites, PlaceSite site) = await this.ArriveAsync().ConfigureAwait(true);
        (int x, int y) = sites.ChestTile(in site);
        worlds.Hero.Quest = QuestWorldFixture.QuestAt("far_chest", accepted: false);
        FellAll(worlds, Place(worlds, site));
        (await OpenAsync(worlds, x, y).ConfigureAwait(true)).Should().Be(OpStatus.Ok);

        worlds.Hero.Quest = QuestWorldFixture.QuestAt("far_chest");
        (await OpenAsync(worlds, x, y).ConfigureAwait(true)).Should().Be(OpStatus.Ok);

        worlds.Hero.Quest.Progress.Should().Be(1L);
    }

    private static SeaPlace Place(JourneyWorlds worlds, PlaceSite site)
    {
        worlds.World.SeaWatches!.TryGet(site.TileX, site.TileY, out SeaPlace? place).Should().BeTrue();
        return place!;
    }

    // Beyond what a guard notices, near enough to raise them.
    private static void StandClear(JourneyWorlds worlds, PlaceSite site) => worlds.StandOn(site.TileX - 30, site.TileY);

    private static void FellAll(JourneyWorlds worlds, SeaPlace place)
    {
        foreach (Entity guard in place.Guards.Append(place.Champion).ToArray())
        {
            Kill(worlds, guard);
        }

        Step(worlds, 2);
        place.Left.Should().Be(0);
    }

    private static void Kill(JourneyWorlds worlds, Entity monster)
    {
        ref HealthComponent health = ref worlds.World.Simulation.Entities.GetHealth(monster);
        health = health with { Current = 0f };
    }

    // The traveller is kept alive: these tests are not about breath.
    private static void Step(JourneyWorlds worlds, int ticks)
    {
        for (int i = 0; i < ticks; i++)
        {
            ref HealthComponent health = ref worlds.World.Simulation.Entities.GetHealth(worlds.Hero.Entity);
            health = health with { Current = health.Max };
            worlds.Directory.StepFixedTick();
        }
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
        ValueTask<WorldMutationOutcome> open = worlds.World.Storage.SubmitChestOpenAsync(Conn, x, y, open: true);
        Step(worlds, 2);
        return (await open.ConfigureAwait(true)).Status;
    }

    private static async Task EmptyAsync(JourneyWorlds worlds, int x, int y)
    {
        (await OpenAsync(worlds, x, y).ConfigureAwait(true)).Should().Be(OpStatus.Ok);
        StoredItemSlot[] held = Held(worlds, x, y).Slots.ToArray();
        for (int i = 0; i < held.Length; i++)
        {
            if (held[i].IsEmpty)
            {
                continue;
            }

            ValueTask<WorldMutationOutcome> take = worlds.World.Storage.SubmitChestTransferAsync(
                Conn,
                x,
                y,
                (byte)i,
                new SlotTransfer(Take: true, BagSlot: (ushort)(10 + i), Quantity: (ushort)held[i].Quantity, ExpectedItemId: held[i].ItemId));
            Step(worlds, 2);
            (await take.ConfigureAwait(true)).Status.Should().Be(OpStatus.Ok);
        }
    }

    // A world of the same seed and the same stored chunks, with the traveller come near the nearest wreck.
    private async Task<(JourneyWorlds Worlds, SeaSites Sites, PlaceSite Site)> ArriveAsync()
    {
        JourneyWorlds worlds = await JourneyWorlds.StartAsync(
            configure: d => d with { Economy = s_economy, Time = _time, ChunkDeltaStore = _deltas, CharacterStore = _db.Characters, WorldRows = _db.WorldRows })
            .ConfigureAwait(true);
        SeaSites sites = ((IPlaceWorld)worlds.World.Chunks.Generator).Places.OfType<SeaSites>().First(kind => kind.Kind == PlaceKind.Shipwreck);
        sites.TryFindNearest(0, 0, 3, out PlaceSite site).Should().BeTrue();
        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                _ = worlds.World.Chunks.Chunks.GetOrCreate(Chunk2D.ToChunkCoord(site.TileX) + dx, Chunk2D.ToChunkCoord(site.TileY) + dy);
            }
        }

        StandClear(worlds, site);
        Step(worlds, Second * 2);
        return (worlds, sites, site);
    }
}
