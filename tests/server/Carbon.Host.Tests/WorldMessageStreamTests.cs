// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World;
using Carbon.Application.Parties;
using Carbon.Application.World;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Contracts.Adventures.Fishing;
using Carbon.Contracts.Adventures.Rifts;
using Carbon.Contracts.Common.Characters;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Maps.Building;
using Carbon.Creatures;
using Carbon.Creatures.Scaling;
using Carbon.Creatures.Spawning;
using Carbon.Economy;
using Carbon.Host.Tests.ScriptedRun;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Rift;
using Carbon.Items.Serialization;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Weather;
using Carbon.Progression.Actors;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Testing;
using FluentAssertions;
using Xunit;
using static Carbon.Testing.TestWorld;

namespace Carbon.Host.Tests;

/// <summary>
/// One scripted run through rifts, the tower, treasure, fishing, the lucky wheel, weather, seasons, fast travel, pets,
/// prop regrowth, guild war, world boss, farming and base defence that writes every message, reply and saved character
/// in order (ADR-111 D7), and then through the features of a player and a group (quests to admin commands, in
/// <c>WorldMessageStreamTests.Players.cs</c>), and last
/// through the workshop (inventory, forge, building) and a battle (monsters, projectiles, skills). The text starts with
/// what the order of creation decides, and ends with the scenes of <c>ScriptedRun/</c>: the market, home, a journey and
/// the life of the server, the life of one furnace, every command of a bag and a forge, and every refusal and failure of a handover. A refactor compares the text of two commits: set <c>CARBON_TRANSCRIPT_OUT</c> to a file and run
/// this test on both.
/// <para>
/// Work the worlds put on the thread pool (a treasure search, a harvest save, a stored best read) is waited for before
/// the script ticks or writes on, so the text does not depend on how busy the machine is.
/// </para>
/// </summary>
public sealed partial class WorldMessageStreamTests
{
    private static readonly Lazy<GameEconomy> s_economy = new(LoadScriptEconomy);

    [Fact]
    public async Task ScriptedRun_ThroughTheWorldFeatures_SendsTheSameStreamEveryTime()
    {
        List<string> marks = [];
        using Run first = await PlayAsync(marks).ConfigureAwait(true);
        using Run second = await PlayAsync([]).ConfigureAwait(true);

        string text = first.Sink.Text;
        if (Environment.GetEnvironmentVariable("CARBON_TRANSCRIPT_OUT") is { Length: > 0 } path)
        {
            await File.WriteAllTextAsync(path, text).ConfigureAwait(true);
        }

        FirstDifference(text, second.Sink.Text).Should().BeNull();
        first.Ticks.Should().BeGreaterThanOrEqualTo(1200);
        foreach (string expected in (string[])
            [
                "SendRiftChangedEvent", "Phase=Ended;EndReason=Completed", "EndReason=TimedOut", "SendTowerChangedEvent", "SendTreasureChangedEvent",
                "Guarded", "Found", "EndReason=PartyDisbanded", "SendFishingChangedEvent", "Caught", "SendLightningWarningEvent", "SendSeasonChangedEvent", "spin Ok",
                "exchange Ok", "switch Ok", "SendWorldZoneTransferredEvent", "recalled to \"skyhaven\"", "saved",
                "Result=Tamed", "Result=Missed", "Result=KnockedOut", "Result=Recovered", "Result=LevelUp", "Result=Fed", "Result=Released",
                "Presence=Hidden", "plant Ok", "plant Conflict", "regrown", "SendGuildWarChangedEvent", "Phase=Fighting", "Phase=Ended",
                "SendWorldBossChangedEvent", "WorldBossAnnounced", "WorldBossDefeated", "WorldBossEscaped", "SendFarmPlot", "farm Harvest Ok",
                "commit refused", "SendDefenceChangedEvent", "Phase=Won", "Phase=PostFallen",
                .. s_playerFeatureMarks,
                "enchant Ok", "socket Ok", "repair Ok", "craft Ok", "upgrade Ok", "place Ok", "demolish Ok", "repair structure Ok",
                "uninstall Ok", "door Ok", "no roof Ok", "permission Ok", "harvest Ok", "SendStructureChanged", "SendConstructionChanged",
                "SendPropChanged", "SendEnhancementAnnouncedEvent", "mended",
                "SendEntityAttackPhaseEvent", "SendSkillCastEvent", "respawn", "fallen True",
                .. marks,
            ])
        {
            text.Contains(expected, StringComparison.Ordinal).Should().BeTrue($"the run must reach '{expected}'");
        }
    }

