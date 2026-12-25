// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Admin;
using Carbon.Application.World;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps;
using Carbon.Economy.Currency;
using Carbon.Economy;
using Carbon.Infrastructure.Persistence.InMemory;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Farming;
using Carbon.Maps.Worlds;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>World boss claims paid across worlds (ADR-102 D6) and the transfer save that fails with unsaved plots.</summary>
[Collection(PacketRegistryTestGroup.Name)]
public sealed class WorldDirectoryLeftoverTests
{
    private const ulong Killer = 1UL;
    private const ulong Fighter = 2UL;
    private const int Period = 7200;

    [Theory]
    [InlineData("skyhaven")]
    [InlineData("overworld")]
    [InlineData("caverns")]
    public void BossClaim_OfAPlayerInAnotherWorld_IsPaidOnce(string worldId)
    {
        Fixture f = new();
        f.DefeatBossWithFighterAway();

        f.Enter(Fighter, worldId);
        f.Step(3 * 30);
        f.Payments(Fighter).Should().Be(1);

        // Moving on in the tick that paid pays nothing more.
        f.Leave(Fighter, worldId);
        f.Enter(Fighter, worldId == "skyhaven" ? "overworld" : "skyhaven");
        f.Step(3 * 30);
        f.Payments(Fighter).Should().Be(1);
    }

    [Theory]
    [InlineData("tower")]
    [InlineData("rift")]
    [InlineData("warfield")]
    public void BossClaim_OfAPlayerInAnArena_WaitsUntilTheyLeaveHoweverLong(string worldId)
    {
        Fixture f = new();
        f.DefeatBossWithFighterAway();
        f.Enter(Fighter, worldId);

        for (int i = 0; i < 4; i++)
        {
            f.Step(30);
            f.Clock.Now = f.Clock.Now.AddSeconds(200);
        }

        f.Step(30);
        f.Payments(Fighter).Should().Be(0);

        f.Leave(Fighter, worldId);
        f.Enter(Fighter, "skyhaven");
        f.Step(3 * 30);
        f.Payments(Fighter).Should().Be(1);
    }

