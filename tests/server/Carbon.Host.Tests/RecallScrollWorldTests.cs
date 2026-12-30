// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World;
using Carbon.Application.World;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps.Travel;
using Carbon.Economy.Loot;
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
        (WorldDirectory directory, AuthoritativeWorld world, PlayerState hero, RecordingOutboundSink sink) = await EnterAsync().ConfigureAwait(true);
        WorldProbe.Parts(world).SaveHolds.Hold(hero.SourceCharacter.Id);

        Read(directory, sink);

        hero.Inventory.GetSlot(0).Should().Be(new ItemSlot(Scroll, 1));
        sink.Journeys.Should().Equal((Conn, JourneyPhase.Refused, JourneyKind.Recall, JourneyStop.Unavailable, 0U));
    }

    [Fact]
    public async Task JourneyThatSucceeds_SpendsTheScroll()
    {
        (WorldDirectory directory, AuthoritativeWorld world, PlayerState hero, RecordingOutboundSink sink) = await EnterAsync().ConfigureAwait(true);
        world.SetHomeRecallCallback(static _ => Task.FromResult(new WorldTransferOutcome(OpStatus.Ok)));

        Read(directory, sink);

        hero.Inventory.CountItem(Scroll).Should().Be(0);
        sink.Journeys.Select(static j => j.Phase).Should().Equal(JourneyPhase.Begun, JourneyPhase.Departed);
    }

    [Fact]
    public async Task JourneyRefusedAfterTheTick_GivesTheScrollBack()
    {
        (WorldDirectory directory, AuthoritativeWorld world, PlayerState hero, RecordingOutboundSink sink) = await EnterAsync().ConfigureAwait(true);
        world.SetHomeRecallCallback(static _ => Task.FromResult(WorldTransferOutcome.Failed(OpStatus.Conflict)));

        Read(directory, sink);

        hero.Inventory.CountItem(Scroll).Should().Be(1);
        sink.Journeys[^1].Should().Be((Conn, JourneyPhase.Broken, JourneyKind.Recall, JourneyStop.Unavailable, 0U));
    }

    [Fact]
    public async Task JourneyThatThrows_GivesTheScrollBack()
    {
        (WorldDirectory directory, AuthoritativeWorld world, PlayerState hero, RecordingOutboundSink sink) = await EnterAsync().ConfigureAwait(true);
        world.SetHomeRecallCallback(static _ => Task.FromException<WorldTransferOutcome>(new InvalidOperationException("no road")));

        Read(directory, sink);

        hero.Inventory.CountItem(Scroll).Should().Be(1);
        sink.Journeys[^1].Should().Be((Conn, JourneyPhase.Broken, JourneyKind.Recall, JourneyStop.Unavailable, 0U));
    }

    [Fact]
    public async Task JourneyRefusedWithAFullBag_LeavesTheScrollAtTheFeetAsTheirs()
    {
        (WorldDirectory directory, AuthoritativeWorld world, PlayerState hero, RecordingOutboundSink sink) = await EnterAsync().ConfigureAwait(true);
        uint sword = ItemRules.LoadShippedDefaults().ItemCatalog.ResolveId("iron_sword");
        world.SetHomeRecallCallback(_ =>
        {
            for (int slot = 0; slot < PlayerInventoryLayout.BagLimit; slot++)
            {
                hero.Inventory.SetSlot(slot, new ItemSlot(sword, 1, InstanceId: (ulong)slot + 1UL, Durability: 10f));
            }

            return Task.FromResult(WorldTransferOutcome.Failed(OpStatus.Conflict));
        });

        Read(directory, sink);

        GroundDrop dropped = world.LyingLoot.Entries.Should().ContainSingle(e => e.Item.ItemId == Scroll).Subject;
        dropped.OwnerCharacterId.Should().Be(hero.SourceCharacter.Id);
        sink.Journeys[^1].Should().Be((Conn, JourneyPhase.Broken, JourneyKind.Recall, JourneyStop.Unavailable, 0U));
    }

    // The preparation runs its five seconds; the last ticks send what the journey's end staged.
    private static void Read(WorldDirectory directory, RecordingOutboundSink sink)
    {
        sink.Journeys.Clear();
        directory.EnqueueAttackInput(Conn, 0UL, Vector2.Zero, 0);
        for (int tick = 0; tick < (5 * TestWorld.TickRate) + 3; tick++)
        {
            directory.StepFixedTick();
        }
    }

    private static async Task<(WorldDirectory Directory, AuthoritativeWorld World, PlayerState Hero, RecordingOutboundSink Sink)> EnterAsync()
    {
        RecordingOutboundSink sink = new();
        WorldDirectory directory = new(WorldTemplateCatalog.LoadEmbedded(), template => TestWorld.Dependencies(template, sink));
        await directory.InitializeAllFromStoreAsync().ConfigureAwait(true);
        InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
        bag.SetSlot(0, new ItemSlot(Scroll, 1));
        CharacterRecord record = new(
            Guid.NewGuid(), Guid.NewGuid(), "Reader", 1, default, 0f, 0f, 100f, 100f, 0, InventoryBinaryCodec.Serialize(bag),
            ManualClock.DefaultStart, WorldId: "overworld");
        directory.TryEnterWorld(Conn, record).Status.Should().Be(OpStatus.Ok);
        AuthoritativeWorld world = directory.ResolveForConnection(Conn);
        world.Players.TryGetByConnection(Conn, out PlayerState? hero).Should().BeTrue();
        return (directory, world, hero!, sink);
    }
}
