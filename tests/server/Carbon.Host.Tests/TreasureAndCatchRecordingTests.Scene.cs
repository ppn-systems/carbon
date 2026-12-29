// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World;
using Carbon.Application.World;
using Carbon.Application.World.Players;
using Carbon.Application.World.Treasure;
using Carbon.Contracts.Adventures.Fishing;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Characters;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Maps.Building;
using Carbon.Creatures;
using Carbon.Creatures.Scaling;
using Carbon.Creatures.Spawning;
using Carbon.Economy;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Weather;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Testing;
using Carbon.Items.Catalog;
using FluentAssertions;
using static Carbon.Testing.TestWorld;

namespace Carbon.Host.Tests;

public sealed partial class TreasureAndCatchRecordingTests
{
    /// <summary>One world, its player beside a pool, and everything written into one transcript.</summary>
    private sealed partial class Scene
    {
        // What a tick sends whatever fishing and treasure do, and would drown the rest.
        private static readonly string[] s_periodic =
            ["SendEntityDeltaBatchEvent", "SendPlayerStatsChangedEvent", "SendWorldEnvironment", "SendStaminaStatus", "SendPlayerOxygen"];

        private readonly StringBuilder _text;
        private readonly TranscriptSink _sink = new();
        private readonly ManualClock _clock = new();
        private readonly GameEconomy _economy;
        private readonly CreatureContent _creatures = TestCreatures.WithoutWanderers();
        private CharacterRecord _record;
        private readonly ulong _partnerNetworkId;
        private int _read;

        public Scene(StringBuilder text, bool rain = false, bool partner = false, bool fillBag = false, float mapChance = 0f)
        {
            _text = text;
            _economy = LoadEconomy(mapChance);
            WeatherRules? weather = rain ? WeatherRules.LoadFromJson("""
                {
                  "version": 1, "periodSeconds": 600, "clearPercent": 0, "rainPercent": 100, "thunderPercent": 0,
                  "rainFishingWaitMultiplier": 0.5, "rainMonsterDetectionMultiplier": 0.85,
                  "lightningMeanSeconds": 60, "lightningDamageFraction": 0.15, "lightningSpreadTiles": 0
                }
                """) : null;
            this.World = TestWorld.Create(_sink, d => d with
            {
                TickRate = TickRate,
                Time = _clock,
                Economy = _economy,
                Creatures = _creatures,
                TreasureStore = this.Store,
                Weather = weather,
                Entropy = TestGameplayEntropy.Create(292UL),
            });
            this.RodId = (ushort)_economy.ItemRules.ItemCatalog.ResolveId("wood_rod");
            this.StandX = (int)MathF.Floor(this.World.DefaultSpawnWorldPosition.X / 32f);
            this.StandY = (int)MathF.Floor(this.World.DefaultSpawnWorldPosition.Y / 32f);
            this.Stand = new Vector2((this.StandX + 0.5f) * 32f, (this.StandY + 0.5f) * 32f);
            for (int y = this.StandY - 2; y <= this.StandY + 3; y++)
            {
                for (int x = this.StandX - 2; x <= this.StandX + 8; x++)
                {
                    this.World.Chunks.LayTile(x, y, Ground(water: x >= this.StandX + 3 && y <= this.StandY + 1));
                }
            }

            InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
            bag.SetSlot(0, new ItemSlot(this.RodId, 1, InstanceId: 1, Durability: 60f));
            bag.SetSlot(1, new ItemSlot(_economy.ItemRules.ItemCatalog.ResolveId("old_treasure_map"), 3));
            if (fillBag)
            {
                uint wood = _economy.ItemRules.ItemCatalog.ResolveId("wood_log");
                for (int i = 2; i < PlayerInventoryLayout.BagLimit; i++)
                {
                    bag.SetSlot(i, new ItemSlot(wood, 99));
                }
            }

            _record = Character("Hero", this.Stand, bag);
            this.World.TryEnterWorld(Conn, _record).Status.Should().Be(OpStatus.Ok);
            this.World.RefreshPlayerVisibility(Conn);
            if (partner)
            {
                CharacterRecord other = Character("Partner", this.Stand + new Vector2(0f, 48f), new InventoryContainer(PlayerInventoryLayout.TotalCapacity));
                EnterWorldOutcome entered = this.World.TryEnterWorld(PartnerConn, other);
                entered.Status.Should().Be(OpStatus.Ok);
                this.World.RefreshPlayerVisibility(PartnerConn);
                this.World.Players.TryGetByConnection(PartnerConn, out PlayerState? state).Should().BeTrue();
                _partnerNetworkId = state!.Session.PlayerNetworkId;
            }

            this.Tick();
            _read = _sink.Text.Length;
        }

