// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Application.World;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Maps.Worlds;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>ADR-204 D3: when a hero may be left for another.</summary>
public sealed class HeroLeavingWorldTests
{
    private const ulong Owner = 9601UL;
    private const ulong Friend = 9602UL;

    private readonly WorldDirectory _directory = CreateDirectory();

    [Fact]
    public void Leave_AloneAndAtPeace_TakesTheHeroOutOfTheWorld()
    {
        this.EnterHousehold(Owner, "skyhaven");

        _directory.LeaveForAnotherHero(Owner).Should().Be(OpStatus.Ok);

        _directory.LeaveForAnotherHero(Owner).Should().Be(OpStatus.NotFound, "nobody is playing any more");
    }

    [Fact]
    public void Leave_WhoIsNotOfTheHousehold_IsForbidden()
    {
        this.Enter(Owner, Guid.NewGuid(), "skyhaven");

        _directory.LeaveForAnotherHero(Owner).Should().Be(OpStatus.Forbidden);
    }

    [Theory]
    [InlineData("skyhaven")]
    [InlineData("overworld")]
    public void Leave_WhileSomebodyElseIsInAWorld_IsForbidden(string where)
    {
        this.EnterHousehold(Owner, "skyhaven");
        this.Enter(Friend, Guid.NewGuid(), where);

        _directory.LeaveForAnotherHero(Owner).Should().Be(OpStatus.Forbidden);
    }

    [Fact]
    public void Leave_InAFight_IsRefused()
    {
        this.EnterHousehold(Owner, "overworld");
        AuthoritativeWorld world = _directory.ResolveForConnection(Owner);
        _directory.StepFixedTick();
        world.Players.TryGetByConnection(Owner, out PlayerState? state).Should().BeTrue();
        state!.LastCombatDamageTick = _directory.CurrentTick;

        _directory.LeaveForAnotherHero(Owner).Should().Be(OpStatus.Conflict);
    }

    [Fact]
    public async Task Leave_InTheTower_IsRefused()
    {
        using TowerWorldFixture tower = new();
        TowerWorldFixture.Climber climber = tower.Join();
        tower.Directory.Worlds[0].Shared.Household.Join(tower.State(climber).SourceCharacter.Id);
        await tower.EnterAsync(climber).ConfigureAwait(true);
        tower.WorldOf(climber).IsTowerWorld.Should().BeTrue();

        tower.Directory.LeaveForAnotherHero(climber.Connection).Should().Be(OpStatus.OutOfRange);
    }

    private void EnterHousehold(ulong connection, string worldId)
    {
        Guid hero = Guid.NewGuid();
        _directory.Worlds[0].Shared.Household.Join(hero);
        this.Enter(connection, hero, worldId);
    }

    private void Enter(ulong connection, Guid hero, string worldId)
    {
        _ = _directory.TryGetWorld(worldId, out AuthoritativeWorld? world);
        Vector2 spawn = world!.DefaultSpawnWorldPosition;
        CharacterRecord record = new(
            hero, Guid.NewGuid(), $"Hero{connection}", 1, default, spawn.X, spawn.Y, 100f, 100f, 0,
            InventoryBinaryCodec.Serialize(new InventoryContainer(PlayerInventoryLayout.TotalCapacity)), DateTimeOffset.UnixEpoch,
            WorldId: worldId);
        _directory.TryEnterWorld(connection, record).Status.Should().Be(OpStatus.Ok);
    }

    private static WorldDirectory CreateDirectory()
    {
        IChunkDeltaStore chunks = Substitute.For<IChunkDeltaStore>();
        ICharacterStore characters = Substitute.For<ICharacterStore>();
        return new WorldDirectory(WorldTemplateCatalog.LoadEmbedded(), template => TestWorld.Dependencies(template, new RecordingOutboundSink()) with
        {
            ChunkDeltaStore = chunks,
            CharacterStore = characters,
            WorldRows = new InMemoryWorldRowsStore(characters: characters, chunks: chunks),
        });
    }
}
