// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Snapshots.Entities;
using Carbon.Abstractions.World.Travel;
using Carbon.Application.World;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Maps.Building;
using Carbon.Economy;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Survival.Config;
using Carbon.Survival.Food;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>Those who know a player are told what that player does, and nobody else (ADR-135).</summary>
public sealed class PlayerActWorldTests
{
    private const float TileSize = 32f;
    private const ulong Actor = 9801UL;
    private const ulong Onlooker = 9802UL;
    private const ulong Stranger = 9803UL;

    [Fact]
    public void ASwingIntoTheAir_IsToldToThoseWhoKnowThePlayerAndToNobodyElse()
    {
        (AuthoritativeWorld world, RecordingOutboundSink sink, Vector2 spawn) = Arrange(new ItemSlot(StarterGameCatalog.IronSword, 1, 0UL, 200f));
        Enter(world, Stranger, "Stranger", spawn + new Vector2(8_000f, 0f), ItemSlot.Empty);
        world.StepFixedTick();

        Attack(world, spawn);

        sink.PlayerActs.Should().ContainSingle();
        sink.PlayerActs[0].Act.Should().Be(PlayerAct.Swing);
        sink.PlayerActs[0].ItemId.Should().Be((ushort)StarterGameCatalog.IronSword);
        sink.PlayerActs[0].AimX.Should().Be(spawn.X + 40f);
        sink.PlayerActs[0].Recipients.Should().Equal(Onlooker);
    }

    [Fact]
    public void AMeal_IsTold()
    {
        uint bread = ItemRules.LoadShippedDefaults().Items.All.ToArray().First(static item => item.Code == "bread").Id;
        (AuthoritativeWorld world, RecordingOutboundSink sink, Vector2 spawn) = Arrange(new ItemSlot(bread, 3));

        Attack(world, spawn);

        sink.PlayerActs.Should().ContainSingle().Which.Act.Should().Be(PlayerAct.Eat);
    }

    [Fact]
    public void ADrink_IsTold()
    {
        (AuthoritativeWorld world, RecordingOutboundSink sink, Vector2 spawn) = Arrange(new ItemSlot(StarterGameCatalog.ManaTonic, 3));

        Attack(world, spawn);

        sink.PlayerActs.Should().ContainSingle().Which.Act.Should().Be(PlayerAct.Drink);
    }

    [Fact]
    public void AHealingHerb_IsEatenRatherThanDrunk()
    {
        (AuthoritativeWorld world, RecordingOutboundSink sink, Vector2 spawn) = Arrange(new ItemSlot(StarterGameCatalog.BerryHerb, 3));

        Attack(world, spawn);

        sink.PlayerActs.Should().ContainSingle().Which.Act.Should().Be(PlayerAct.Eat);
    }

    [Fact]
    public async Task AHornThatStartsABattle_IsNoDrink()
    {
        using DefenceWorldFixture f = await DefenceWorldFixture.CreateAsync().ConfigureAwait(true);
        await f.EnterWithPostAsync().ConfigureAwait(true);
        await f.EnterAsync(DefenceWorldFixture.Conn + 1, horns: 0).ConfigureAwait(true);
        f.Sink.PlayerActs.Clear();

        f.Blow();

        f.Count(f.Horn).Should().Be(2, "the horn was blown");
        f.Sink.PlayerActs.Should().BeEmpty();
    }

    [Fact]
    public void ARecallScrollThatIsRead_IsNoDrink()
    {
        uint scroll = ItemRules.LoadShippedDefaults().Items.All.ToArray().First(static item => item.Code == "home_recall_scroll").Id;
        (AuthoritativeWorld world, RecordingOutboundSink sink, Vector2 spawn) = Arrange(new ItemSlot(scroll, 2));
        world.SetHomeRecallCallback(static _ => Task.FromResult(new WorldTransferOutcome(OpStatus.Ok)));

        Attack(world, spawn);
        for (int tick = 0; tick < JourneySteps.LongestTicks; tick++)
        {
            world.StepFixedTick();
        }

        sink.SlotChanges.Should().Contain(change => change.ConnectionId == Actor && change.Quantity == 1, "the scroll was read");
        sink.PlayerActs.Should().BeEmpty();
    }

