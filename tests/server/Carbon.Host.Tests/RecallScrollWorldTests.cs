// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Reflection;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World;
using Carbon.Application.World;
using Carbon.Application.World.Loot;
using Carbon.Application.World.Persistence;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Maps.Worlds;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>The recall scroll pays for a journey, not for a try.</summary>
public sealed class RecallScrollWorldTests
{
    private const ulong Conn = 77UL;
    private const uint Scroll = 362U;

    [Fact]
    public async Task ReadWhileTheRecordIsHeld_TheScrollStaysInTheBag()
    {
        (WorldDirectory directory, AuthoritativeWorld world, PlayerState hero) = await EnterAsync().ConfigureAwait(true);
        ((CharacterPersistenceService)Field(world, "_persistence")).Hold(hero.SourceCharacter.Id);

        Read(directory);

        hero.Inventory.GetSlot(0).Should().Be(new ItemSlot(Scroll, 1));
    }

    [Fact]
    public async Task JourneyRefusedAfterTheTick_GivesTheScrollBack()
    {
        (WorldDirectory directory, AuthoritativeWorld world, PlayerState hero) = await EnterAsync().ConfigureAwait(true);
        world.SetHomeRecallCallback(static _ => Task.FromResult(WorldTransferOutcome.Failed(OpStatus.Conflict)));

        Read(directory);

        hero.Inventory.CountItem(Scroll).Should().Be(1);
    }

    [Fact]
    public async Task JourneyThatThrows_GivesTheScrollBack()
    {
        (WorldDirectory directory, AuthoritativeWorld world, PlayerState hero) = await EnterAsync().ConfigureAwait(true);
        world.SetHomeRecallCallback(static _ => Task.FromException<WorldTransferOutcome>(new InvalidOperationException("no road")));

        Read(directory);

        hero.Inventory.CountItem(Scroll).Should().Be(1);
    }

    [Fact]
    public async Task JourneyRefusedWithAFullBag_LeavesTheScrollAtTheFeetAsTheirs()
    {
        (WorldDirectory directory, AuthoritativeWorld world, PlayerState hero) = await EnterAsync().ConfigureAwait(true);
        uint sword = ItemRules.LoadShippedDefaults().ItemCatalog.ResolveId("iron_sword");
        world.SetHomeRecallCallback(_ =>
        {
            for (int slot = 0; slot < PlayerInventoryLayout.BagLimit; slot++)
            {
                hero.Inventory.SetSlot(slot, new ItemSlot(sword, 1, InstanceId: (ulong)slot + 1UL, Durability: 10f));
            }

            return Task.FromResult(WorldTransferOutcome.Failed(OpStatus.Conflict));
        });

        Read(directory);

        GroundLootEntry dropped = world.GroundLoot.Entries.Should().ContainSingle(e => e.Item.ItemId == Scroll).Subject;
        dropped.OwnerCharacterId.Should().Be(hero.SourceCharacter.Id);
    }

    private static void Read(WorldDirectory directory)
    {
        directory.EnqueueAttackInput(Conn, 0UL, Vector2.Zero, 0);
        directory.StepFixedTick();
    }

    private static object Field(AuthoritativeWorld world, string name) =>
        typeof(AuthoritativeWorld).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(world)!;

    private static async Task<(WorldDirectory Directory, AuthoritativeWorld World, PlayerState Hero)> EnterAsync()
    {
        WorldDirectory directory = new(WorldTemplateCatalog.LoadEmbedded(), template => TestWorld.Dependencies(template, new NullOutboundSink()));
        await directory.InitializeAllFromStoreAsync().ConfigureAwait(true);
        InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
        bag.SetSlot(0, new ItemSlot(Scroll, 1));
        CharacterRecord record = new(
            Guid.NewGuid(), Guid.NewGuid(), "Reader", 1, default, 0f, 0f, 100f, 100f, 0, InventoryBinaryCodec.Serialize(bag),
            ManualClock.DefaultStart, WorldId: "overworld");
        directory.TryEnterWorld(Conn, record).Status.Should().Be(OpStatus.Ok);
        AuthoritativeWorld world = directory.ResolveForConnection(Conn);
        world.Players.TryGetByConnection(Conn, out PlayerState? hero).Should().BeTrue();
        return (directory, world, hero!);
    }
}
