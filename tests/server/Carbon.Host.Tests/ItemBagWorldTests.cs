// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items.Bags;
using Carbon.Abstractions.World.Snapshots.Combat;
using Carbon.Application.World.Players;
using Carbon.Abstractions.Configuration;
using Carbon.Contracts.Config.Documents.C2S;
using Carbon.Contracts.Config.Documents.S2C;
using Carbon.Runtime.Configuration;
using Carbon.Items.Containers;
using Carbon.Runtime.Composition.Steps;
using Carbon.Economy;
using Carbon.Items.Definitions;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>A bag opened from the hand in a world, and the bags a floor of the tower pays (ADR-230).</summary>
public sealed class ItemBagWorldTests
{
    // The slot in hand of a character that has just joined.
    private const int Hand = 2;

    [Fact]
    public void APress_OpensOneBag_AndItsContentsTakeItsPlace()
    {
        using TowerWorldFixture f = new();
        TowerWorldFixture.Climber hero = f.Join();
        PlayerState state = Holding(f, hero, "tower_bag_4", count: 2);
        int before = Things(state);

        Press(f, hero);
        f.Town.StepFixedTick();

        Count(state, "tower_bag_4").Should().Be(1);
        (Things(state) - (before - 1)).Should().BeInRange(3, 6, "three draws, each a stack of one or two things or more");
    }

    [Fact]
    public void AnOpening_TellsItsContentsOnce_AfterTheyAreInTheBag()
    {
        using TowerWorldFixture f = new();
        TowerWorldFixture.Climber hero = f.Join();
        PlayerState state = Holding(f, hero, "tower_bag_4", count: 2);
        f.Town.StepFixedTick();
        bool inTheBag = false;
        f.Sink.BagOpeningSent = drops => inTheBag = drops.All(drop => Count(state, drop.ItemId) >= drop.Count);

        Press(f, hero);
        f.Town.StepFixedTick();
        f.Town.StepFixedTick();

        (ulong connection, ushort bag, ItemBagDropWire[] drops, ushort[] passing) = f.Sink.BagOpenings.Should().ContainSingle().Subject;
        connection.Should().Be(hero.Connection);
        bag.Should().Be((ushort)Id("tower_bag_4"));
        drops.Should().NotBeEmpty();
        inTheBag.Should().BeTrue("the contents are in the bag when the event is sent");
        passing.Should().HaveCountLessThanOrEqualTo(8).And.OnlyHaveUniqueItems().And.NotIntersectWith(drops.Select(static d => d.ItemId));
    }

    [Fact]
    public void TwoPressesInOneTick_OpenOne()
    {
        using TowerWorldFixture f = new();
        TowerWorldFixture.Climber hero = f.Join();
        PlayerState state = Holding(f, hero, "gem_bag_1", count: 5);

        Press(f, hero);
        Press(f, hero);
        f.Town.StepFixedTick();
        f.Town.StepFixedTick();

        Count(state, "gem_bag_1").Should().Be(4);
    }

    [Theory]
    [InlineData(2, 2, 2, 0)] // two places for three draws, the slot in hand still taken
    [InlineData(1, 2, 0, 1)] // the last bag frees its slot: the third place
    public void WithoutRoomForTheLargestDraw_TheBagStays_AndNothingIsGiven(int held, int free, int left, int opened)
    {
        using TowerWorldFixture f = new();
        TowerWorldFixture.Climber hero = f.Join();
        PlayerState state = Holding(f, hero, "tower_bag_4", held);
        PaymentPicture.LeaveFree(state, free);
        state.Inventory.SetSlot(Hand, new ItemSlot(Id("tower_bag_4"), held));
        int before = Things(state);

        Press(f, hero);
        f.Town.StepFixedTick();

        Count(state, "tower_bag_4").Should().Be(opened == 0 ? left : 0);
        f.Sink.BagOpenings.Should().HaveCount(opened);
        if (opened == 0)
        {
            Things(state).Should().Be(before);
        }
        else
        {
            Things(state).Should().BeGreaterThan(before - 1);
        }
    }