    [Fact]
    public async Task ARefusedCommand_TellsNoAct()
    {
        (AuthoritativeWorld world, RecordingOutboundSink sink, Vector2 spawn) = Arrange(ItemSlot.Empty);
        (int x, int y) = TileOf(spawn);

        Task<WorldMutationOutcome> request = world.SubmitDemolishStructureAsync(Actor, x + 1, y).AsTask();
        world.StepFixedTick();

        (await request.ConfigureAwait(true)).Status.Should().NotBe(OpStatus.Ok);
        sink.PlayerActs.Should().BeEmpty();
    }

    [Fact]
    public async Task TheSameAct_IsNotToldAgainWhileTheFirstRuns()
    {
        (AuthoritativeWorld world, RecordingOutboundSink sink, Vector2 spawn) = Arrange(ItemSlot.Empty);
        (int x, int y) = TileOf(spawn);
        world.Chunks.Buildings.ForcePlaceStructure(x + 1, y, StructureKind.WoodDoor);

        await Toggle(world, x + 1, y).ConfigureAwait(true);
        await Toggle(world, x + 1, y).ConfigureAwait(true);

        sink.PlayerActs.Should().ContainSingle().Which.Act.Should().Be(PlayerAct.Reach);

        for (int i = 0; i < 30; i++)
        {
            world.StepFixedTick();
        }

        await Toggle(world, x + 1, y).ConfigureAwait(true);
        sink.PlayerActs.Should().HaveCount(2);
    }

    [Fact]
    public async Task AMassBuildingOfSixtyTiles_SentInTwoBatchesOnOneTick_TellsOneAct()
    {
        (AuthoritativeWorld world, RecordingOutboundSink sink, Vector2 spawn) = Arrange(
            new ItemSlot(StarterGameCatalog.WoodHammer, 1, 0UL, 120f),
            new ItemSlot(StarterGameCatalog.WoodLog, 99),
            new ItemSlot(StarterGameCatalog.WoodLog, 99));
        (int originX, int originY) = TileOf(spawn);
        (int X, int Y)[] tiles = [.. Enumerable.Range(0, 60).Select(i => (originX - 5 + (i % 10), originY - 3 + (i / 10)))];

        Task<WorldMutationOutcome> first = world.SubmitPlaceStructureBatchAsync(Actor, tiles[..30], StructureKind.WoodFloor).AsTask();
        Task<WorldMutationOutcome> second = world.SubmitPlaceStructureBatchAsync(Actor, tiles[30..], StructureKind.WoodFloor).AsTask();
        world.StepFixedTick();

        (await first.ConfigureAwait(true)).Status.Should().Be(OpStatus.Ok);
        (await second.ConfigureAwait(true)).Status.Should().Be(OpStatus.Ok);
        sink.BuildRefusals.Should().ContainSingle("what does not fit the queue is said").Which.Status.Should().Be(OpStatus.Conflict);
        sink.PlayerActs.Should().ContainSingle();
        sink.PlayerActs[0].Act.Should().Be(PlayerAct.Hammer);
        sink.PlayerActs[0].AimX.Should().Be((tiles[0].X + 0.5f) * TileSize);
    }

    [Fact]
    public async Task AStrokeAtATree_IsTold()
    {
        (int x, int y) = RegrowthWorldFixture.FindProp(static prop => prop.Destructibility.IsDestructible, outsideClearing: true);
        using RegrowthWorldFixture f = await RegrowthWorldFixture.CreateAsync(RegrowthWorldFixture.Rules(), x, y, ItemSlot.Empty).ConfigureAwait(true);
        Enter(f.World, Onlooker, "Onlooker", new Vector2(((x + 0.5f) * TileSize) + 40f, (y + 0.5f) * TileSize), ItemSlot.Empty);
        f.Step(3);

        Task<WorldMutationOutcome> request = f.World.SubmitHarvestPropAsync(RegrowthWorldFixture.Conn, x, y).AsTask();
        f.Step(1);

        (await request.ConfigureAwait(true)).Status.Should().Be(OpStatus.Ok);
        f.Sink.PlayerActs.Should().ContainSingle().Which.Act.Should().Be(PlayerAct.Swing);
    }