    [Fact]
    public void BossClaim_RunsOutOnlyWhileOffline()
    {
        Fixture f = new();
        f.DefeatBossWithFighterAway();

        f.Clock.Now = f.Clock.Now.AddSeconds(301);
        f.Step(30);
        f.Enter(Fighter, "skyhaven");
        f.Step(3 * 30);

        f.Payments(Fighter).Should().Be(0);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task TransferSave_ThatFails_NeverSavesTheCharacterAheadOfItsPlots(bool retried)
    {
        Fixture f = new();
        AuthoritativeWorld town = f.World("skyhaven");
        Guid id = f.Records[Killer].Id;
        (int x, int y) = f.PlantWheat(Killer);
        f.Plots.Fails = true;

        Func<Task> leave = async () => await f.TravelToTownAsync(Killer).ConfigureAwait(false);
        await leave.Should().ThrowAsync<Exception>().ConfigureAwait(true);

        // Whatever the world they are in now flushes, a crash here finds neither the plot nor the bag saved.
        await town.FlushDirtyPersistenceAsync().ConfigureAwait(true);
        town.TryGetPendingCharacterSnapshot(id, out _).Should().BeTrue("they are still to be saved");
        f.Saved.Should().NotContain(c => c.Id == id);
        f.Plots.Rows.Should().BeEmpty();
        town.IsBagLocked(Killer).Should().BeTrue("nothing moves to a place saved apart");

        if (!retried)
        {
            return;
        }

        f.Plots.Fails = false;
        await f.World("overworld").FlushDirtyPersistenceAsync().ConfigureAwait(true);

        f.Plots.Rows.Should().ContainKey((x, y));
        f.Plots.Commits[^1].Characters.Should().ContainSingle(c => c.Id == id && c.WorldId == "skyhaven");
        town.IsBagLocked(Killer).Should().BeFalse();
        await town.FlushDirtyPersistenceAsync().ConfigureAwait(true);
        f.Saved.Should().Contain(c => c.Id == id, "their own world saves them again");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task OneDirectoryFlush_AfterAFailedTransferSave_StoresTheOtherWorldsRecordLast(bool loggedOut)
    {
        Fixture f = new();
        AuthoritativeWorld town = f.World("skyhaven");
        Guid id = f.Records[Killer].Id;
        _ = f.PlantWheat(Killer);
        f.Plots.Fails = true;
        Func<Task> leave = async () => await f.TravelToTownAsync(Killer).ConfigureAwait(false);
        await leave.Should().ThrowAsync<Exception>().ConfigureAwait(true);

        f.Player("skyhaven", Killer).Wallet.TryCredit(CurrencyKind.Gold, 77L, CurrencyReason.WorldBoss, 1UL).IsOk.Should().BeTrue();
        town.MarkPlayerDirtyForTransfer(Killer);
        if (loggedOut)
        {
            f.Leave(Killer, "skyhaven");
        }

        f.Plots.Fails = false;
        await f.FlushAllAsync().ConfigureAwait(true);

        f.Plots.Commits.Should().ContainSingle().Which.Characters.Should().ContainSingle(c => c.Id == id && c.Gold == 0L);
        f.Saved.Where(c => c.Id == id).Should().ContainSingle().Which.Gold.Should().Be(77L);
        f.CommitsWhenSaved.Should().Equal([1], "the owed record is stored before the newer one");
    }

    [Fact]
    public async Task EverySave_TellsTheObserverHowItEnded()
    {
        Fixture f = new();
        List<bool> endings = [];
        IFlushObserver observer = Substitute.For<IFlushObserver>();
        observer.When(o => o.FlushCompleted(Arg.Any<TimeSpan>(), Arg.Any<bool>())).Do(call => endings.Add(call.ArgAt<bool>(1)));
        f.Directory.FlushObserver = observer;
        _ = f.PlantWheat(Killer);
        f.Plots.Fails = true;

        Func<Task> save = f.FlushAllAsync;
        await save.Should().ThrowAsync<Exception>().ConfigureAwait(true);
        f.Plots.Fails = false;
        await f.FlushAllAsync().ConfigureAwait(true);

        endings.Should().Equal(false, true);
    }

    [Fact]
    public async Task Death_OfACharacterAnotherWorldStillOwes_DropsNoGold()
    {
        Fixture f = new();
        _ = f.PlantWheat(Killer);
        f.Plots.Fails = true;
        Func<Task> leave = async () => await f.TravelToTownAsync(Killer).ConfigureAwait(false);
        await leave.Should().ThrowAsync<Exception>().ConfigureAwait(true);
        PlayerState state = f.Player("skyhaven", Killer);
        state.Wallet.TryCredit(CurrencyKind.Gold, 500L, CurrencyReason.WorldBoss, 1UL).IsOk.Should().BeTrue();

        ValueTask<WorldAdminOutcome> kill = f.World("skyhaven").SubmitAdminActionAsync(
            new WorldAdminRequest(WorldAdminActionKind.KillTarget, ActorConnectionId: Killer, TargetConnectionId: Killer));
        f.Step(1);
        _ = await kill.ConfigureAwait(true);

        state.IsDead.Should().BeTrue();
        state.Wallet.Gold.Should().Be(500L);
    }

    private sealed class Fixture
    {
        private readonly AuthoritativeWorldMultiplayerTests.RecordingOutboundSink _sink = new();
        private readonly WorldDirectory _directory;

        public Fixture()
        {
            string config = GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!;
            string Read(string file) => File.ReadAllText(Path.Combine(config, file));
            GameEconomy economy = GameEconomy.Load(
                Read("items.json"), Read("recipes.json"), Read("economy.json"), Read("crafting_fees.json"), Read("loot.json"), Read("enhancement.json"), Read("repair.json"),
                worldBossJson: Read("world_boss.json"));
            ICharacterStore characters = Substitute.For<ICharacterStore>();
            characters.When(s => s.SaveBatchAsync(Arg.Any<IReadOnlyList<CharacterRecord>>(), Arg.Any<CancellationToken>()))
                .Do(call =>
                {
                    this.Saved.AddRange(call.Arg<IReadOnlyList<CharacterRecord>>());
                    this.CommitsWhenSaved.Add(this.Plots.Commits.Count);
                });
            _directory = new WorldDirectory(WorldTemplateCatalog.LoadEmbedded(), template => new AuthoritativeWorldDependencies
            {
                RiftStore = new InMemoryRiftStore(),
                WorldId = template.WorldId,
                WorldKind = template.WorldKind,
                GeneratorKind = template.GeneratorKind,
                WorldSeed = template.WorldSeed,
                TileSize = template.TileSize,
                Frequency = template.Frequency,
                TickRate = 30,
                ChunkDeltaStore = Substitute.For<IChunkDeltaStore>(),
                CharacterStore = characters,
                FarmPlots = this.Plots,
                Farming = FarmingRules.LoadFromJson(Read("farming.json")),
                FarmingOdds = FarmingRules.LoadOdds(Read("farming_odds.json")),
                Economy = economy,
                Entropy = TestGameplayEntropy.Create(5UL),
                Time = this.Clock,
                OutboundSink = _sink,
            });

            InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
            bag.SetSlot(0, new ItemSlot(economy.ItemRules.ItemCatalog.ResolveId("wheat_seed"), 4));
            bag.SetSlot(5, new ItemSlot(economy.ItemRules.ItemCatalog.ResolveId("wood_log"), 99));
            foreach (ulong connection in (ulong[])[Killer, Fighter])
            {
                this.Records[connection] = new CharacterRecord(
                    Guid.NewGuid(),
                    Guid.NewGuid(),
                    $"Left{connection}",
                    Power: 100UL,
                    Look: default,
                    PositionX: 0f,
                    PositionY: 0f,
                    CurrentHealth: 100f,
                    MaxHealth: 100f,
                    SelectedHotbarSlot: 0,
                    InventoryBlob: InventoryBinaryCodec.Serialize(bag),
                    UpdatedAtUtc: DateTimeOffset.UnixEpoch,
                    Flags: CharacterTraits.StarterLoadoutGranted);
            }
        }

        public WorldBossFixture.TurnClock Clock { get; } = new(DateTimeOffset.UnixEpoch.AddSeconds((1000L * Period) - 660));

        public MemoryFarmPlotStore Plots { get; } = new();

        public List<CharacterRecord> Saved { get; } = [];

        public List<int> CommitsWhenSaved { get; } = [];

        public Dictionary<ulong, CharacterRecord> Records { get; } = [];

        public WorldDirectory Directory => _directory;

        public Task FlushAllAsync() => _directory.FlushDirtyPersistenceAsync();

        public PlayerState Player(string worldId, ulong connection)
        {
            this.World(worldId).Players.TryGetByConnection(connection, out PlayerState? state).Should().BeTrue();
            return state!;
        }

        public AuthoritativeWorld World(string worldId)
        {
            _directory.TryGetWorld(worldId, out AuthoritativeWorld? world).Should().BeTrue();
            return world!;
        }

        public void Enter(ulong connection, string worldId)
        {
            AuthoritativeWorld world = this.World(worldId);
            Vector2 at = world.DefaultSpawnWorldPosition;
            world.TryEnterWorld(connection, this.Records[connection] with { WorldId = worldId, PositionX = at.X, PositionY = at.Y })
                .Status.Should().Be(OpStatus.Ok);
        }

        public void Leave(ulong connection, string worldId) => this.World(worldId).LeaveWorld(connection).Should().BeTrue();

        public void Step(int ticks)
        {
            for (int i = 0; i < ticks; i++)
            {
                _directory.StepFixedTick();
            }
        }

        public int Payments(ulong connection) => _sink.WalletSyncs.Count(s => s.ConnectionId == connection && s.Gold > 0L);

        // Both fight the boss; the second has left when it falls.
        public void DefeatBossWithFighterAway()
        {
            this.Enter(Killer, "overworld");
            this.Enter(Fighter, "overworld");
            AuthoritativeWorld overworld = this.World("overworld");
            foreach (int seconds in (int[])[-600, 0])
            {
                this.Clock.Now = DateTimeOffset.UnixEpoch.AddSeconds((1000L * Period) + seconds);
                this.Step(30);
                while (overworld.WorldBoss.WorldBossSearching)
                {
                    this.Step(1);
                }

                this.Step(30);
            }

            float max = overworld.Simulation.Entities.GetHealth(overworld.WorldBoss.WorldBossEntity).Max;
            overworld.LandBlowOnWorldBoss(Fighter, max * 0.2f);
            this.Step(1);
            this.Leave(Fighter, "overworld");
            overworld.LandBlowOnWorldBoss(Killer, overworld.Simulation.Entities.GetHealth(overworld.WorldBoss.WorldBossEntity).Max);
            this.Step(30);
            this.Payments(Killer).Should().Be(1);
        }

        public (int X, int Y) PlantWheat(ulong connection)
        {
            AuthoritativeWorld overworld = this.World("overworld");
            (int sx, int sy) = SpawnTile(overworld);
            overworld.Chunks.SetTileAtWorld(sx, sy + 2, new MapTile(BiomeKind.LushPlains, 0.5f, 0.5f, 0.5f, false, 0));
            _directory.TryEnterWorld(connection, this.Records[connection] with
            {
                WorldId = "overworld",
                PositionX = (sx + 0.5f) * 32f,
                PositionY = (sy + 0.5f) * 32f,
            }).Status.Should().Be(OpStatus.Ok);
            this.Step(1);
            overworld.TryPlaceStructure(connection, sx, sy + 2, StructureKind.FarmPlot).Status.Should().Be(OpStatus.Ok);
            this.Step(300);
            _ = overworld.TrySelectHotbarSlot(connection, 0);
            overworld.TryFarmAction(connection, FarmActionKind.Plant, sx, sy + 2).Should().Be(OpStatus.Ok);
            return (sx, sy + 2);
        }

        // The balloon beside the Overworld spawn.
        public async Task TravelToTownAsync(ulong connection)
        {
            AuthoritativeWorld overworld = this.World("overworld");
            (int bx, int by) = OverworldBalloon.WalkTo(overworld, connection);
            WorldTransferOutcome outcome = await _directory.SubmitPortalInteractAsync(connection, "skyhaven", bx, by).ConfigureAwait(false);
            outcome.Status.Should().Be(OpStatus.Ok);
        }

        private static (int X, int Y) SpawnTile(AuthoritativeWorld world) =>
            ((int)MathF.Floor(world.DefaultSpawnWorldPosition.X / 32f), (int)MathF.Floor(world.DefaultSpawnWorldPosition.Y / 32f));
    }
}
