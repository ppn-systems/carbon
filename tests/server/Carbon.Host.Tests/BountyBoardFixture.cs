// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Abstractions.World.Commerce.Trading;
using Carbon.Application.Bounties;
using Carbon.Application.World;
using Carbon.Application.World.Core.Spatial;
using Carbon.Application.World.Entropy;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Characters;
using Carbon.Contracts.Maps.Building;
using Carbon.Economy;
using Carbon.Items.Containers;
using Carbon.Primitives.Random;
using Carbon.Testing;
using FluentAssertions;

namespace Carbon.Host.Tests;

/// <summary>A world with a bounty board next to one hero.</summary>
internal sealed class BountyBoardFixture : IDisposable
{
    private const ulong Connection = 9UL;

    // The contracts are rolled per character, day and turn. With the constant key below, this hero's first one on
    // day 1 is a kill contract that pays gold and a ticket, and no diamonds.
    private static readonly Guid s_heroId = new("00000067-0000-0000-0000-000000000000");

    private readonly CarbonDatabase _database = CarbonDatabase.CreateInMemory();
    private readonly AuthoritativeWorld _world;
    private readonly int _tileX;
    private readonly int _tileY;

    public BountyBoardFixture(bool fullBag = false, GameEconomy? economy = null, Guid? heroId = null, TimeProvider? time = null)
    {
        this.HeroId = heroId ?? s_heroId;
        GameplayEntropy entropy = new(GameplayKey.FromBytes([1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16]), bootSalt: 1UL, tickRate: 30);
        _world = TestWorld.Create(this.Sink, d => (d with
        {
            Economy = economy,
            Entropy = TestGameplayEntropy.Create(1UL),
            WorldRows = _database.WorldRows,
            Time = time ?? d.Time,
        }).WithBounties(_database.Bounties, entropy, BountyBoardPolicy.Default));
        this.Service = _world.Shared.Bounties!.Service;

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

    public AuthoritativeWorld World => _world;

    public BountyService Service { get; }

    public RecordingSink Sink { get; } = new();

    public GroundLootBook Loot => _world.LyingLoot;

    public void Dispose() => _database.Dispose();

    public PlayerState Hero
    {
        get
        {
            _world.Players.TryGetByConnection(Connection, out PlayerState? hunter).Should().BeTrue();
            return hunter!;
        }
    }

    /// <summary>Sends a request; a change waits for a tick.</summary>
    public Task<WorldBountyOutcome> Send(WorldAsks.Bounty action, byte slot = 0) =>
        _world.Bounties.AskBountyAsync(Connection, action, slot, _tileX, _tileY).AsTask();

    /// <summary>Sends a request and ticks the world until it is answered.</summary>
    public Task<WorldBountyOutcome> ActAsync(WorldAsks.Bounty action, byte slot = 0) =>
        BountyRequests.AnswerAsync(_world, new ValueTask<WorldBountyOutcome>(this.Send(action, slot)));

    public void Step() => _world.StepFixedTick();

    public void Kill(ushort archetypeId) => _world.BountyKills.OnMonsterKilledLocked(this.Hero, archetypeId);

    /// <summary>Kills the hero by the server's own death path.</summary>
    public void Die() => WorldProbe.Kill(_world, this.Hero);
}