        public AuthoritativeWorld World { get; }

        public HuntStore Store { get; } = new();

        public Guid CharacterId => _record.Id;

        public ushort RodId { get; }

        public int StandX { get; }

        public int StandY { get; }

        public Vector2 Stand { get; }

        public Vector2 Position => this.World.Simulation.Entities.GetTransform(this.Hero.Entity).Position;

        public PlayerState Hero
        {
            get
            {
                this.World.Players.TryGetByConnection(Conn, out PlayerState? state).Should().BeTrue();
                return state!;
            }
        }

        public static MapTile Ground(bool water) =>
            new(water ? BiomeKind.ShallowWater : BiomeKind.LushPlains, water ? WaterDepth.ToElevation(0.02f) : 0.5f, 0.5f, 0.5f, false, 0);

        // A closed room with an open door to the east: the fisher stands under a roof and casts out of the door.
        public void BuildRoom()
        {
            for (int y = this.StandY - 1; y <= this.StandY + 1; y++)
            {
                for (int x = this.StandX - 1; x <= this.StandX + 1; x++)
                {
                    if (x != this.StandX || y != this.StandY)
                    {
                        this.World.Chunks.Buildings.ForcePlaceStructure(x, y, x == this.StandX + 1 && y == this.StandY ? StructureKind.WoodDoor : StructureKind.WoodWall);
                    }
                }
            }

            this.World.Chunks.Buildings.SetDoorState(this.StandX + 1, this.StandY, DoorState.Open, out _).Should().BeTrue();
        }

        public void Note(string what)
        {
            this.Drain();
            _text.Append("> ").Append(what).Append('\n');
        }

        public OpStatus Cast() => this.World.TryFishingCast(Conn, this.StandX + 3, this.StandY);

        public OpStatus Dig() => this.World.TryTreasureAction(Conn, WorldAsks.Treasure.Dig);

        public void Move(Vector2 position)
        {
            ref Transform2D transform = ref this.World.Simulation.Entities.GetTransform(this.Hero.Entity);
            transform = transform with { Position = position };
        }

        public void SetHealth(float value)
        {
            float max = this.World.Simulation.Entities.GetHealth(this.Hero.Entity).Max;
            this.World.Simulation.Entities.SetHealth(this.Hero.Entity, new HealthComponent(value, max));
        }

        public void OpenTrade()
        {
            _ = this.World.PlayerTrade.SubmitTradeRequestAsync(Conn, _partnerNetworkId).AsTask();
            this.Tick();
            _ = this.World.PlayerTrade.SubmitTradeRespondAsync(PartnerConn, this.Hero.Session.PlayerNetworkId, accept: true).AsTask();
            this.Tick();
        }

        public async Task StepAsync(int ticks, string label)
        {
            for (int i = 0; i < ticks; i++)
            {
                this.Tick();
            }

            await this.World.WaitForTreasureWorkAsync().ConfigureAwait(true);
            await this.StateAsync(label).ConfigureAwait(true);
        }

        public async Task StepToBiteAsync()
        {
            for (int i = 0; i < 13 * TickRate && this.Hero.Fishing.Phase != FishingPhase.Bite; i++)
            {
                this.Tick();
            }

            this.Hero.Fishing.Phase.Should().Be(FishingPhase.Bite);
            await this.StateAsync(string.Create(CultureInfo.InvariantCulture, $"bite at tick {this.World.CurrentTick}")).ConfigureAwait(true);
        }

        // Wins the contest the strike started; nothing is noted while it runs.
        public async Task LandAsync()
        {
            await this.StepAsync(1, "struck").ConfigureAwait(true);
            while (this.World.PlayFishBatch(Conn))
            {
                for (int i = 0; i < WorldActions.FightBatchTicks; i++)
                {
                    this.Tick();
                }
            }
        }

        public async Task FlushAsync(string label)
        {
            await this.World.FlushDirtyPersistenceAsync().ConfigureAwait(true);
            await this.StateAsync(label).ConfigureAwait(true);
        }

        public async Task UseMapAsync()
        {
            this.Note($"select {this.World.TrySelectHotbarSlot(Conn, 1)}");
            await this.StepAsync(3 * TickRate, "map in hand").ConfigureAwait(true);
            this.Note($"use map {this.World.EnqueueAttackInput(Conn, 0UL, this.Position + new Vector2(10f, 0f), 1)}");
            await this.StepAsync(1, "studying").ConfigureAwait(true);
        }