    // The header, the run, then the scenes of ScriptedRun/, each of which names what proves it got where it was going.
    private static async Task<Run> PlayAsync(List<string> marks)
    {
        ManualClock clock = new(new DateTimeOffset(2026, 12, 24, 5, 0, 0, TimeSpan.Zero));
        Run run = new(clock);
        await new WorldHeader(run.Sink, clock, s_economy.Value).WriteAsync(marks).ConfigureAwait(true);
        await run.PlayAsync().ConfigureAwait(true);
        await new MarketScene(run.Sink, clock, s_economy.Value).PlayAsync(marks).ConfigureAwait(true);
        await new HomeScene(run.Sink, clock, s_economy.Value).PlayAsync(marks).ConfigureAwait(true);
        await new JourneyScene(run.Sink, clock, s_economy.Value).PlayAsync(marks).ConfigureAwait(true);
        await new LifecycleScene(run.Sink, clock).PlayAsync(marks).ConfigureAwait(true);
        await new FurnaceScene(run.Sink, clock, s_economy.Value).PlayAsync(marks).ConfigureAwait(true);
        await new RaidScene(run.Sink, clock, s_economy.Value).PlayAsync(marks).ConfigureAwait(true);
        await new BuildScene(run.Sink, clock, s_economy.Value).PlayAsync(marks).ConfigureAwait(true);
        await new UpkeepScene(run.Sink, clock, s_economy.Value).PlayAsync(marks).ConfigureAwait(true);
        await new KeepingScene(run.Sink, clock, s_economy.Value).PlayAsync(marks).ConfigureAwait(true);
        await new BodyScene(run.Sink, clock, s_economy.Value).PlayAsync(marks).ConfigureAwait(true);
        await new FallScene(run.Sink, clock, s_economy.Value).PlayAsync(marks).ConfigureAwait(true);
        await new BagScene(run.Sink, clock, s_economy.Value).PlayAsync(marks).ConfigureAwait(true);
        await new HandoverScene(run.Sink, clock, s_economy.Value).PlayAsync(marks).ConfigureAwait(true);
        return run;
    }

    // The shipped config with treasure close by and maps and tokens often, so that a short run finds them.
    private static GameEconomy LoadScriptEconomy()
    {
        using ScriptConfig config = new();
        config.Edit("treasure.json", "\"minDistanceTiles\": 300", "\"minDistanceTiles\": 30");
        config.Edit("treasure.json", "\"maxDistanceTiles\": 1200", "\"maxDistanceTiles\": 60");
        config.Edit("treasure.json", "\"eliteMapChance\": 0.035", "\"eliteMapChance\": 1");
        config.Edit("treasure.json", "\"fishingMapChance\": 0.0012", "\"fishingMapChance\": 0.5");
        config.Edit("seasons.json", "\"tokenDropChance\": 0.", "\"tokenDropChance\": 0.9");
        return GameEconomy.LoadFromDirectory(config.Folder);
    }

    // The transcript is many megabytes: only the first line that differs is worth printing.
    private static string? FirstDifference(string expected, string actual)
    {
        string[] left = expected.Split('\n');
        string[] right = actual.Split('\n');
        for (int i = 0; i < Math.Max(left.Length, right.Length); i++)
        {
            string a = i < left.Length ? left[i] : "(end)";
            string b = i < right.Length ? right[i] : "(end)";
            if (a != b)
            {
                int at = 0;
                while (at < Math.Min(a.Length, b.Length) && a[at] == b[at])
                {
                    at++;
                }

                int from = Math.Max(0, at - 80);
                return $"line {i + 1}: {a[from..Math.Min(a.Length, at + 80)]} <> {b[from..Math.Min(b.Length, at + 80)]}";
            }
        }

        return null;
    }

    private sealed partial class Run : IDisposable
    {
        private readonly ManualClock _clock;
        private readonly CarbonDatabase _db;
        private readonly CharacterStore _characters;
        private readonly List<IReadOnlyList<CharacterRecord>> _savedBatches = [];
        private int _guid;
        private int _savedCalls;

        public Run(ManualClock clock)
        {
            _clock = clock;
            _db = CarbonDatabase.CreateInMemory();
            _characters = _db.Characters;
            _characters.AfterSaveBatchHook = batch => _savedBatches.Add(batch);
        }

        public void Dispose() => _db.Dispose();

        public TranscriptSink Sink { get; } = new();

        public int Ticks { get; private set; }

