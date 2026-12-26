// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Admin;
using Carbon.Application.World;
using Carbon.Application.World.Construction;
using Carbon.Application.World.Fishing;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Contracts.Common;
using Carbon.Economy;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Simulation.World;
using Carbon.Host.Tests.ScriptedRun;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>
/// The bag is marked for the save when something went into it, and not when nothing did: building material, the catch
/// and admin gifts. The other paying services have the same pair beside their own tests.
/// </summary>
public sealed class BagSaveMarkTests
{
    private const ulong ConnectionId = 7UL;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BuildingMaterial_MarksTheBag_OnlyWhenItGoesIn(bool fullBag)
    {
        ItemRules rules = ItemRules.LoadShippedDefaults();
        WorldSimulation simulation = new();
        OutboundTickBuffer outbound = new();
        ConstructionService construction = new(
            new ChunkWorld2D(new ProceduralWorldGenerator(42UL), 32f, 0.0008f), StructureCatalog.LoadEmbedded(), (_, _) => false,
            simulation, 32f, TestTables.Of(rules), outbound, [], (_, _) => (0, 1), (_, _) => { });
        Marks marks = new();
        // The player has no body in the source's world, so what does not fit is not dropped anywhere.
        PlayerMaterialSource source = new(construction, new WorldSimulation(), null!, new BagReplicator(outbound), marks, null!, null!);
        PlayerState player = Player(simulation);
        if (fullBag)
        {
            Fill(player.Inventory);
        }

        source.Bind(player);
        source.Add("wood_plank", 3);

        marks.Inventory.Should().Be(fullBag ? 0 : 1);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Catch_MarksTheBag_OnlyWhenTheBagChanged(bool changed)
    {
        Marks marks = new();
        CatchBag catches = new(null!, null!, null!, null!, new BagReplicator(new OutboundTickBuffer()), marks, null!, 30);
        PlayerState player = Player(new WorldSimulation());
        ItemSlot[] before = player.Inventory.Slots.ToArray();
        if (changed)
        {
            player.Inventory.SetSlot(0, new ItemSlot(StarterGameCatalog.WoodLog, 1));
        }

        catches.CommitLocked(player, before);

        marks.Inventory.Should().Be(changed ? 1 : 0);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AdminGift_MarksTheBag_OnlyWhenItGoesIn(bool fullBag)
    {
        AuthoritativeWorld world = TestWorld.Create(new RecordingOutboundSink(), d => d with
        {
            WorldSeed = 0UL,
            Economy = GameEconomy.LoadFromDirectory(GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!),
        });
        InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
        if (fullBag)
        {
            Fill(bag);
        }

        CharacterRecord record = new(
            Guid.NewGuid(), Guid.NewGuid(), "Gifted", 100UL, default, world.DefaultSpawnWorldPosition.X,
            world.DefaultSpawnWorldPosition.Y, 100f, 100f, 0, InventoryBinaryCodec.Serialize(bag), ManualClock.DefaultStart,
            Flags: CharacterTraits.StarterLoadoutGranted);
        world.TryEnterWorld(ConnectionId, record).Status.Should().Be(OpStatus.Ok);
        world.StepFixedTick();
        PlayerState player = ScriptStage.State(world, ConnectionId);
        player.IsInventoryDirty = false;

        ValueTask<WorldAdminOutcome> pending = world.SubmitAdminActionAsync(
            new WorldAdminRequest(WorldAdminActionKind.GiveItem, ConnectionId, StringArg0: "wood_plank", IntArg0: 3));
        world.StepFixedTick();

        (await pending.ConfigureAwait(true)).Status.Should().Be(OpStatus.Ok);
        player.IsInventoryDirty.Should().Be(!fullBag);
    }

    private static void Fill(InventoryContainer bag)
    {
        for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
        {
            bag.SetSlot(i, new ItemSlot(StarterGameCatalog.WoodLog, 99));
        }
    }

    private static PlayerState Player(WorldSimulation simulation)
    {
        ConnectedPlayerSession session = new(ConnectionId, Guid.NewGuid(), Guid.NewGuid(), "Builder", 900UL, 0, 0);
        CharacterRecord character = new(
            session.CharacterId, session.AccountId, "Builder", 1, default, 0f, 0f, 100f, 100f, 0, [], DateTimeOffset.UnixEpoch);
        return new PlayerState(
            session, simulation.SpawnNetworkEntity(900UL, Vector2.Zero, 7f), character,
            new InventoryContainer(PlayerInventoryLayout.TotalCapacity));
    }

    private sealed class Marks : ICharacterChanges
    {
        public int Inventory { get; private set; }

        public void MarkDirty(PlayerState state, bool inventoryChanged = true) => this.Inventory += inventoryChanged ? 1 : 0;

        public void MarkExchanged(PlayerState state)
        {
        }
    }
}
