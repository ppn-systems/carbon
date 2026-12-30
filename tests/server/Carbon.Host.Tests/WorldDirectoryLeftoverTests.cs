// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Abstractions.World.Travel;
using Carbon.Application.World;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Characters;
using Carbon.Contracts.Maps.Building;
using Carbon.Economy;
using Carbon.Items.Containers;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Farming;
using Carbon.Maps.Worlds;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>World boss claims paid across worlds (ADR-102 D6) and the transfer save that fails with unsaved plots.</summary>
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
        using Fixture f = new();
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
        using Fixture f = new();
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
        using Fixture f = new();
        f.DefeatBossWithFighterAway();

        f.Clock.Now = f.Clock.Now.AddSeconds(301);
        f.Step(30);
        f.Enter(Fighter, "skyhaven");
        f.Step(3 * 30);

        f.Payments(Fighter).Should().Be(0);
    }

    private sealed class Fixture : IDisposable
    {
        private readonly CarbonDatabase _db = CarbonDatabase.CreateInMemory();
        private readonly RecordingOutboundSink _sink = new();
        private readonly WorldDirectory _directory;

        public Fixture()
        {
            string config = GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!;
            string Read(string file) => File.ReadAllText(Path.Combine(config, file));
            GameEconomy economy = GameEconomy.Load(ShippedDocuments.With(("world_boss.json", Read("world_boss.json"))));
            _directory = new WorldDirectory(WorldTemplateCatalog.LoadEmbedded(), template => TestWorld.Dependencies(template, _sink) with
            {
                CharacterStore = _db.Characters,
                FarmPlots = _db.FarmPlots,
                WorldRows = _db.WorldRows,
                Farming = FarmingRules.LoadFromJson(Read("farming.json")),
                FarmingOdds = FarmingRules.LoadOdds(Read("farming_odds.json")),
                Economy = economy,
                Entropy = TestGameplayEntropy.Create(5UL),
                Time = this.Clock,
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

        public ManualClock Clock { get; } = new(DateTimeOffset.UnixEpoch.AddSeconds((1000L * Period) - 660));

        public void Dispose() => _db.Dispose();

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
            // A record that waits here to be saved is newer than the stored one.
            CharacterRecord record = world.TryGetPendingCharacterSnapshot(this.Records[connection].Id, out CharacterRecord? waiting)
                ? waiting!
                : this.Records[connection];
            world.TryEnterWorld(connection, record with { WorldId = worldId, PositionX = at.X, PositionY = at.Y })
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
                while (overworld.BossSearching)
                {
                    this.Step(1);
                }

                this.Step(30);
            }

            float max = overworld.Simulation.Entities.GetHealth(overworld.BossFight.Entity).Max;
            overworld.LandBlowOnWorldBoss(Fighter, max * 0.2f);
            this.Step(1);
            this.Leave(Fighter, "overworld");
            overworld.LandBlowOnWorldBoss(Killer, overworld.Simulation.Entities.GetHealth(overworld.BossFight.Entity).Max);
            this.Step(30);
            this.Payments(Killer).Should().Be(1);
        }

        public (int X, int Y) PlantWheat(ulong connection)
        {
            AuthoritativeWorld overworld = this.World("overworld");
            (int sx, int sy) = SpawnTile(overworld);
            overworld.Chunks.LayTile(sx, sy + 2, new MapTile(BiomeKind.LushPlains, 0.5f, 0.5f, 0.5f, false, 0));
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
            WorldTransferOutcome outcome = await _directory.JourneyAsync(connection, "skyhaven", bx, by).ConfigureAwait(false);
            outcome.Status.Should().Be(OpStatus.Ok);
        }

        private static (int X, int Y) SpawnTile(AuthoritativeWorld world) =>
            ((int)MathF.Floor(world.DefaultSpawnWorldPosition.X / 32f), (int)MathF.Floor(world.DefaultSpawnWorldPosition.Y / 32f));
    }
}