        public async Task PlayAsync()
        {
            await this.PlayOverworldAsync().ConfigureAwait(true);
            await this.PlayTownAsync().ConfigureAwait(true);
            await this.PlayTowerAsync().ConfigureAwait(true);
            await this.PlayRiftAsync().ConfigureAwait(true);
            await this.PlayPetsAsync().ConfigureAwait(true);
            await this.PlayRegrowthAsync().ConfigureAwait(true);
            await this.PlayWarAsync().ConfigureAwait(true);
            await this.PlayWorldBossAsync().ConfigureAwait(true);
            await this.PlayFarmingAndDefenceAsync().ConfigureAwait(true);
            await this.PlayPlayerFeaturesAsync().ConfigureAwait(true);
            await this.PlayWorkshopAsync().ConfigureAwait(true);
            await this.PlaySmithAsync().ConfigureAwait(true);
            await this.PlayBattleAsync().ConfigureAwait(true);
        }

        // ---- shared -------------------------------------------------------------------------------------------------

        private Guid NextGuid() => new($"00000000-0000-0000-0000-{++_guid:D12}");

        private CharacterRecord Character(string name, string worldId, Vector2 at, params (int Slot, string Code, int Count)[] items)
        {
            InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
            foreach ((int slot, string code, int count) in items)
            {
                uint id = s_economy.Value.ItemRules.ItemCatalog.ResolveId(code);
                float durability = s_economy.Value.ItemRules.Items.TryGet(id, out ItemArchetype? def) ? def.MaxDurability : 0f;
                bag.SetSlot(slot, new ItemSlot(id, (ushort)count, Durability: durability));
            }

            return new CharacterRecord(
                this.NextGuid(), this.NextGuid(), name, Power: 500UL, Look: default, PositionX: at.X, PositionY: at.Y,
                CurrentHealth: 100f, MaxHealth: 100f, SelectedHotbarSlot: 0, InventoryBlob: InventoryBinaryCodec.Serialize(bag),
                UpdatedAtUtc: _clock.Now, Flags: CharacterTraits.StarterLoadoutGranted, WorldId: worldId);
        }

        private void NoteSaved()
        {
            for (; _savedCalls < _savedBatches.Count; _savedCalls++)
            {
                foreach (CharacterRecord record in _savedBatches[_savedCalls].OrderBy(r => r.Id))
                {
                    this.Sink.Note("saved", record with { UpdatedAtUtc = default });
                }
            }
        }

        private static PlayerState State(AuthoritativeWorld world, ulong connection)
        {
            world.Players.TryGetByConnection(connection, out PlayerState? state).Should().BeTrue();
            return state!;
        }

        private static Vector2 Position(AuthoritativeWorld world, Entity entity) => world.Simulation.Entities.GetTransform(entity).Position;

        private static void Move(AuthoritativeWorld world, Entity entity, Vector2 position) =>
            world.Simulation.Entities.SetTransform(entity, world.Simulation.Entities.GetTransform(entity) with { Position = position });

        private static void SetHealth(AuthoritativeWorld world, Entity entity, float current) =>
            world.Simulation.Entities.SetHealth(entity, new HealthComponent(current, world.Simulation.Entities.GetHealth(entity).Max));

        private static ulong Npc(AuthoritativeWorld world, ushort archetype) =>
            WorldProbe.Actors(world).Where(a => a.Value.Kind == EntityKind.Npc && a.Value.ArchetypeId == archetype).Select(a => a.Key).FirstOrDefault();

        private static Vector2 NpcPosition(AuthoritativeWorld world, ulong networkId)
        {
            world.Simulation.TryGetEntityByNetworkId(networkId, out Entity entity).Should().BeTrue();
            return Position(world, entity);
        }

        private static List<Entity> Monsters(AuthoritativeWorld world)
        {
            List<Entity> monsters = [];
            foreach (KeyValuePair<ulong, NpcActorProfile> actor in WorldProbe.Actors(world).OrderBy(a => a.Key))
            {
                if (actor.Value.Kind == EntityKind.Monster && world.Simulation.TryGetEntityByNetworkId(actor.Key, out Entity entity) &&
                    world.Simulation.Entities.HasTransform(entity))
                {
                    monsters.Add(entity);
                }
            }

            return monsters;
        }

        // A real swing at a monster left one hit from death, so the kill takes the path every kill takes.
        private void Strike(AuthoritativeWorld world, ulong connection, Entity monster, Action<int> step)
        {
            Entity hero = State(world, connection).Entity;
            for (int i = 0; i < 90 && world.Simulation.Entities.IsAlive(monster); i++)
            {
                Vector2 at = Position(world, hero) + new Vector2(24f, 0f);
                Move(world, monster, at);
                SetHealth(world, monster, 0.5f);
                SetHealth(world, hero, world.Simulation.Entities.GetHealth(hero).Max);
                State(world, connection).Inventory.SetSlot(0, ItemSlot.Empty); // a map picked up would start a search
                this.Sink.Note("swing", world.EnqueueAttackInput(connection, 0UL, at, 0));
                step(1);
            }
        }

