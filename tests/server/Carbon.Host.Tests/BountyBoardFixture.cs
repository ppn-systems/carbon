// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Reflection;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World.Commerce;
using Carbon.Application.Bounties;
using Carbon.Application.World;
using Carbon.Application.World.Entropy;
using Carbon.Application.World.Players;
using Carbon.Items.Catalog;
using Carbon.Maps.Building.Structures;
using Carbon.Primitives.Random;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items;
using Carbon.Economy;
using Carbon.Infrastructure.Persistence.InMemory;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using FluentAssertions;
using NSubstitute;
using RecordingOutboundSink = Carbon.Host.Tests.AuthoritativeWorldMultiplayerTests.RecordingOutboundSink;

namespace Carbon.Host.Tests;

/// <summary>A world with a bounty board next to one hero.</summary>
internal sealed class BountyBoardFixture
{
    private const ulong Connection = 9UL;

    // The contracts are rolled per character, day and turn. With the constant key below, this hero's first one on
    // day 1 is a kill contract that pays a ticket.
    private static readonly Guid s_heroId = new("0000000e-0000-0000-0000-000000000000");

    private readonly AuthoritativeWorld _world;
    private readonly int _tileX;
    private readonly int _tileY;

    public BountyBoardFixture(bool fullBag = false, GameEconomy? economy = null, Guid? heroId = null)
    {
        this.HeroId = heroId ?? s_heroId;
        this.Service = new BountyService(
            new GameplayEntropy(GameplayKey.FromBytes([1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16]), bootSalt: 1UL, tickRate: 30),
            new InMemoryBountyStore());
        _world = new AuthoritativeWorld(
            1337UL,
            32f,
            0.0008f,
            30,
            Substitute.For<IChunkDeltaStore>(),
            Substitute.For<ICharacterStore>(),
            this.Sink,
            economy: economy,
            entropy: TestGameplayEntropy.Create(1UL));
        _world.BountyCoordinator.SetBountyService(this.Service);

        Vector2 spawn = _world.DefaultSpawnWorldPosition;
        InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
        for (int i = 0; fullBag && i < PlayerInventoryLayout.BagLimit; i++)
        {
            bag.SetSlot(i, new ItemSlot(362U, 1));
        }

        CharacterRecord hero = new(
            this.HeroId, Guid.NewGuid(), "Hunter", 1, default, spawn.X, spawn.Y, 100f, 100f, 0,
            InventoryBinaryCodec.Serialize(bag), DateTimeOffset.UnixEpoch,
            Flags: CharacterTraits.StarterLoadoutGranted);
        _world.TryEnterWorld(Connection, hero).Status.Should().Be(OpStatus.Ok);
        _tileX = (int)MathF.Floor(spawn.X / 32f) + 1;
        _tileY = (int)MathF.Floor(spawn.Y / 32f);
        _world.Chunks.Buildings.ForcePlaceStructure(_tileX, _tileY, StructureKind.BountyBoard);
    }

    public Guid HeroId { get; }

    public BountyService Service { get; }

    public RecordingOutboundSink Sink { get; } = new();

    public Carbon.Application.World.Loot.GroundLootService Loot => _world.GroundLoot;

    public PlayerState Hero
    {
        get
        {
            _world.Players.TryGetByConnection(Connection, out PlayerState? hunter).Should().BeTrue();
            return hunter!;
        }
    }

    /// <summary>Sends a request; a change waits for a tick.</summary>
    public Task<WorldBountyOutcome> Send(BountyActionKind action, byte slot = 0) =>
        _world.Bounties.SubmitBountyActionAsync(Connection, action, slot, _tileX, _tileY).AsTask();

    /// <summary>Sends a request and ticks the world until it is answered.</summary>
    public Task<WorldBountyOutcome> ActAsync(BountyActionKind action, byte slot = 0) =>
        BountyRequests.AnswerAsync(_world, new ValueTask<WorldBountyOutcome>(this.Send(action, slot)));

    public void Step() => _world.StepFixedTick();

    public void Kill(ushort archetypeId, int dayNumber) => _world.BountyCoordinator.OnMonsterKilledLocked(this.Hero, archetypeId, dayNumber);

    /// <summary>Kills the hero by the server's own death path.</summary>
    public void Die()
    {
        lock (typeof(AuthoritativeWorld).GetField("_gate", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(_world)!)
        {
            _ = typeof(AuthoritativeWorld).GetMethod("KillPlayerLocked", BindingFlags.Instance | BindingFlags.NonPublic)!
                .Invoke(_world, [this.Hero, 0UL, _world.DefaultSpawnWorldPosition, DeathCause.Unknown]);
        }
    }
}