        public async Task StartHuntAsync()
        {
            await this.UseMapAsync().ConfigureAwait(true);
            for (int i = 0; i < 3 && this.World.Hunts.Find(_record.Id) is null; i++)
            {
                await this.StepAsync((2 * TickRate) + 1, "searched").ConfigureAwait(true);
            }

            this.World.Hunts.Find(_record.Id).Should().NotBeNull();
        }

        public void StandFromTreasure(float tiles)
        {
            TreasureHuntRecord record = this.World.Hunts.Find(_record.Id)!.Record;
            this.Move(new Vector2((record.TileX + 0.5f) * 32f, (record.TileY + 0.5f) * 32f) + new Vector2(tiles * 32f, 0f));
        }

        public async Task RaiseGuardsAsync()
        {
            this.StandFromTreasure(0f);
            await this.StepAsync(2, "on the spot").ConfigureAwait(true);
            this.Note($"dig {this.Dig()}");
            for (int i = 0; i <= DigTicks; i++)
            {
                this.SetHealth(100f);
                this.Tick();
            }

            await this.StateAsync("dug").ConfigureAwait(true);
            this.World.Hunts.Find(_record.Id)!.IsGuarded.Should().BeTrue();
        }

        public void KillGuards()
        {
            foreach (Entity guard in this.World.Hunts.Find(_record.Id)!.Guards.ToArray())
            {
                this.Strike(guard);
            }
        }

        public Entity SpawnMonster(MonsterRank rank)
        {
            MonsterScaling scaling = new(_creatures.Spawning);
            ScaledMonsterStats stats = scaling.Compute(0f, false, _creatures.Catalog.GetDefinition(0));
            Entity monster = MonsterFactory.Spawn(this.World.Simulation, _creatures.Catalog,
                new MonsterBirth(0, this.Position + new Vector2(24f, 0f), stats, _creatures.Spawning.MonsterLayer, _creatures.Spawning.TargetLayerMask) { Rank = rank });
            this.Tick();
            return monster;
        }

        // A real swing, so a kill goes through the same path as any monster.
        public void Strike(Entity monster)
        {
            this.Hero.Inventory.SetSlot(2, ItemSlot.Empty);
            _ = this.World.TrySelectHotbarSlot(Conn, 2);
            for (int i = 0; i < 120 && this.World.Simulation.Entities.IsAlive(monster); i++)
            {
                Vector2 at = this.Position + new Vector2(24f, 0f);
                ref Transform2D transform = ref this.World.Simulation.Entities.GetTransform(monster);
                transform = transform with { Position = at };
                this.World.Simulation.Entities.SetHealth(monster, new HealthComponent(0.5f, 100f));
                this.SetHealth(100f);
                _ = this.World.EnqueueAttackInput(Conn, 0UL, at, 2);
                this.Tick();
            }

            this.World.Simulation.Entities.IsAlive(monster).Should().BeFalse();
            _ = this.World.TrySelectHotbarSlot(Conn, 0);
        }

        public async Task LeaveAndReturnAsync()
        {
            this.Note($"leave {this.World.LeaveWorld(Conn)}");
            await this.StateAsync("left", present: false).ConfigureAwait(true);

            // A player who was just fighting stays in the world for a while.
            for (int i = 0; i < 120 * TickRate && this.World.Players.FindByCharacter(_record.Id) is not null; i++)
            {
                this.Tick();
            }

            this.World.Players.FindByCharacter(_record.Id).Should().BeNull();
            await this.StateAsync("gone", present: false).ConfigureAwait(true);
            this.World.TryGetPendingCharacterSnapshot(_record.Id, out CharacterRecord? waiting).Should().BeTrue();
            _record = waiting! with { CurrentHealth = 100f };
            this.World.TryEnterWorld(Conn, _record).Status.Should().Be(OpStatus.Ok);
            this.World.RefreshPlayerVisibility(Conn);
            await this.World.WaitForTreasureWorkAsync().ConfigureAwait(true);
        }

        private void Tick()
        {
            _clock.Advance(TestWorld.TickStep);
            this.World.StepFixedTick();
        }