        // ---- overworld: weather, fishing, treasure, seasons' tokens ------------------------------------------------

        private async Task PlayOverworldAsync()
        {
            const ulong Hero = 1UL;
            const ulong Partner = 2UL;
            CreatureContent creatures = TestCreatures.WithoutWanderers();
            WeatherRules weather = WeatherRules.LoadFromJson(
                """
                {
                  "version": 1, "periodSeconds": 20, "clearPercent": 34, "rainPercent": 33, "thunderPercent": 33,
                  "rainFishingWaitMultiplier": 0.8, "rainMonsterDetectionMultiplier": 0.85,
                  "lightningMeanSeconds": 3, "lightningDamageFraction": 0.15, "lightningSpreadTiles": 1
                }
                """);
            AuthoritativeWorld world = TestWorld.Create(this.Sink, d => d with
            {
                CharacterStore = _characters,
                WorldRows = TestWorld.EphemeralDatabase.WorldRows,
                Economy = s_economy.Value,
                Creatures = creatures,
                Weather = weather,
                TreasureStore = TestWorld.EphemeralDatabase.TreasureHunts,
                Entropy = TestGameplayEntropy.Create(77UL),
                Time = _clock,
            });

            void Step(int ticks)
            {
                for (int i = 0; i < ticks; i++)
                {
                    _clock.Advance(TestWorld.TickStep);
                    world.StepFixedTick();
                    this.Ticks++;
                }
            }

            Vector2 spawn = world.DefaultSpawnWorldPosition;
            int standX = (int)MathF.Floor(spawn.X / 32f);
            int standY = (int)MathF.Floor(spawn.Y / 32f);
            for (int y = standY - 1; y <= standY + 3; y++)
            {
                for (int x = standX - 2; x <= standX + 8; x++)
                {
                    bool water = x >= standX + 3 && y <= standY + 1;
                    float elevation = water ? WaterDepth.ToElevation(0.02f) : 0.5f;
                    world.Chunks.LayTile(x, y, new MapTile(water ? BiomeKind.ShallowWater : BiomeKind.LushPlains, elevation, 0.5f, 0.5f, false, 0));
                }
            }

            Vector2 stand = new((standX + 0.5f) * 32f, (standY + 0.5f) * 32f);
            CharacterRecord hero = this.Character("Hero", "overworld", stand, (0, "wood_rod", 1), (1, "old_treasure_map", 3));
            this.Sink.Note("enter", world.TryEnterWorld(Hero, hero));
            this.Sink.Note("enter", world.TryEnterWorld(Partner, this.Character("Partner", "overworld", stand + new Vector2(0f, 64f))));
            await world.WaitForTreasureWorkAsync().ConfigureAwait(true);
            Step(2 * TickRate);

            // Fishing: two landed fish, an early reel and a cast broken by moving.
            for (int round = 0; round < 4; round++)
            {
                Move(world, State(world, Hero).Entity, stand);
                this.Sink.Note("cast", world.TryFishingCast(Hero, standX + 3, standY));
                if (round == 2)
                {
                    Step(10);
                    this.Sink.Note("early reel", world.TryFishingReel(Hero));
                }
                else if (round == 3)
                {
                    Step(10);
                    Move(world, State(world, Hero).Entity, stand + new Vector2(0f, 20f));
                }
                else
                {
                    for (int i = 0; i < 14 * TickRate && State(world, Hero).Fishing.Phase != FishingPhase.Bite; i++)
                    {
                        Step(1);
                    }

                    this.Sink.Note("reel", world.TryFishingReel(Hero));
                    while (world.PlayFishBatch(Hero))
                    {
                        Step(WorldActions.FightBatchTicks);
                    }

                }

                Step(TickRate);
            }

            // Weather: several periods, with strikes, a burning player put out by rain.
            for (int i = 0; i < 6; i++)
            {
                _ = world.StatusRules.Apply(State(world, Hero).Entity, "burning", Carbon.Combat.Statuses.StatusSource.Monster);
                SetHealth(world, State(world, Hero).Entity, world.Simulation.Entities.GetHealth(State(world, Hero).Entity).Max);
                Step(12 * TickRate);
            }

            // Treasure: search, dig far and near, raise the guards, win; then a second hunt given up.
            await this.HuntAsync(world, Hero, Step).ConfigureAwait(true);
            TreasureHuntRecord record = world.Hunts.Find(hero.Id)!.Record;
            Vector2 centre = new((record.TileX + 0.5f) * 32f, (record.TileY + 0.5f) * 32f);
            Move(world, State(world, Hero).Entity, centre + new Vector2(20f * 32f, 0f));
            Step(5);
            this.Sink.Note("dig", world.TryTreasureAction(Hero, WorldAsks.Treasure.Dig));
            Step(8 * TickRate);
            Move(world, State(world, Hero).Entity, centre);
            Step(2);
            this.Sink.Note("dig", world.TryTreasureAction(Hero, WorldAsks.Treasure.Dig));
            for (int i = 0; i < 8 * TickRate && !world.Hunts.Find(hero.Id)!.IsGuarded; i++)
            {
                Step(1);
            }

            foreach (Entity guard in world.Hunts.Find(hero.Id)!.Guards.ToArray())
            {
                this.Strike(world, Hero, guard, Step);
            }

            Step(1);
            await world.FlushDirtyPersistenceAsync().ConfigureAwait(true);
            Step(3);
            this.NoteSaved();
            await this.HuntAsync(world, Hero, Step).ConfigureAwait(true);
            this.Sink.Note("give up", world.TryTreasureAction(Hero, WorldAsks.Treasure.GiveUp));
            Step(2);

            // Elite and boss kills during an event: season tokens and treasure maps.
            MonsterScaling scaling = new(creatures.Spawning);
            for (int i = 0; i < 12; i++)
            {
                ScaledMonsterStats stats = scaling.Compute(0f, false, creatures.Catalog.GetDefinition(0));
                Entity monster = MonsterFactory.Spawn(world.Simulation, creatures.Catalog,
                    new MonsterBirth(
                        0, Position(world, State(world, Hero).Entity) + new Vector2(24f, 0f), stats, creatures.Spawning.MonsterLayer,
                        creatures.Spawning.TargetLayerMask)
                    { Rank = i % 4 == 0 ? MonsterRank.Boss : MonsterRank.Elite });
                Step(1);
                this.Strike(world, Hero, monster, Step);
                Step(20);
            }

            await world.FlushDirtyPersistenceAsync().ConfigureAwait(true);
            this.Sink.Note("leave", world.LeaveWorld(Partner));
            Step(5);
            this.Sink.Note("leave", world.LeaveWorld(Hero));
            Step(5);
            await world.FlushDirtyPersistenceAsync().ConfigureAwait(true);
            this.NoteSaved();
        }

