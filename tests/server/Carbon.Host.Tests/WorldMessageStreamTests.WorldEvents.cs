// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Chat;
using Carbon.Abstractions.Configuration;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World;
using Carbon.Application.World;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps;
using Carbon.Contracts.Maps.S2C;
using Carbon.Contracts.Social;
using Carbon.Creatures;
using Carbon.Economy;
using Carbon.Infrastructure.Persistence;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Farming;
using Carbon.Maps.Weather;
using Microsoft.Extensions.Logging.Abstractions;
using Nalix.Abstractions.Primitives;
using NSubstitute;

namespace Carbon.Host.Tests;

/// <content>The events that change the world: world boss, farming and base defence.</content>
public sealed partial class WorldMessageStreamTests
{
    private sealed partial class Run
    {
        private static Vector2 TileCentre(int x, int y) => new((x + 0.5f) * 32f, (y + 0.5f) * 32f);

        private ISystemNoticeService RecordingNotices()
        {
            ISystemNoticeService notices = Substitute.For<ISystemNoticeService>();
            notices.When(n => n.Notify(Arg.Any<ulong>(), Arg.Any<SystemNoticeKind>(), Arg.Any<string[]>()))
                .Do(call => this.Sink.Note("notice", call[0], call[1], call[2]));
            return notices;
        }

        private static void Flatten(AuthoritativeWorld world, int fromX, int fromY, int toX, int toY)
        {
            for (int y = fromY; y <= toY; y++)
            {
                for (int x = fromX; x <= toX; x++)
                {
                    world.Chunks.SetTileAtWorld(x, y, new MapTile(BiomeKind.LushPlains, 0.5f, 0.5f, 0.5f, false, 0));
                }
            }
        }

        // ---- world boss -------------------------------------------------------------------------------------------------