        private async Task StateAsync(string label, bool present = true)
        {
            this.Drain();
            _text.Append("= ").Append(label).Append('\n');
            TreasureHuntRecord? row = await this.Store.LoadAsync(_record.Id).ConfigureAwait(true);
            _text.Append("  row ").Append(row is null
                ? "none"
                : string.Create(CultureInfo.InvariantCulture, $"{row.Tier} {row.WorldId} {row.TileX},{row.TileY} circle {row.CentreX},{row.CentreY}"));
            TreasureHunt? hunt = this.World.Hunts.Find(_record.Id);
            _text.Append(hunt is null ? "; no hunt" : $"; hunt guards={hunt.Guards.Count} guarded={hunt.IsGuarded} digging={hunt.DigEndTick != 0UL}").Append('\n');
            if (present && this.World.Players.TryGetByConnection(Conn, out PlayerState? state))
            {
                _text.Append("  bag");
                for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
                {
                    ItemSlot slot = state.Inventory.Slots[i];
                    if (!slot.IsEmpty)
                    {
                        _text.Append(CultureInfo.InvariantCulture, $" [{i}]{slot.ItemId}x{slot.Quantity}/{slot.Durability}");
                    }
                }

                _text.Append('\n');
            }

            _text.Append("  ground");
            foreach (uint item in this.World.GroundLootItemIds.OrderBy(x => x))
            {
                _text.Append(CultureInfo.InvariantCulture, $" {item}");
            }

            _text.Append('\n');
        }

        // Positions round to a tenth: the last digit of a sine is the machine's.
        private void Drain()
        {
            string all = _sink.Text;
            foreach (string line in all[_read..].Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                if (!s_periodic.Any(name => line.StartsWith(name, StringComparison.Ordinal)))
                {
                    _text.Append(Fraction().Replace(line, m => float.Parse(m.Value, CultureInfo.InvariantCulture).ToString("0.0", CultureInfo.InvariantCulture))).Append('\n');
                }
            }

            _read = all.Length;
        }

        private static CharacterRecord Character(string name, Vector2 at, InventoryContainer bag) => new(
            Guid.NewGuid(), Guid.NewGuid(), name, Power: 100UL, Look: default, PositionX: at.X, PositionY: at.Y,
            CurrentHealth: 100f, MaxHealth: 100f, SelectedHotbarSlot: 0, InventoryBlob: InventoryBinaryCodec.Serialize(bag),
            UpdatedAtUtc: ManualClock.DefaultStart, Flags: CharacterTraits.StarterLoadoutGranted);

        // Short distances keep the walk inside what a test can stream.
        private static GameEconomy LoadEconomy(float mapChance)
        {
            static string Read(string file) => File.ReadAllText(Path.Combine(s_configDir, file));
            string chance = mapChance.ToString(CultureInfo.InvariantCulture);
            string treasure = Read("treasure.json")
                .Replace("\"minDistanceTiles\": 300", "\"minDistanceTiles\": 30", StringComparison.Ordinal)
                .Replace("\"maxDistanceTiles\": 1200", "\"maxDistanceTiles\": 60", StringComparison.Ordinal)
                .Replace("\"eliteMapChance\": 0.035", $"\"eliteMapChance\": {chance}", StringComparison.Ordinal)
                .Replace("\"bossMapChance\": 0.25", $"\"bossMapChance\": {chance}", StringComparison.Ordinal)
                .Replace("\"cryptChestMapChance\": 0.12", $"\"cryptChestMapChance\": {chance}", StringComparison.Ordinal)
                .Replace("\"fishingMapChance\": 0.0012", $"\"fishingMapChance\": {chance}", StringComparison.Ordinal);
            return GameEconomy.Load(ShippedDocuments.With(("fishing.json", Read("fishing.json")), ("treasure.json", treasure)));
        }

        [GeneratedRegex(@"-?\d+\.\d+(E-?\d+)?", RegexOptions.CultureInvariant)]
        private static partial Regex Fraction();
    }

    /// <summary>The in-memory rows, which can refuse one delete.</summary>
    private sealed class HuntStore : ITreasureHuntStore
    {
        private readonly InMemoryTreasureHuntStore _inner = new();
        private int _failures;

        public bool FailNextDelete { get; set; }

        public int Failures => Volatile.Read(ref _failures);

        public Task<TreasureHuntRecord?> LoadAsync(Guid characterId, CancellationToken ct = default) => _inner.LoadAsync(characterId, ct);

        public Task UpsertAsync(TreasureHuntRecord record, CancellationToken ct = default) => _inner.UpsertAsync(record, ct);

        public Task DeleteAsync(Guid characterId, CancellationToken ct = default)
        {
            if (!this.FailNextDelete)
            {
                return _inner.DeleteAsync(characterId, ct);
            }

            this.FailNextDelete = false;
            _ = Interlocked.Increment(ref _failures);
            return Task.FromException(new IOException("disk gone"));
        }
    }
}