        private async Task HuntAsync(AuthoritativeWorld world, ulong connection, Action<int> step)
        {
            PlayerState state = State(world, connection);
            state.Inventory.SetSlot(0, new ItemSlot(s_economy.Value.ItemRules.ItemCatalog.ResolveId("old_treasure_map"), 2));
            this.Sink.Note("select", world.TrySelectHotbarSlot(connection, 0));
            step(3 * TickRate);
            this.Sink.Note("use map", world.EnqueueAttackInput(connection, 0UL, Position(world, state.Entity) + new Vector2(10f, 0f), 0));
            step(1);
            for (int i = 0; i < 3; i++)
            {
                await world.WaitForTreasureWorkAsync().ConfigureAwait(true);
                step((2 * TickRate) + 1);
                if (world.Hunts.Find(state.SourceCharacter.Id) is not null)
                {
                    return;
                }
            }
        }

        // ---- town: the wheel, the season keeper, fast travel ------------------------------------------------------

        private async Task PlayTownAsync()
        {
            const ulong Hero = 11UL;
            WorldDirectory directory = this.Directory(out _, out _);
            _ = directory.TryGetWorld("skyhaven", out AuthoritativeWorld? found);
            AuthoritativeWorld town = found!;

            void Step(int ticks)
            {
                for (int i = 0; i < ticks; i++)
                {
                    _clock.Advance(TestWorld.TickStep);
                    directory.StepFixedTick();
                    this.Ticks++;
                }
            }

            CharacterRecord hero = this.Character(
                "Spinner", "skyhaven", new Vector2(16f, 80f), (0, "firework_christmas", 3), (1, "home_recall_scroll", 3),
                (2, "lucky_spin_ticket", 40), (3, "token_christmas", 400));
            this.Sink.Note("enter", directory.TryEnterWorld(Hero, hero));
            Step(2 * TickRate);

            ulong teller = Npc(town, WorldActorCatalog.FortuneTeller);
            Move(town, State(town, Hero).Entity, NpcPosition(town, teller) + new Vector2(32f, 0f));
            Step(2);
            for (int i = 0; i < 3; i++)
            {
                ValueTask<LuckyWheelSpinReceipt> spin = town.SubmitLuckyWheelSpinAsync(Hero, teller, i == 2 ? (byte)10 : (byte)1);
                Step(1);
                LuckyWheelSpinReceipt receipt = await spin.ConfigureAwait(true);
                this.Sink.Note($"spin {receipt.Status}", receipt);
            }

            ValueTask<LuckyWheelSpinReceipt> last = town.SubmitLuckyWheelSpinAsync(Hero, teller, 1);
            Step(1);
            this.Sink.Note("spin direct", await last.ConfigureAwait(true));
            Step(1);

            // Seasons: the calendar's event, the keeper's exchange, the switch and a firework.
            Step(31);
            ulong keeper = town.Seasons.KeeperNetworkId;
            Move(town, State(town, Hero).Entity, NpcPosition(town, keeper) + new Vector2(32f, 0f));
            Step(2);
            uint offer = s_economy.Value.Festivals!.Get(Carbon.Contracts.Common.Seasons.SeasonKind.Christmas)!.Offers[0].ItemId;
            this.Sink.Note($"exchange {town.TrySeasonExchange(Hero, keeper, (ushort)offer, 1)}");
            ValueTask<WorldMutationOutcome> exchange = town.SubmitSeasonExchangeAsync(Hero, keeper, (ushort)offer, 2);
            Step(1);
            this.Sink.Note("queued exchange", await exchange.ConfigureAwait(true));
            this.Sink.Note("select", town.TrySelectHotbarSlot(Hero, 0));
            this.Sink.Note("firework", town.EnqueueAttackInput(Hero, 0UL, Position(town, State(town, Hero).Entity), 0));
            Step(TickRate);
            this.Sink.Note($"switch {town.TrySeasonSwitch((ushort)Carbon.Contracts.Common.Seasons.SeasonKind.None)}");
            Step(2 * TickRate);
            ValueTask<WorldMutationOutcome> back = town.Features.SeasonRequests.SubmitSeasonSwitchAsync(Hero, null);
            Step(1);
            this.Sink.Note("queued switch", await back.ConfigureAwait(true));
            Step(2 * TickRate);

            // Fast travel: the endpoint queries, then a recall scroll used away from town.
            this.Sink.Note("owner", town.StationAccess.TryGetOwnerId(Hero, out ulong owner), owner);
            this.Sink.Note("bed", town.TravelPlaces.TryFindOwnedBed(owner, out int bedX, out int bedY), bedX, bedY);
            List<(int TileX, int TileY)> stones = [];
            town.TravelPlaces.CollectWaystones(owner, stones);
            this.Sink.Note("waystones", stones.Count, town.SpawnTile.TileX, town.SpawnTile.TileY);
            this.Sink.Note("access", town.StationAccess.TryValidateStructureAccess(Hero, 0, 0, StructureKind.Waystone, out ulong again), again);

            // A town takes no recall scroll: it is used from the overworld.
            const ulong Walker = 12UL;
            _ = directory.TryGetWorld("overworld", out AuthoritativeWorld? wild);
            this.Sink.Note(
                "enter",
                directory.TryEnterWorld(Walker, this.Character("Walker", "overworld", wild!.DefaultSpawnWorldPosition, (1, "home_recall_scroll", 2))));
            Step(TickRate);
            this.Sink.Note("select", wild.TrySelectHotbarSlot(Walker, 1));
            this.Sink.Note("recall", wild.EnqueueAttackInput(Walker, 0UL, Position(wild, State(wild, Walker).Entity), 1));
            Step(2 * TickRate);
            this.Sink.Note("recalled to", directory.ResolveForConnection(Walker).WorldId);
            this.Sink.Note("leave", directory.LeaveWorld(Walker));
            this.Sink.Note("leave", directory.LeaveWorld(Hero));
            await directory.FlushDirtyPersistenceAsync().ConfigureAwait(true);
            this.NoteSaved();
        }