        private async Task PlayWorldBossAsync()
        {
            CreatureContent creatures = CreatureContent.LoadDefault();
            creatures.Spawning.BaseCellCap = 0;
            AuthoritativeWorld world = this.Wild(creatures);
            world.Notices = this.RecordingNotices();
            Action<int> step = this.Stepper(world.StepFixedTick);
            Vector2 spawn = world.DefaultSpawnWorldPosition;

            ulong[] players = [81UL, 82UL, 83UL, 84UL];
            Dictionary<ulong, CharacterRecord> records = [];
            foreach (ulong connection in players)
            {
                records[connection] = this.Character($"Hunter{connection}", "overworld", spawn, (0, "copper_sword", 1), (1, "wood_log", 200));
                this.Sink.Note("enter", world.TryEnterWorld(connection, records[connection]));
                State(world, connection).IsGodMode = true;
            }

            const int Period = 7200;
            long turn = (_clock.Now.ToUnixTimeSeconds() / Period) + 2;
            DateTimeOffset Appear() => DateTimeOffset.FromUnixTimeSeconds(turn * Period);

            // The clock stands until the spot is found, so the search takes the same ticks on every run.
            void Announce()
            {
                _clock.Now = Appear().AddSeconds(-660);
                step(TickRate);
                for (int i = 0; i < 4000 && world.WorldBoss.WorldBossSearching; i++)
                {
                    step(1);
                }

                _clock.Now = Appear().AddSeconds(-590);
                step(2 * TickRate);
                this.Sink.Note("boss", world.WorldBoss.WorldBossPhase, world.WorldBoss.WorldBossSpot, world.WorldBoss.WorldBossArchetype);
            }

            void Raise()
            {
                _clock.Now = Appear();
                step(2 * TickRate);
                this.Sink.Note("boss", world.WorldBoss.WorldBossPhase, world.WorldBoss.WorldBossLevel, world.WorldBoss.WorldBossLairHealth, world.WorldBoss.WorldBossSpot);
            }

            void Stand(params ulong[] who)
            {
                for (int i = 0; i < who.Length; i++)
                {
                    Move(world, State(world, who[i]).Entity, world.WorldBoss.WorldBossSpot + new Vector2(40f + (8f * i), 0f));
                }
            }

            Announce();

            // Nothing is built around the announced spot.
            int spotX = (int)MathF.Floor(world.WorldBoss.WorldBossSpot.X / 32f);
            int spotY = (int)MathF.Floor(world.WorldBoss.WorldBossSpot.Y / 32f);
            Move(world, State(world, 81UL).Entity, TileCentre(spotX + 3, spotY));
            this.Sink.Note("build", world.TryPlaceStructure(81UL, spotX + 2, spotY, StructureKind.WoodWall));
            step(2);

            Raise();
            Stand(81UL, 82UL, 83UL);
            foreach (ulong connection in players)
            {
                this.Sink.Note("select", world.TrySelectHotbarSlot(connection, 0));
            }

            step(TickRate);
            this.Sink.Note("swing", world.EnqueueAttackInput(81UL, 0UL, Position(world, world.WorldBoss.WorldBossEntity), 0));
            step(TickRate);
            world.WorldBoss.AfflictWorldBoss(81UL, "burning");
            step(3 * TickRate);
            for (int hit = 0; hit < 12; hit++)
            {
                world.StrikeWorldBoss(81UL, 60f);
                world.StrikeWorldBoss(82UL, 60f);
                world.LandBlowOnWorldBoss(83UL, 200f);
                step(TickRate);
                Stand(81UL, 82UL, 83UL);
            }

            // It is pulled past the leash and walks back to nothing.
            Move(world, world.WorldBoss.WorldBossEntity, world.WorldBoss.WorldBossSpot + new Vector2(60f * 32f, 0f));
            step(2);
            Stand(81UL, 82UL, 83UL);
            for (int i = 0; i < 70; i++)
            {
                step(TickRate);
                Stand(81UL, 82UL, 83UL);
            }

            // One qualifies and is gone when it falls; one is paid at once.
            this.Sink.Note("leave", world.LeaveWorld(82UL));
            world.LandBlowOnWorldBoss(81UL, 1_000_000_000f);
            step(3 * TickRate);
            this.Sink.Note("boss", world.WorldBoss.WorldBossPhase);
            this.Sink.Note("return", world.TryEnterWorld(82UL, records[82UL]));
            step(40 * TickRate);

            // The next turn is pulled from the world before anyone kills it.
            turn++;
            Announce();
            Raise();
            world.Simulation.DespawnEntity(world.WorldBoss.WorldBossEntity);
            step(3 * TickRate);
            this.Sink.Note("boss", world.WorldBoss.WorldBossPhase);
            step(40 * TickRate);

            // A turn the clock jumped past is dropped.
            turn++;
            Announce();
            _clock.Now = Appear().AddSeconds(4000);
            step(2 * TickRate);
            this.Sink.Note("boss", world.WorldBoss.WorldBossPhase);

            foreach (ulong connection in players)
            {
                this.Sink.Note("leave", world.LeaveWorld(connection));
            }

            step(3);
            await world.FlushDirtyPersistenceAsync().ConfigureAwait(true);
            this.NoteSaved();
        }

        // ---- farming and base defence -----------------------------------------------------------------------------------

        // One SQLite store across a restart, and a plot store that writes each commit and can refuse one.
        private sealed class RecordingPlotStore(IFarmPlotStore inner, TranscriptSink sink) : IFarmPlotStore
        {
            public bool FailNext { get; set; }

            public Task<IReadOnlyList<FarmPlotRecord>> LoadAsync(string worldId, CancellationToken ct = default) =>
                inner.LoadAsync(worldId, ct);