    [Fact]
    public void APressThenADisconnect_NeitherLosesTheBagNorGivesTwice()
    {
        using TowerWorldFixture f = new();
        TowerWorldFixture.Climber hero = f.Join();
        PlayerState state = Holding(f, hero, "gem_bag_2", count: 1);
        int before = Things(state);

        Press(f, hero);
        f.Directory.LeaveWorld(hero.Connection).Should().BeTrue();
        f.Town.StepFixedTick();
        CharacterRecord saved = f.Town.Newest(hero.Record);
        f.Directory.TryEnterWorld(hero.Connection, saved).Status.Should().Be(OpStatus.Ok);
        f.Town.StepFixedTick();
        PlayerState back = f.State(hero);

        // Either the bag is still closed, or its one gem is there in its place.
        Things(back).Should().Be(before);
        (Count(back, "gem_bag_2") + back.Inventory.Slots.ToArray().Count(static s => !s.IsEmpty && IsGemOfLevelTwo(s.ItemId)))
            .Should().Be(1);
    }

    [Fact]
    public async Task ATenthFloor_PaysItsBagAndItsGemBag()
    {
        using TowerWorldFixture f = new();
        TowerWorldFixture.Climber hero = f.Join();
        await f.PassedAsync(hero, 9);
        await f.EnterAsync(hero, 6);
        for (int floor = 6; floor < 10; floor++)
        {
            f.ClimbOneFloor();
        }

        f.ClearWave();
        TowerStatusSnapshot paid = await f.PaidAsync(hero, 10);

        paid.Items!.Select(static item => ((uint)item.ItemId, (int)item.Count))
            .Should().Equal((Id("tower_bag_1"), 1), (Id("gem_bag_1"), 1));
    }

    [Fact]
    public async Task ConfigSync_NeverAdvertisesOrServesWhatABagHolds()
    {
        string configDir = GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!;
        GameConfigStore store = GameConfigStore.Load(configDir, ContentStep.ServerOnlyDocuments);

        using ConfigManifestChangedEvent manifest = store.CreateManifest();
        using FetchConfigDocuments asked = new() { ManifestVersion = manifest.ManifestVersion, Names = ["item_bags"] };
        ConfigRequestStatus status = await store.HandleFetchConfigDocumentsAsync(
            asked, static (_, _) => ValueTask.CompletedTask, default).ConfigureAwait(true);

        manifest.Documents.Select(static d => d.Name).Should().NotContain("item_bags");
        status.Should().Be(ConfigRequestStatus.UnknownName);
    }

    private static uint Id(string code) => TowerWorldFixture.Economy.Items.ResolveId(code);

    private static bool IsGemOfLevelTwo(uint id) => TowerWorldFixture.Economy.Items.TryGet(id, out ItemCatalogEntry? item) && item.BagPlaces == 0 && item.Code.EndsWith("_2", StringComparison.Ordinal);

    private static PlayerState Holding(TowerWorldFixture f, TowerWorldFixture.Climber hero, string bag, int count)
    {
        PlayerState state = f.State(hero);
        state.Inventory.SetSlot(Hand, new ItemSlot(Id(bag), count));
        return state;
    }

    private static void Press(TowerWorldFixture f, TowerWorldFixture.Climber hero) =>
        f.Town.EnqueueAttackInput(hero.Connection, 0UL, f.Position(hero), Hand).Should().Be(OpStatus.Ok);

    private static int Things(PlayerState state) => state.Inventory.Slots.ToArray().Sum(static s => s.IsEmpty ? 0 : s.Quantity);

    private static int Count(PlayerState state, string code) => Count(state, Id(code));

    private static int Count(PlayerState state, uint id) =>
        state.Inventory.Slots.ToArray().Sum(s => s.ItemId == id ? s.Quantity : 0);
}
