// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Abstractions.Persistence;
using Carbon.Application.World;
using Carbon.Contracts.Common;
using Carbon.Economy;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Testing;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;

namespace Carbon.Host.Tests;

/// <summary>A request of the bag, once warm, allocates nothing; a change of the held slot the 80 bytes of its new session record.</summary>
public sealed class BagRequestAllocationTests(ITestOutputHelper output)
{
    private const ulong Connection = 7101UL;
    private const int Iterations = 200;
    private const int Warmup = 2000;

    [Fact]
    public void BagRequests_SteadyState_AllocateNoMoreThanTheirBudget()
    {
        GameEconomy economy = GameEconomy.LoadFromDirectory(GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!);
        InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
        uint log = economy.ItemRules.ItemCatalog.ResolveId("wood_log");
        bag.SetSlot(9, new ItemSlot(log, 40));
        bag.SetSlot(10, new ItemSlot(economy.ItemRules.ItemCatalog.ResolveId("stone_chunk"), 5));
        ManualClock clock = new(ManualClock.DefaultStart);
        RecordingOutboundSink sink = new();
        AuthoritativeWorld world = TestWorld.Create(sink, d => d with { Economy = economy, Time = clock });
        Vector2 spawn = world.DefaultSpawnWorldPosition;
        world.TryEnterWorld(Connection, new CharacterRecord(
            new Guid("00000000-0000-0000-0000-000000000001"), new Guid("00000000-0000-0000-0000-000000000002"), "Counter", 500UL, default,
            spawn.X, spawn.Y, 100f, 100f, 0, InventoryBinaryCodec.Serialize(bag), clock.Now)).Status.Should().Be(OpStatus.Ok);
        for (int i = 0; i < TestWorld.TickRate; i++)
        {
            clock.Advance(TestWorld.TickStep);
            world.StepFixedTick();
        }

        Measure("select", 80 * Iterations, i => world.TrySelectHotbarSlot(Connection, (byte)(i & 1)));
        Measure("move", 0, i => world.TryMoveInventorySlot(Connection, (ushort)((i & 1) == 0 ? 9 : 30), (ushort)((i & 1) == 0 ? 30 : 9)));
        Measure("split", 0, i => world.TrySplitInventorySlot(Connection, (ushort)((i & 1) == 0 ? 9 : 31), (ushort)((i & 1) == 0 ? 31 : 9), 1));
        Measure("sort", 0, _ => world.TrySortInventory(Connection));

        void Measure(string name, long budget, Func<int, OpStatus> request)
        {
            AllocationResult result = AllocationProbe.Measure(Iterations, Warmup, i =>
            {
                _ = request(i);
                WorldProbe.Outbound(world).Pending.Clear();
            });
            output.WriteLine($"{name}: {result}");
            result.Bytes.Should().BeLessThanOrEqualTo(budget, $"{name}: {result}");
        }
    }
}