        private WorldDirectory Directory(out PartyParts parties, out PartyFixture.FakeNotices notices)
        {
            PartyFixture.FakeNotices said = new();
            PartyParts service = new(new PartyRules(), new PartyFixture.FakeSink(), said, static _ => "skyhaven", time: _clock);
            using CarbonDatabase socialDb = CarbonDatabase.CreateInMemory();
            RiftStore rifts = socialDb.Rift;
            TowerStore towers = socialDb.Tower;
            WorldDirectory directory = TestWorld.CreateDirectory(this.Sink, d => d with
            {
                CharacterStore = _characters,
                WorldRows = TestWorld.EphemeralDatabase.WorldRows,
                Economy = s_economy.Value,
                Entropy = TestGameplayEntropy.Create(111UL),
                RiftStore = rifts,
                Shared = new SharedWorldState(towers),
                Time = _clock,
            });
            directory.Shared.JoinParties(service.Roster, service.Heartbeat);
            _ = directory.TryGetWorld("rift", out AuthoritativeWorld? rift);
            rift!.Shared.Notices.Set(said);
            parties = service;
            notices = said;
            return directory;
        }

        // ---- tower -----------------------------------------------------------------------------------------------------

        private async Task PlayTowerAsync()
        {
            const ulong Hero = 21UL;
            WorldDirectory directory = this.Directory(out _, out _);
            _ = directory.TryGetWorld("tower", out AuthoritativeWorld? tower);
            _ = directory.TryGetWorld("skyhaven", out AuthoritativeWorld? town);

            void Step(int ticks)
            {
                for (int i = 0; i < ticks; i++)
                {
                    _clock.Advance(TestWorld.TickStep);
                    directory.StepFixedTick();
                    this.Ticks++;
                }
            }

            this.Sink.Note("enter", directory.TryEnterWorld(Hero, this.Character("Climber", "skyhaven", new Vector2(-240f, -144f))));
            Step(2);
            ulong keeper = Npc(town!, WorldActorCatalog.TowerKeeper);
            void ToKeeper()
            {
                Move(town!, State(town!, Hero).Entity, NpcPosition(town!, keeper));
                Step(2);
            }

            async Task SendAsync(WorldAsks.Tower action, int floor)
            {
                ValueTask<Carbon.Abstractions.World.Snapshots.TowerStatusSnapshot> reply =
                    directory.SubmitTowerCommandAsync(Hero, action, keeper, (byte)floor);
                if (action == WorldAsks.Tower.Claim)
                {
                    Step(1);
                }

                this.Sink.Note($"tower {action}", await reply.ConfigureAwait(true));
            }

            void ClimbOneFloor()
            {
                foreach (Entity monster in Monsters(tower!))
                {
                    tower!.Simulation.DespawnEntity(monster);
                }

                Step((10 * TickRate) + 2);
            }

            ToKeeper();
            await SendAsync(WorldAsks.Tower.Query, 0).ConfigureAwait(true);
            await SendAsync(WorldAsks.Tower.Enter, 1).ConfigureAwait(true);
            Step(2 * TickRate);
            this.Strike(tower!, Hero, Monsters(tower!)[0], Step);
            for (int floor = 0; floor < 5; floor++)
            {
                ClimbOneFloor();
            }

            await SendAsync(WorldAsks.Tower.Leave, 0).ConfigureAwait(true);
            Step(TickRate);
            ToKeeper();
            await SendAsync(WorldAsks.Tower.Claim, 5).ConfigureAwait(true);
            await SendAsync(WorldAsks.Tower.Claim, 5).ConfigureAwait(true);

            // Timed out, then killed by the server's own death path.
            await SendAsync(WorldAsks.Tower.Enter, 1).ConfigureAwait(true);
            Step(182 * TickRate);
            ToKeeper();
            await SendAsync(WorldAsks.Tower.Enter, 6).ConfigureAwait(true);
            Step(TickRate);
            WorldProbe.Kill(tower!, State(tower!, Hero));
            Step(TickRate);
            this.Sink.Note("world", directory.ResolveForConnection(Hero).WorldId);
            await directory.FlushDirtyPersistenceAsync().ConfigureAwait(true);
            this.Sink.Note("leave", directory.LeaveWorld(Hero));
            await directory.FlushDirtyPersistenceAsync().ConfigureAwait(true);
            this.NoteSaved();
        }