    [Fact]
    public void ABlowOnAMonster_IsToldOnceAndNotAgainByItsHit()
    {
        RecordingOutboundSink sink = new();
        AuthoritativeWorld world = CreateWorld(sink);
        EntitySpawnSnapshot? monster = null;
        for (int probeX = 1; probeX <= 6 && monster is null; probeX++)
        {
            Enter(world, Onlooker, "Onlooker", new Vector2(((probeX * 32) + 16) * TileSize, 16f * TileSize), ItemSlot.Empty);
            world.StepFixedTick();
            monster = sink.Spawns
                .Where(static spawn => spawn.ConnectionId == Onlooker && spawn.Snapshot.Kind == EntityKind.Monster)
                .Select(static spawn => (EntitySpawnSnapshot?)spawn.Snapshot)
                .FirstOrDefault();
        }

        monster.Should().NotBeNull("the wilderness holds monsters");
        Vector2 at = new(monster!.Value.PositionX, monster.Value.PositionY);
        Enter(world, Actor, "Actor", at + new Vector2(16f, 0f), new ItemSlot(StarterGameCatalog.IronSword, 1, 0UL, 200f));
        world.StepFixedTick();
        sink.PlayerActs.Clear();

        world.EnqueueAttackInput(Actor, monster.Value.NetworkId, at, 0).Should().Be(OpStatus.Ok);
        for (int i = 0; i < 8; i++)
        {
            world.StepFixedTick();
        }

        sink.CombatHits.Should().Contain(hit => hit.DefenderNetworkId == monster.Value.NetworkId && hit.Damage > 0f);
        sink.PlayerActs.Should().ContainSingle().Which.Act.Should().Be(PlayerAct.Swing);
    }

    private static (AuthoritativeWorld World, RecordingOutboundSink Sink, Vector2 Spawn) Arrange(params ItemSlot[] held)
    {
        RecordingOutboundSink sink = new();
        AuthoritativeWorld world = CreateWorld(sink);
        Vector2 spawn = world.DefaultSpawnWorldPosition;
        Enter(world, Actor, "Actor", spawn, held);
        Enter(world, Onlooker, "Onlooker", spawn + new Vector2(0f, TileSize * 6f), ItemSlot.Empty);
        for (int i = 0; i < 3; i++)
        {
            world.StepFixedTick();
        }

        return (world, sink, spawn);
    }

    private static AuthoritativeWorld CreateWorld(RecordingOutboundSink sink)
    {
        string configDir = GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!;
        NeedsConfig needs = NeedsConfig.LoadFromJson(File.ReadAllText(Path.Combine(configDir, "needs.json")));
        FoodCatalog foods = FoodCatalog.LoadFromJson(File.ReadAllText(Path.Combine(configDir, "food.json")), needs.FoodMax);
        return TestWorld.Create(sink, d => d with
        {
            TileSize = TileSize,
            TickRate = 30,
            NeedsConfig = needs,
            FoodCatalog = foods,
            Entropy = TestGameplayEntropy.Create(1337UL),
        });
    }

    private static void Enter(AuthoritativeWorld world, ulong connectionId, string name, Vector2 position, params ItemSlot[] held)
    {
        InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
        for (int i = 0; i < held.Length; i++)
        {
            if (!held[i].IsEmpty)
            {
                bag.SetSlot(i, held[i]);
            }
        }

        // Hurt, hungry and short of breath, so a meal, a herb and a drink all do something.
        CharacterRecord record = new(
            Guid.NewGuid(),
            Guid.NewGuid(),
            name,
            1,
            default,
            position.X,
            position.Y,
            50f,
            100f,
            SelectedHotbarSlot: 0,
            InventoryBinaryCodec.Serialize(bag),
            DateTimeOffset.UnixEpoch,
            CurrentStamina: 50f,
            NeedsFood: 20f);
        world.TryEnterWorld(connectionId, record).Status.Should().Be(OpStatus.Ok);
    }

    private static void Attack(AuthoritativeWorld world, Vector2 spawn)
    {
        world.EnqueueAttackInput(Actor, 0UL, spawn + new Vector2(40f, 0f), 0).Should().Be(OpStatus.Ok);
        world.StepFixedTick();
    }

    private static async Task Toggle(AuthoritativeWorld world, int x, int y)
    {
        Task<WorldMutationOutcome> request = world.SubmitToggleDoorAsync(Actor, x, y).AsTask();
        world.StepFixedTick();
        (await request.ConfigureAwait(true)).Status.Should().Be(OpStatus.Ok);
    }

    private static (int X, int Y) TileOf(Vector2 position) =>
        ((int)MathF.Floor(position.X / TileSize), (int)MathF.Floor(position.Y / TileSize));
}
