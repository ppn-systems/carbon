// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Reflection;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World.Commerce;
using Carbon.Application.Bounties;
using Carbon.Application.World;
using Carbon.Application.World.Bounties;
using Carbon.Application.World.Loot;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items;
using Carbon.Infrastructure.Persistence.InMemory;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Maps.Building.Structures;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>A bounty reward goes into bag slots only, and what has no room stays its owner's.</summary>
[Collection(PacketRegistryTestGroup.Name)]
public sealed class BountyTicketRoomTests
{
    private const ulong Connection = 9701UL;

    [Fact]
    public async Task BountyTickets_WithAFullBag_NeverFillTheWornSlots_AndLieThereForTheirOwner()
    {
        AuthoritativeWorld world = new(
            1337UL, 32f, 0.0008f, 30, Substitute.For<IChunkDeltaStore>(), Substitute.For<ICharacterStore>(),
            new AuthoritativeWorldMultiplayerTests.RecordingOutboundSink(), entropy: TestGameplayEntropy.Create(1UL));
        WorldBountyCoordinator bounties = (WorldBountyCoordinator)world.Bounties;
        bounties.SetBountyService(new BountyService(
            TestGameplayEntropy.Create(1UL),
            new InMemoryBountyStore()));
        InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
        for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
        {
            bag.SetSlot(i, new ItemSlot(362U, 1));
        }

        GroundLootService loot = (GroundLootService)typeof(AuthoritativeWorld)
            .GetField("_groundLoot", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(world)!;
        Guid heroId = Guid.NewGuid();
        Vector2 spawn = world.DefaultSpawnWorldPosition;
        world.TryEnterWorld(Connection, new CharacterRecord(
            heroId, Guid.NewGuid(), "Hunter", 1, default, spawn.X, spawn.Y, 100f, 100f, 0,
            InventoryBinaryCodec.Serialize(bag), DateTimeOffset.UnixEpoch,
            Flags: CharacterTraits.StarterLoadoutGranted)).Status.Should().Be(OpStatus.Ok);
        world.Players.TryGetByConnection(Connection, out PlayerState? hero).Should().BeTrue();
        int x = (int)MathF.Floor(spawn.X / 32f) + 1;
        int y = (int)MathF.Floor(spawn.Y / 32f);
        world.Chunks.Buildings.ForcePlaceStructure(x, y, StructureKind.BountyBoard);
        ValueTask<WorldBountyOutcome> ActAsync(BountyActionKind action, byte slot = 0) =>
            world.Bounties.SubmitBountyActionAsync(Connection, action, slot, x, y);

        for (byte slot = 0; slot < BountyService.DailySlotCount && loot.Count == 0; slot++)
        {
            WorldBountyOutcome accepted = await ActAsync(BountyActionKind.Accept, slot);
            BountyContractEntry contract = accepted.Entries[slot];
            for (int i = 0; i < contract.RequiredCount; i++)
            {
                bounties.OnMonsterKilledLocked(hero!, contract.TargetId, accepted.DayNumber);
            }

            // A delivery contract is not finished by kills; it is given up instead.
            if ((await ActAsync(BountyActionKind.Claim, slot)).Status != OpStatus.Ok)
            {
                _ = await ActAsync(BountyActionKind.Abandon, slot);
            }
        }

        loot.Count.Should().BePositive("one of the eight contracts pays an item");
        loot.Entries.Should().OnlyContain(e => e.OwnerCharacterId == heroId && e.ProtectedUntilTick > 0UL);
        hero!.Inventory.Slots[PlayerInventoryLayout.BagLimit..].ToArray().Should().OnlyContain(s => s.IsEmpty);
    }
}