            public Task CommitAsync(FarmCommit commit, CancellationToken ct = default)
            {
                foreach (FarmPlotRecord plot in commit.Plots.OrderBy(p => p.TileY).ThenBy(p => p.TileX))
                {
                    sink.Note("commit plot", plot);
                }

                foreach ((int x, int y) in commit.Removed.OrderBy(r => r))
                {
                    sink.Note("commit removal", x, y);
                }

                foreach (ChunkDeltaRecord chunk in commit.Chunks.OrderBy(c => c.ChunkY).ThenBy(c => c.ChunkX))
                {
                    sink.Note("commit chunk", chunk.ChunkX, chunk.ChunkY);
                }

                foreach (CharacterRecord record in commit.Characters.OrderBy(r => r.Id))
                {
                    sink.Note("commit character", record with { UpdatedAtUtc = default });
                }

                if (this.FailNext)
                {
                    this.FailNext = false;
                    sink.Note("commit refused");
                    return Task.FromException(new IOException("refused by the script"));
                }

                return inner.CommitAsync(commit, ct);
            }
        }

        private async Task PlayFarmingAndDefenceAsync()
        {
            const ulong Owner = 91UL;
            const ulong Guest = 92UL;
            string config = GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!;
            using TestDatabase database = TestDatabase.Create(DatabaseProvider.Sqlite);
            using PersistenceStores stores = await database.OpenMigratedAsync().ConfigureAwait(true);
            RecordingPlotStore plots = new(stores.FarmPlots, this.Sink);
            CreatureContent creatures = CreatureContent.LoadDefault();
            creatures.Spawning.BaseCellCap = 0;
            WeatherRules weather = WeatherRules.LoadFromJson(await File.ReadAllTextAsync(Path.Combine(config, "weather.json")).ConfigureAwait(true));
            string farmingJson = await File.ReadAllTextAsync(Path.Combine(config, "farming.json")).ConfigureAwait(true);
            string oddsJson = await File.ReadAllTextAsync(Path.Combine(config, "farming_odds.json")).ConfigureAwait(true);

            AuthoritativeWorld Create()
            {
                return new AuthoritativeWorld(new AuthoritativeWorldDependencies
                {
                    WorldSeed = 1337UL,
                    WorldKind = WorldKind.Overworld,
                    TileSize = 32f,
                    Frequency = 0.0008f,
                    TickRate = TickRate,
                    ChunkDeltaStore = stores.ChunkDeltas,
                    CharacterStore = database.Characters,
                    OutboundSink = this.Sink,
                    Economy = s_economy.Value,
                    Creatures = creatures,
                    Weather = weather,
                    FarmPlots = plots,
                    Farming = FarmingRules.LoadFromJson(farmingJson),
                    FarmingOdds = FarmingRules.LoadOdds(oddsJson),
                    Entropy = TestGameplayEntropy.Create(103UL),
                    Time = _clock,
                    Logger = NullLogger.Instance,
                })
                {
                    Notices = this.RecordingNotices(),
                };
            }

            AuthoritativeWorld world = Create();
            await world.InitializeFromStoreAsync().ConfigureAwait(true);
            Action<int> step = this.Stepper(world.StepFixedTick);
            Vector2 spawn = world.DefaultSpawnWorldPosition;
            int sx = (int)MathF.Floor(spawn.X / 32f);
            int sy = (int)MathF.Floor(spawn.Y / 32f);
            Flatten(world, sx - 12, sy - 8, sx + 92, sy + 10);

            async Task<CharacterRecord> CreateAsync(string name, Vector2 at)
            {
                CharacterRecord record = this.Character(
                    name, "overworld", at, (0, "war_horn", 5), (1, "wheat_seed", 20), (2, "watering_can", 1), (3, "hoe", 1),
                    (4, "pumpkin_seed", 8), (5, "wood_log", 99), (6, "copper_sword", 1));
                _ = await database.Accounts.TryCreateAsync(new AccountRecord(
                    record.AccountId, name, name, Bytes32.Zero, [3], _clock.Now, false)).ConfigureAwait(true);
                _ = await database.Characters.TryCreateAsync(record).ConfigureAwait(true);
                return record;
            }

            async Task NoteStoredAsync(params Guid[] ids)
            {
                foreach (Guid id in ids)
                {
                    CharacterRecord? stored = await database.Characters.FindByIdAsync(id).ConfigureAwait(true);
                    this.Sink.Note("stored", stored! with { UpdatedAtUtc = default });
                }
            }

            CharacterRecord owner = await CreateAsync("Farmer", spawn).ConfigureAwait(true);
            CharacterRecord guest = await CreateAsync("Guest", spawn - new Vector2(30f * 32f, 0f)).ConfigureAwait(true);
            this.Sink.Note("enter", world.TryEnterWorld(Owner, owner));
            this.Sink.Note("enter", world.TryEnterWorld(Guest, guest));
            State(world, Owner).IsGodMode = true;
            State(world, Guest).IsGodMode = true;
            step(TickRate);

            async Task ActAsync(FarmActionKind action, int x, int y, byte slot, ulong connection = Owner)
            {
                this.Sink.Note("select", world.TrySelectHotbarSlot(connection, slot));
                this.Sink.Note($"farm {action} {world.TryFarmAction(connection, action, x, y)}", x - sx, y - sy);

                // A harvest saves at once on a pool thread; it must end before the next tick writes its messages.
                await world.Farming.HarvestSave.ConfigureAwait(true);
                step(TickRate);
            }

            void Plots(int x, int y)
            {
                using FarmPlotSync packet = new();
                bool any = world.TryPopulateFarmPlotSync(Owner, Chunk2D.ToChunkCoord(x), Chunk2D.ToChunkCoord(y), 0, packet);
                this.Sink.Note(
                    "plots", any, any ? packet.TileXs : [], any ? packet.TileYs : [], any ? packet.Crops : [],
                    any ? packet.GrownSeconds : [], any ? packet.PlotFlags : []);
            }

            void Place(int x, int y, StructureKind type) =>
                this.Sink.Note($"place {world.PlaceOwnedStructure(owner.Id, x, y, type, StructureRotation.North)}", type, x - sx, y - sy);

            (int px, int py) = (sx, sy + 2);
            Place(px, py, StructureKind.FarmPlot);
            Place(px + 1, py, StructureKind.FarmPlot);
            Place(px + 2, py, StructureKind.FarmPlot);
            step(TickRate);

            await ActAsync(FarmActionKind.Plant, px, py, 1).ConfigureAwait(true);
            await ActAsync(FarmActionKind.Plant, px, py, 1).ConfigureAwait(true);
            await ActAsync(FarmActionKind.Plant, px + 1, py, 4).ConfigureAwait(true);
            await ActAsync(FarmActionKind.Harvest, px, py, 7).ConfigureAwait(true);
            await ActAsync(FarmActionKind.Water, px, py, 2).ConfigureAwait(true);
            await ActAsync(FarmActionKind.Water, px + 1, py, 2).ConfigureAwait(true);
            Move(world, State(world, Guest).Entity, spawn);
            await ActAsync(FarmActionKind.Clear, px + 1, py, 3, Guest).ConfigureAwait(true);
            Move(world, State(world, Guest).Entity, spawn - new Vector2(30f * 32f, 0f));
            await ActAsync(FarmActionKind.Plant, px + 40, py, 1).ConfigureAwait(true);
            await ActAsync(FarmActionKind.Harvest, px + 2, py, 7).ConfigureAwait(true);
            this.Sink.Note("select", world.TrySelectHotbarSlot(Owner, 1));
            ValueTask<WorldMutationOutcome> queued = world.SubmitFarmActionAsync(Owner, FarmActionKind.Plant, px + 2, py);
            step(1);
            this.Sink.Note("queued plant", await queued.ConfigureAwait(true));
            Plots(px, py);

            plots.FailNext = true;
            try
            {
                await world.FlushDirtyPersistenceAsync().ConfigureAwait(true);
            }
            catch (Exception ex) when (ex is IOException or AggregateException)
            {
                this.Sink.Note("flush failed", ex.Message);
            }

            await world.FlushDirtyPersistenceAsync().ConfigureAwait(true);
            _clock.Now += TimeSpan.FromMinutes(25);
            step(3 * TickRate);
            Plots(px, py);
            await ActAsync(FarmActionKind.Harvest, px, py, 7).ConfigureAwait(true);
            await ActAsync(FarmActionKind.Clear, px + 1, py, 3).ConfigureAwait(true);
            step(3 * TickRate);
            await world.FlushDirtyPersistenceAsync().ConfigureAwait(true);
            await NoteStoredAsync(owner.Id, guest.Id).ConfigureAwait(true);

            // The save of a harvest is refused, its owner changes worlds still owed, and the next save is refused too.
            await ActAsync(FarmActionKind.Water, px + 2, py, 2).ConfigureAwait(true);
            _clock.Now += TimeSpan.FromMinutes(25);
            step(TickRate);
            this.Sink.Note("select", world.TrySelectHotbarSlot(Owner, 7));
            plots.FailNext = true;
            this.Sink.Note($"farm harvest {world.TryFarmAction(Owner, FarmActionKind.Harvest, px + 2, py)}");
            await world.Farming.HarvestSave.ConfigureAwait(true);
            this.Sink.Note("leaving", world.TrySnapshotAndLeaveForTransfer(Owner, out CharacterRecord? left, out _, out _));
            this.Sink.Note("owes", world.OwesCharacterSaves);
            plots.FailNext = true;
            try
            {
                await world.FlushTransferredPlayerAsync(left!).ConfigureAwait(true);
            }
            catch (Exception ex) when (ex is IOException or AggregateException)
            {
                this.Sink.Note("transfer failed", ex.Message);
            }

            this.Sink.Note("owes", world.OwesCharacterSaves);
            await world.FlushDirtyPersistenceAsync().ConfigureAwait(true);
            this.Sink.Note("owes", world.OwesCharacterSaves);
            await NoteStoredAsync(owner.Id).ConfigureAwait(true);
            this.Sink.Note("enter", world.TryEnterWorld(Owner, left!));
            State(world, Owner).IsGodMode = true;

            // ---- base defence: refused, won, lost, and cancelled by a restart. A post keeps a two-hour cooldown, so each
            // battle has an owner and a base of its own.
            (int gx, int gy) = (sx + 2, sy);
            void Blow(ulong connection)
            {
                step(TickRate);
                this.Sink.Note("select", world.TrySelectHotbarSlot(connection, 0));
                this.Sink.Note("horn", world.EnqueueAttackInput(connection, 0UL, spawn, 0));
                step(2);
                this.Sink.Note("battles", world.Defence.Battles.Count);
            }

            void Break(int x, int y) => this.Sink.Note($"break {world.Building.DamageStructureFromMonster(x, y, 1_000_000f)}", x - sx, y - sy);

            // A post two tiles east of the owner, walls above it and a watered plot two tiles below.
            void Base(CharacterRecord record, int x)
            {
                void Put(int tx, int ty, StructureKind type) => this.Sink.Note(
                    $"place {world.PlaceOwnedStructure(record.Id, tx, ty, type, StructureRotation.North)}", type, tx - sx, ty - sy);
                Put(x + 2, sy, StructureKind.GuardPost);
                Put(x + 2, sy - 1, StructureKind.WoodWall);
                Put(x + 3, sy - 1, StructureKind.WoodWall);
                Put(x, sy + 2, StructureKind.FarmPlot);
            }

            Blow(Owner);
            Base(owner, sx);
            await ActAsync(FarmActionKind.Plant, px, py, 1).ConfigureAwait(true);
            await ActAsync(FarmActionKind.Water, px, py, 2).ConfigureAwait(true);
            world.LoadBuildPermissions([(StructureOwners.OwnerIdOf(owner.Id), StructureOwners.OwnerIdOf(guest.Id))]);
            this.Sink.Note("power", State(world, Owner).Power, world.Progression.GetEquivalentStage(500UL));

            Move(world, State(world, Owner).Entity, spawn);
            Blow(Owner);
            Blow(Owner);
            this.Sink.Note("build", world.TryPlaceStructure(Owner, sx - 2, sy, StructureKind.WoodWall));
            step(30 * TickRate);
            Break(px, py);
            Break(gx, gy - 1);
            Plots(px, py);
            await ActAsync(FarmActionKind.Harvest, px, py, 7).ConfigureAwait(true);
            step(20 * TickRate);
            for (int second = 0; second < 90 && world.Defence.Battles.Count > 0; second++)
            {
                world.SlayBattleMonsters(Owner);
                step(TickRate);
            }

            this.Sink.Note("battles", world.Defence.Battles.Count);
            step(2 * TickRate);
            Plots(px, py);
            Blow(Owner);

            const ulong Second = 93UL;
            const ulong Third = 94UL;
            CharacterRecord second2 = await CreateAsync("Loser", spawn + new Vector2(40f * 32f, 0f)).ConfigureAwait(true);
            CharacterRecord third = await CreateAsync("Stopped", spawn + new Vector2(80f * 32f, 0f)).ConfigureAwait(true);
            this.Sink.Note("enter", world.TryEnterWorld(Second, second2));
            State(world, Second).IsGodMode = true;
            step(TickRate);
            Base(second2, sx + 40);
            await ActAsync(FarmActionKind.Plant, sx + 40, py, 1, Second).ConfigureAwait(true);
            await ActAsync(FarmActionKind.Water, sx + 40, py, 2, Second).ConfigureAwait(true);
            Blow(Second);
            step(10 * TickRate);
            Break(sx + 43, gy - 1);
            Break(sx + 40, py);
            step(10 * TickRate);
            Break(sx + 42, gy);
            step(3 * TickRate);
            Plots(sx + 40, py);

            this.Sink.Note("enter", world.TryEnterWorld(Third, third));
            State(world, Third).IsGodMode = true;
            step(TickRate);
            Base(third, sx + 80);
            await ActAsync(FarmActionKind.Plant, sx + 80, py, 1, Third).ConfigureAwait(true);
            await ActAsync(FarmActionKind.Water, sx + 80, py, 2, Third).ConfigureAwait(true);
            Blow(Third);
            step(15 * TickRate);
            Break(sx + 82, gy - 1);
            Break(sx + 80, py);
            step(TickRate);
            await world.FlushDirtyPersistenceAsync().ConfigureAwait(true);
            await NoteStoredAsync(owner.Id, guest.Id, second2.Id, third.Id).ConfigureAwait(true);

            world = Create();
            await world.InitializeFromStoreAsync().ConfigureAwait(true);
            step = this.Stepper(world.StepFixedTick);
            foreach ((ulong connection, Guid id) in new[] { (Owner, owner.Id), (Third, third.Id) })
            {
                CharacterRecord? back = await database.Characters.FindByIdAsync(id).ConfigureAwait(true);
                this.Sink.Note("enter", world.TryEnterWorld(connection, back!));
                State(world, connection).IsGodMode = true;
            }

            step(3 * TickRate);
            Plots(px, py);
            Plots(sx + 80, py);
            foreach ((int x, int y) in new[] { (gx, gy), (sx + 42, gy), (sx + 82, gy - 1), (sx + 80, py), (px, py) })
            {
                bool stands = world.Chunks.Buildings.TryGetStructure(x, y, out StructureTile tile);
                this.Sink.Note("structure", x - sx, y - sy, stands, stands ? tile.Type : default);
            }

            this.Sink.Note("debug", world.ApplyDebugOverrides(new WorldDebugOverrides { UseFarmField = true }));
            step(2 * TickRate);
            Plots(px, py);
            this.Sink.Note("leave", world.LeaveWorld(Owner));
            await world.FlushDirtyPersistenceAsync().ConfigureAwait(true);
            await NoteStoredAsync(owner.Id).ConfigureAwait(true);
        }
    }
}