        // ---- rifts -----------------------------------------------------------------------------------------------------

        private async Task PlayRiftAsync()
        {
            ulong[] party = [31UL, 32UL, 33UL];
            string[] names = ["Ann", "Bea", "Cyd"];
            WorldDirectory directory = this.Directory(out PartyParts parties, out PartyFixture.FakeNotices notices);
            _ = directory.TryGetWorld("rift", out AuthoritativeWorld? found);
            _ = directory.TryGetWorld("skyhaven", out AuthoritativeWorld? town);
            AuthoritativeWorld rift = found!;

            void Step(int ticks)
            {
                for (int i = 0; i < ticks; i++)
                {
                    _clock.Advance(TestWorld.TickStep);
                    directory.StepFixedTick();
                    this.Ticks++;
                }
            }

            CharacterRecord[] records = new CharacterRecord[party.Length];
            for (int i = 0; i < party.Length; i++)
            {
                records[i] = this.Character(names[i], "skyhaven", new Vector2(272f, -144f));
                this.Sink.Note("enter", directory.TryEnterWorld(party[i], records[i]));
                parties.Presence.OnPlayerEntered(party[i], records[i].Id, names[i], party[i]);
                Step(1);
                if (i > 0)
                {
                    parties.Service.Command(party[0], PartyVerb.Invite, names[i]);
                    notices.Answer(party[i], accept: true);
                }
            }

            ulong keeper = Npc(town!, WorldActorCatalog.RiftKeeper);
            async Task StartAsync(int count)
            {
                for (int i = 0; i < count; i++)
                {
                    Move(town!, State(town!, party[i]).Entity, NpcPosition(town!, keeper));
                }

                Step(2);
                this.Sink.Note("open", await directory.SubmitRiftCommandAsync(party[0], WorldAsks.Rift.Open, keeper, 1).ConfigureAwait(true));
                for (int i = 1; i < count; i++)
                {
                    this.Sink.Note("agree", await directory.SubmitRiftCommandAsync(party[i], WorldAsks.Rift.Agree, keeper, 1).ConfigureAwait(true));
                }

                Step(3);
            }

            // Until the next room's monsters stand, or after the boss room until the members are home.
            void ClearRoom(int room)
            {
                foreach (Entity monster in Monsters(rift))
                {
                    rift.Simulation.DespawnEntity(monster);
                }

                int pause = room < RiftRules.MonsterRooms ? RiftRules.LastBlowSeconds + RiftRules.BreakSeconds : RiftRules.FarewellSeconds;
                Step((pause + 1) * TickRate);
            }

            // Every pair of rules over the runs: fight a little in each, then clear it.
            (RiftModifier First, RiftModifier Second)[] rules =
            [
                (RiftModifier.Volatile, RiftModifier.Vampiric),
                (RiftModifier.Regenerating, RiftModifier.Withering),
                (RiftModifier.ToxicFloor, RiftModifier.Swarming),
                (RiftModifier.Bodyguards, RiftModifier.Fortified),
                (RiftModifier.Frenzied, RiftModifier.Swift),
            ];
            foreach ((RiftModifier first, RiftModifier second) in rules)
            {
                rift.RiftLedger.Hold([.. records.Select(r => r.Id)], first, second, _clock.Now, TimeSpan.FromMinutes(10));
                await StartAsync(3).ConfigureAwait(true);
                Step(2 * TickRate);
                Entity[] standing = [.. Monsters(rift)];
                SetHealth(rift, standing[0], 1f);
                this.Strike(rift, party[0], standing[0], Step);
                SetHealth(rift, standing[1], rift.Simulation.Entities.GetHealth(standing[1]).Max / 2f);
                Vector2 pool = Position(rift, State(rift, party[1]).Entity);
                Step(3 * TickRate);
                WorldProbe.Kill(rift, State(rift, party[2]));
                Step(12 * TickRate);
                SetHealth(rift, State(rift, party[1]).Entity, 40f);
                Move(rift, State(rift, party[1]).Entity, pool + new Vector2(96f, 0f));
                Step(2 * TickRate);
                SetHealth(rift, State(rift, party[1]).Entity, 90f);
                for (int room = 0; room < RiftRules.Rooms; room++)
                {
                    ClearRoom(room);
                }

                Step(2 * TickRate);
                await directory.FlushDirtyPersistenceAsync().ConfigureAwait(true);
                this.NoteSaved();
            }

            // The party is broken up in the middle of a run, then made again.
            await StartAsync(3).ConfigureAwait(true);
            Step(2 * TickRate);
            foreach (ulong member in party)
            {
                parties.Service.Command(member, PartyVerb.Leave, string.Empty);
            }

            Step(2 * TickRate);
            for (int i = 1; i < party.Length; i++)
            {
                parties.Service.Command(party[0], PartyVerb.Invite, names[i]);
                notices.Answer(party[i], accept: true);
            }

            // One member leaves, one disconnects past the limit, and the rest run out of time.
            await StartAsync(3).ConfigureAwait(true);
            Step(2 * TickRate);
            this.Sink.Note("leave rift", await directory.SubmitRiftCommandAsync(party[2], WorldAsks.Rift.Leave, keeper, 0).ConfigureAwait(true));
            Step(TickRate);
            this.Sink.Note("disconnect", directory.LeaveWorld(party[1]));
            parties.Presence.OnPlayerLeft(party[1]);
            Step(62 * TickRate);
            for (int i = 0; i < 900; i++)
            {
                SetHealth(rift, State(rift, party[0]).Entity, rift.Simulation.Entities.GetHealth(State(rift, party[0]).Entity).Max);
                Step(TickRate);
                if (!ReferenceEquals(directory.ResolveForConnection(party[0]), rift))
                {
                    break;
                }
            }

            Step(TickRate);
            this.Sink.Note("leave", directory.LeaveWorld(party[0]));
            this.Sink.Note("leave", directory.LeaveWorld(party[2]));
            await directory.FlushDirtyPersistenceAsync().ConfigureAwait(true);
            this.NoteSaved();
        }
    }
}
