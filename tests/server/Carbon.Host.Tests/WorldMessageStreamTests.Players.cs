// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Social;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Admin;
using Carbon.Application.Parties;
using Carbon.Application.World;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Items;
using Carbon.Contracts.Social;
using Carbon.Creatures;
using Carbon.Creatures.Scaling;
using Carbon.Creatures.Spawning;
using Carbon.Economy;
using Carbon.Economy.Currency;
using Carbon.Items.Containers;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Hydrology;
using Carbon.Progression.Quests;
using Carbon.Simulation.ECS;
using Carbon.Survival.Components;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Reflection;
using System.Threading.Tasks;

namespace Carbon.Host.Tests;

/// <summary>
/// The second half of the scripted run: the features of a player and a group (quests, achievements, parties, duels,
/// survival, death, status effects, mounts, boats, water, cosiness, chat, creative mode and admin commands).
/// </summary>
public sealed partial class WorldMessageStreamTests
{
    private static readonly string[] s_playerFeatureMarks =
    [
        "quest accept", "turn in Ok", "SendQuestStatus", "achievement counters", "vitals True", "duel Invite", "DuelInvite",
        "SendStatusEffects", "fee True", "fee False", "nearby True", "creative Ok", "flight Ok", "policy", "admin SetNightEvent",
        "admin LocatePoi", "rest Ok", "respawn Ok", "Unsaddled", "BossSpawned", "LevelUp", "QuestReady", "dueling True",
        "Phase=Ended;Result=Victory", "starved True", "drowned True", "PlayerDeathSnapshot{Cause=Drowning",
    ];

    private sealed partial class Run
    {
        private const ulong Ada = 41UL;
        private const ulong Ben = 42UL;
        private const ulong Cat = 43UL;

        // The same steps a monster's gold takes: a pile spawned for anyone, then the picker's pickup.
        private void DropAndPickUpGold(AuthoritativeWorld world, ulong picker, Vector2 at, long amount)
        {
            object loot = Field(world, "_groundLoot");
            MethodInfo spawn = loot.GetType().GetMethod("SpawnCurrency")!;
            object claim = Activator.CreateInstance(spawn.GetParameters()[3].ParameterType.GetElementType()!, Guid.Empty, 0UL, 0UL, 3_000UL)!;
            IDictionary stacks = (IDictionary)loot.GetType().GetField("_byNetworkId", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(loot)!;
            HashSet<ulong> before = [.. stacks.Keys.Cast<ulong>()];
            _ = spawn.Invoke(loot, [at, CurrencyKind.Gold, amount, claim, CurrencyReason.MonsterLoot]);
            object pickup = Field(world, "_lootPickup");
            lock (Field(world, "_gate"))
            {
                _ = pickup.GetType().GetMethod("TryPickup")!.Invoke(
                    pickup, [State(world, picker), stacks.Keys.Cast<ulong>().Single(id => !before.Contains(id)), 10_000f]);
            }
        }

        private async Task PlayPlayerFeaturesAsync()
        {
            CreatureContent creatures = CreatureContent.LoadDefault();
            creatures.Spawning.BaseCellCap = 0;
            AchievementProbe achievements = new();
            PartyFixture.FakeNotices notices = new();
            PartyService parties = new(new PartyRules(), new PartyFixture.FakeSink(), notices, time: _clock);
            static string Config(string file) => File.ReadAllText(Path.Combine(GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!, file));
            Carbon.Survival.Config.NeedsConfig needsConfig = Carbon.Survival.Config.NeedsConfig.LoadFromJson(Config("needs.json"));
            AuthoritativeWorld world = new(new AuthoritativeWorldDependencies
            {
                WorldSeed = 1337UL,
                TileSize = 32f,
                Frequency = 0.0008f,
                TickRate = TickRate,
                ChunkDeltaStore = Substitute.For<IChunkDeltaStore>(),
                CharacterStore = _characters,
                OutboundSink = this.Sink,
                Economy = s_economy.Value,
                Creatures = creatures,
                NeedsConfig = needsConfig,
                FoodCatalog = Carbon.Survival.Food.FoodCatalog.LoadFromJson(Config("food.json"), needsConfig.FoodMax),
                Entropy = TestGameplayEntropy.Create(909UL),
                Time = _clock,
                Logger = NullLogger.Instance,
            })
            {
                Achievements = achievements.Ledger,
                Parties = parties,
                Notices = notices,
            };

            void Step(int ticks)
            {
                for (int i = 0; i < ticks; i++)
                {
                    _clock.Tick();
                    world.StepFixedTick();
                    this.Ticks++;
                }
            }

            Vector2 spawn = world.DefaultSpawnWorldPosition;
            int standX = (int)MathF.Floor(spawn.X / 32f);
            int standY = (int)MathF.Floor(spawn.Y / 32f);

            // A meadow, a lake east of it from shallow to abyss.
            for (int y = standY - 6; y <= standY + 10; y++)
            {
                for (int x = standX - 8; x <= standX + 40; x++)
                {
                    int east = x - (standX + 12);
                    float depth = east < 3 ? 0.02f : east < 8 ? 0.08f : east < 14 ? 0.16f : 0.3f;
                    world.Chunks.SetTileAtWorld(x, y, east >= 0
                        ? new MapTile(BiomeKind.ShallowWater, WaterDepth.ToElevation(depth), 0.5f, 0.5f, false, 0)
                        : new MapTile(BiomeKind.LushPlains, 0.5f, 0.5f, 0.5f, false, 0));
                }
            }

            Vector2 TileCentre(int dx, int dy) => new((standX + dx + 0.5f) * 32f, (standY + dy + 0.5f) * 32f);
            Vector2 stand = TileCentre(0, 0);
            uint Id(string code) => s_economy.Value.ItemRules.ItemCatalog.ResolveId(code);
            Entity Hero(ulong connection) => State(world, connection).Entity;
            void Place(ulong connection, Vector2 at)
            {
                Move(world, Hero(connection), at);
                world.Simulation.Entities.SetVelocity(Hero(connection), new Carbon.Simulation.ECS.Components.Velocity2D(0f, 0f, 5f));
            }

            void Heal(ulong connection) => SetHealth(world, Hero(connection), world.Simulation.Entities.GetHealth(Hero(connection)).Max);

            void Give(ulong connection, int slot, string code, int count)
            {
                uint id = Id(code);
                float durability = s_economy.Value.ItemRules.Items.TryGet(id, out Carbon.Items.Definitions.ItemArchetype? def) ? def.MaxDurability : 0f;
                State(world, connection).Inventory.SetSlot(slot, new ItemSlot(id, count, Durability: durability));
            }

            void Walk(ulong connection, Vector2 direction, int ticks, bool sprint = false, bool jump = false)
            {
                for (int i = 0; i < ticks; i++)
                {
                    world.EnqueueMoveInput(connection, State(world, connection).LastClientTick + 1U, direction, sprint, jump && i == 0);
                    Step(1);
                }
            }

            Entity Spawn(Vector2 at, int definition = 0, MonsterRank rank = MonsterRank.Normal)
            {
                MonsterScaling scaling = new(creatures.Spawning);
                ScaledMonsterStats stats = scaling.Compute(0f, false, creatures.Catalog.GetDefinition((ushort)definition));
                return MonsterFactory.Spawn(
                    world.Simulation, creatures.Catalog, (ushort)definition, at, in stats,
                    creatures.Spawning.MonsterLayer, creatures.Spawning.TargetLayerMask, rankOverride: rank);
            }

            void Clear()
            {
                foreach (Entity monster in Monsters(world))
                {
                    world.Simulation.DespawnEntity(monster);
                }

                Step(1);
            }

            async Task AdminAsync(WorldAdminActionKind kind, ulong actor, ulong target = 0UL, string s0 = "", float f0 = 0f, float f1 = 0f,
                long i0 = 0L, long i1 = 0L, bool flag = false)
            {
                ValueTask<WorldAdminOutcome> pending = world.SubmitAdminActionAsync(
                    new WorldAdminRequest(kind, actor, target, s0, string.Empty, f0, f1, i0, i1, flag));
                Step(1);
                this.Sink.Note($"admin {kind}", await pending.ConfigureAwait(true));
            }

            CharacterRecord[] records =
            [
                this.Character("Ada", "overworld", stand, (0, "wood_sword", 1), (1, "cooked_meat", 6), (2, "raw_meat", 8), (3, "brown_horse", 1), (4, "wood_boat", 1)),
                this.Character("Ben", "overworld", stand + new Vector2(32f, 0f), (0, "wood_sword", 1), (1, "grey_wolf", 1)),
                this.Character("Cat", "overworld", stand + new Vector2(0f, 48f), (0, "wood_sword", 1)),
            ];
            ulong[] connections = [Ada, Ben, Cat];
            for (int i = 0; i < connections.Length; i++)
            {
                this.Sink.Note("enter", world.TryEnterWorld(connections[i], records[i]));
                parties.OnPlayerEntered(connections[i], records[i].Id, records[i].Name, connections[i]);
                Step(1);
            }

            Clear();

            // ---- quests: accept, track, deeds, turn in ----
            this.Sink.Note("quest accept", world.TryAcceptQuest(Ada));
            this.Sink.Note("quest track", world.TryTrackQuest(Ada, false), world.TryTrackQuest(Ada, true));
            QuestCatalog chain = QuestCatalog.Embedded;
            for (int quest = 0; quest < chain.Count; quest++)
            {
                State(world, Ada).Quest = new CharacterQuest(quest, Accepted: false, Progress: 0L, Hidden: false);
                this.Sink.Note("quest accept", world.TryAcceptQuest(Ada));
                this.Sink.Note("turn in early", world.TryTurnInQuest(Ada, 0UL));
                State(world, Ada).Quest = State(world, Ada).Quest with { Progress = chain[quest].Count };
                ValueTask<WorldMutationOutcome> turnIn = world.SubmitQuestTurnInAsync(Ada, 0UL);
                Step(1);
                this.Sink.Note($"turn in {(await turnIn.ConfigureAwait(true)).Status}");
            }

            this.Sink.Note("quest over", world.TryAcceptQuest(Ada));
            for (int quest = 0; quest < chain.Count; quest++)
            {
                if (chain[quest].Kind is not (QuestGoalKind.Kill or QuestGoalKind.Sleep or QuestGoalKind.Gather or QuestGoalKind.Realm or QuestGoalKind.Reach))
                {
                    continue;
                }

                State(world, Ada).Quest = new CharacterQuest(quest, Accepted: false, Progress: 0L, Hidden: false);
                ValueTask<WorldMutationOutcome> accept = world.SubmitQuestAcceptAsync(Ada);
                ValueTask<WorldMutationOutcome> track = world.SubmitQuestTrackAsync(Ada, true);
                Step(1);
                this.Sink.Note("queued quest", await accept.ConfigureAwait(true), await track.ConfigureAwait(true));
            }

            // A kill quest advanced by real kills, shared by the party.
            State(world, Ada).Quest = new CharacterQuest(2, Accepted: true, Progress: 0L, Hidden: false);
            parties.Command(Ada, PartyAction.Invite, "Ben");
            notices.Answer(Ben, accept: true);
            parties.Command(Ada, PartyAction.Invite, "Cat");
            notices.Answer(Cat, accept: true);

            // ---- achievements, parties: shared kills, gold and vitals ----
            for (int i = 0; i < 14; i++)
            {
                Place(Ada, stand);
                Place(Ben, stand + new Vector2(0f, 40f));
                Place(Cat, stand + new Vector2(0f, 80f));
                Heal(Ada);
                Entity monster = Spawn(stand + new Vector2(24f, 0f), i % 3, i == 13 ? MonsterRank.Boss : MonsterRank.Normal);
                Step(1);
                this.Strike(world, Ada, monster, Step);
                Step(20);
                Give(Ada, 0, "wood_sword", 1);
            }

            this.Sink.Note($"vitals {world.TryReadPartyVitals(Ben, out PartyVitalsSnapshot vitals)}", vitals);
            this.Sink.Note($"vitals {world.TryReadPartyVitals(999UL, out PartyVitalsSnapshot none)}", none);
            Step(2 * TickRate);
            Clear();

            // A pile of monster gold split between the members beside the picker.
            Place(Ada, stand);
            Place(Ben, stand + new Vector2(0f, 40f));
            this.DropAndPickUpGold(world, Ada, Position(world, Hero(Ada)), 91L);
            Step(2);

            // Construction: the finished structure counts for its owner's quest and achievements.
            State(world, Ada).Quest = new CharacterQuest(
                Enumerable.Range(0, chain.Count).First(q => chain[q].Id == "first_fire"), Accepted: true, Progress: 0L, Hidden: false);
            Give(Ada, 0, "wood_hammer", 1);
            Give(Ada, 5, "wood_log", 8);
            this.Sink.Note("select", world.TrySelectHotbarSlot(Ada, 0));
            this.Sink.Note("build", world.TryPlaceStructure(Ada, standX - 2, standY, StructureKind.Campfire));
            Step(400);
            Give(Ada, 0, "wood_sword", 1);

            // ---- chat: nearby, fees, notices ----
            List<ulong> near = [];
            ValueTask<bool> nearby = world.CollectNearbyPlayersAsync(Ada, 100f, near);
            ValueTask<bool> missing = world.CollectNearbyPlayersAsync(999UL, 100f, []);
            ValueTask<bool> broke = world.TryChargeDiamondsAsync(Ada, 5);
            Step(1);
            this.Sink.Note($"nearby {await nearby.ConfigureAwait(true)}", near.OrderBy(c => c).ToArray(), await missing.ConfigureAwait(true));
            this.Sink.Note($"fee {await broke.ConfigureAwait(true)}");
            await AdminAsync(WorldAdminActionKind.ModifyDiamond, Ada, i0: 20).ConfigureAwait(true);
            await AdminAsync(WorldAdminActionKind.ModifyGold, Ada, i0: 5000).ConfigureAwait(true);
            ValueTask<bool> paid = world.TryChargeDiamondsAsync(Ada, 5);
            ValueTask<bool> gold = world.TryChargeGoldAsync(Ada, 100);
            Step(1);
            this.Sink.Note($"fee {await paid.ConfigureAwait(true)}", await gold.ConfigureAwait(true), world.GuildCreateGold, world.GuildConfig.CreateGold);

            // ---- survival: meals, rest, rooms, spoilage, starvation ----
            world.Chunks.Buildings.ForcePlaceStructure(standX - 5, standY + 6, StructureKind.WoodBed);
            for (int dx = -7; dx <= -3; dx++)
            {
                world.Chunks.Buildings.ForcePlaceStructure(standX + dx, standY + 4, StructureKind.WoodWall);
                world.Chunks.Buildings.ForcePlaceStructure(standX + dx, standY + 8, StructureKind.WoodWall);
                for (int dy = 5; dy <= 7; dy++)
                {
                    if (dx is -7 or -3)
                    {
                        world.Chunks.Buildings.ForcePlaceStructure(standX + dx, standY + dy, StructureKind.WoodWall);
                    }
                    else if (dx != -5 || dy != 6)
                    {
                        world.Chunks.Buildings.ForcePlaceStructure(standX + dx, standY + dy, StructureKind.WoodFloor);
                    }
                }
            }

            void Hunger(ulong connection, float food, float rest)
            {
                ref NeedsComponent needs = ref world.Simulation.Entities.GetComponent<NeedsComponent>(Hero(connection));
                needs.Food = food;
                needs.Rest = rest;
            }

            for (int i = 0; i < 6; i++)
            {
                Hunger(Ada, 10f, 50f);
                Place(Ada, stand);
                this.Sink.Note("select", world.TrySelectHotbarSlot(Ada, (byte)(i < 3 ? 1 : 2)));
                Step(TickRate);
                this.Sink.Note("eat", world.EnqueueAttackInput(Ada, 0UL, stand + new Vector2(10f, 0f), (byte)(i < 3 ? 1 : 2)));
                if (i == 1)
                {
                    Step(5);
                    Entity biter = Spawn(stand + new Vector2(16f, 0f));
                    Step(2 * TickRate);
                    world.Simulation.DespawnEntity(biter);
                    Heal(Ada);
                }
                else if (i == 2)
                {
                    Step(5);
                    Give(Ada, 1, "raw_meat", 3);
                }

                Step(6 * TickRate);
                Give(Ada, 1, "cooked_meat", 6);
            }

            Place(Ada, TileCentre(-6, 6));
            Hunger(Ada, 80f, 20f);
            Step(2);
            this.Sink.Note($"rest {world.TrySetResting(Ada, true)}", State(world, Ada).RestMode);
            Step(12 * TickRate);
            ValueTask<WorldMutationOutcome> stand1 = world.SubmitSetRestingAsync(Ada, false);
            Step(1);
            this.Sink.Note("queued stand", await stand1.ConfigureAwait(true));
            this.Sink.Note($"rest {world.TrySetResting(Ada, true)}");
            Step(TickRate);
            Walk(Ada, new Vector2(1f, 0f), 3);
            Place(Ada, stand);
            this.Sink.Note($"rest {world.TrySetResting(Ada, true)}", State(world, Ada).RestMode);
            Step(3 * TickRate);
            this.Sink.Note($"rest {world.TrySetResting(Ada, false)}", world.TrySetResting(999UL, true));

            Hunger(Cat, 0f, 0f);
            SetHealth(world, Hero(Cat), 3f);
            for (int i = 0; i < 90 * TickRate && !world.IsPlayerDead(Cat); i += TickRate)
            {
                Step(TickRate);
            }

            this.Sink.Note("starved", world.IsPlayerDead(Cat));

            // ---- death and respawn ----
            this.Sink.Note($"respawn {world.TryRespawn(Cat)}");
            Step(2);
            this.Sink.Note($"respawn {world.TryRespawn(Cat)}", world.TryRespawn(Cat, (RespawnMode)99));
            await AdminAsync(WorldAdminActionKind.KillTarget, Ada, Ada).ConfigureAwait(true);
            this.Sink.Note("dead", world.IsPlayerDead(Ada));
            ValueTask<WorldMutationOutcome> inPlace = world.SubmitRespawnAsync(Ada, RespawnMode.InPlaceWithDiamond);
            Step(1);
            this.Sink.Note("queued respawn", await inPlace.ConfigureAwait(true));
            await AdminAsync(WorldAdminActionKind.KillTarget, Ada, Ben).ConfigureAwait(true);
            this.Sink.Note($"respawn {world.TryRespawn(Ben, RespawnMode.InPlaceWithDiamond)}");
            this.Sink.Note($"respawn {world.TryRespawn(Ben)}");
            Step(2);

            // ---- status effects ----
            Place(Ada, stand);
            Place(Ben, stand + new Vector2(48f, 0f));
            await AdminAsync(WorldAdminActionKind.ApplyStatusEffect, Ada, Ada, "bleeding", 6f, i0: 2).ConfigureAwait(true);
            await AdminAsync(WorldAdminActionKind.ApplyStatusEffect, Ada, Ada, "poisoned", 6f).ConfigureAwait(true);
            Step(8 * TickRate);
            Entity bleeder = Spawn(stand + new Vector2(200f, 0f));
            Step(1);
            _ = world.StatusService.Attach(bleeder);
            _ = world.StatusService.Apply(
                bleeder, world.StatusRules.Catalog.TryGetByKey("bleeding", out Carbon.Combat.Statuses.Config.StatusEffectDefinition bleeding) ? bleeding : default!,
                Hero(Ada), Carbon.Combat.Statuses.StatusSource.Skill, 0, 20f, level: 5);
            SetHealth(world, bleeder, 6f);
            Step(10 * TickRate);
            SetHealth(world, Hero(Cat), 4f);
            await AdminAsync(WorldAdminActionKind.ApplyStatusEffect, Ada, Cat, "burning", 20f, i0: 5).ConfigureAwait(true);
            Step(10 * TickRate);
            this.Sink.Note("bled", world.IsPlayerDead(Cat), world.TryRespawn(Cat));
            Step(2);
            Clear();

            // ---- duels ----
            async Task DuelAsync(ulong from, ulong to, DuelAction action)
            {
                ValueTask<WorldMutationOutcome> pending = world.Duels.SubmitDuelCommandAsync(from, action, State(world, to).Session.PlayerNetworkId);
                Step(1);
                this.Sink.Note($"duel {action}", await pending.ConfigureAwait(true));
            }

            for (int round = 0; round < 3; round++)
            {
                foreach (ulong connection in connections)
                {
                    Heal(connection);
                }

                Place(Ada, stand);
                Place(Ben, stand + new Vector2(32f, 0f));
                Place(Cat, stand + new Vector2(0f, 200f));
                Clear();
                Step(12 * TickRate); // out of combat
                Give(Ada, 0, "wood_sword", 1);
                this.Sink.Note("alive", world.IsPlayerDead(Ada), world.IsPlayerDead(Ben));
                this.Sink.Note("select", world.TrySelectHotbarSlot(Ada, 0), world.TrySelectHotbarSlot(Ben, (byte)(round == 0 ? 1 : 0)));
                await DuelAsync(Ada, Ben, DuelAction.Invite).ConfigureAwait(true);
                if (round == 1)
                {
                    notices.Answer(Ben, accept: true);
                    Step(1);
                }
                else
                {
                    await DuelAsync(Ben, Ada, DuelAction.Accept).ConfigureAwait(true);
                }

                this.Sink.Note($"dueling {world.IsDueling(Ada)}", world.IsDueling(Ben));
                Step(4 * TickRate);
                if (round == 0)
                {
                    for (int i = 0; i < 1500 && world.IsDueling(Ben); i++)
                    {
                        _ = world.EnqueueAttackInput(Ada, State(world, Ben).Session.PlayerNetworkId, Position(world, Hero(Ben)), 0);
                        Step(1);
                        Move(world, Hero(Ben), Position(world, Hero(Ada)) + new Vector2(32f, 0f));
                    }
                }
                else if (round == 1)
                {
                    _ = world.StatusService.Apply(Hero(Ben), bleeding, Hero(Ada), Carbon.Combat.Statuses.StatusSource.Skill, 0, 60f, level: 8);
                    SetHealth(world, Hero(Ben), 1.5f);
                    Step(20 * TickRate);
                }
                else
                {
                    Entity biter = Spawn(Position(world, Hero(Ben)) + new Vector2(16f, 0f));
                    Step(3 * TickRate);
                    world.Simulation.DespawnEntity(biter);
                }

                this.Sink.Note("dueling", world.IsDueling(Ada), world.IsDueling(Ben));
                Step(65 * TickRate);
            }

            Clear();

            // ---- mounts ----
            foreach (ulong connection in connections)
            {
                Heal(connection);
                Hunger(connection, 100f, 100f);
            }

            Place(Ada, stand);
            Give(Ada, 3, "brown_horse", 1);
            this.Sink.Note("select", world.TrySelectHotbarSlot(Ada, 3));
            for (int i = 0; i < 70; i++)
            {
                Place(Ada, stand);
                Walk(Ada, new Vector2(0f, 1f), TickRate, sprint: true, jump: i == 1);
            }

            Entity thrower = Spawn(Position(world, Hero(Ada)) + new Vector2(16f, 0f));
            for (int i = 0; i < 6 * TickRate && !notices.Lines.Any(l => l.Kind == SystemNoticeKind.Unsaddled) && i < 90; i++)
            {
                Step(1);
                Heal(Ada);
            }

            Step(2 * TickRate);
            world.Simulation.DespawnEntity(thrower);
            Walk(Ada, new Vector2(0f, 1f), 10);
            Step(8 * TickRate);

            // ---- boats and water ----
            Place(Ada, TileCentre(20, 0));
            this.Sink.Note("select", world.TrySelectHotbarSlot(Ada, 4));
            for (int i = 0; i < 65; i++)
            {
                Place(Ada, TileCentre(20, 0));
                Walk(Ada, new Vector2(1f, 0f), TickRate, sprint: true);
            }

            Entity shark = Spawn(Position(world, Hero(Ada)) + new Vector2(16f, 0f));
            Step(3 * TickRate);
            world.Simulation.DespawnEntity(shark);
            Heal(Ada);
            Place(Ben, TileCentre(30, 2));
            for (int i = 0; i < 90 && !world.IsPlayerDead(Ben); i++)
            {
                Step(TickRate);
                _ = world.TryGetOxygen(Ben, out float oxygen, out SwimState swim);
                this.Sink.Note("oxygen", oxygen, swim);
            }

            this.Sink.Note("drowned", world.IsPlayerDead(Ben), world.TryGetOxygen(999UL, out _, out _), world.WaterRules.MaxOxygenSeconds);
            this.Sink.Note($"respawn {world.TryRespawn(Ben)}");
            Place(Ada, stand);
            Step(2 * TickRate);
            Clear();

            // ---- creative mode ----
            async Task SpawnItemAsync(ulong connection, ushort item, ushort quantity, ushort slot, CreativeInventoryOp op)
            {
                ValueTask<WorldMutationOutcome> pending = world.SubmitCreativeSpawnItemAsync(connection, item, quantity, slot, op);
                Step(1);
                this.Sink.Note("queued creative", await pending.ConfigureAwait(true));
                this.Sink.Note($"creative {world.TryCreativeSpawnItem(connection, item, quantity, slot, op)}");
            }

            this.Sink.Note($"creative {world.TryCreativeSpawnItem(Cat, 1, 1, 0, CreativeInventoryOp.AddToBag)}", world.TrySetCreativeFlight(Cat, true));
            await AdminAsync(WorldAdminActionKind.SetGameMode, Ada, Cat, i0: 1).ConfigureAwait(true);
            await SpawnItemAsync(Cat, (ushort)Id("wood_plank"), 500, 0, CreativeInventoryOp.AddToBag).ConfigureAwait(true);
            await SpawnItemAsync(Cat, (ushort)Id("copper_sword"), 1, 0, CreativeInventoryOp.SetSlot).ConfigureAwait(true);
            await SpawnItemAsync(Cat, 0, 0, 0, CreativeInventoryOp.SetSlot).ConfigureAwait(true);
            await SpawnItemAsync(Cat, 0, 0, 999, CreativeInventoryOp.SetSlot).ConfigureAwait(true);
            await SpawnItemAsync(Cat, 0, 0, 0, CreativeInventoryOp.ClearBackpack).ConfigureAwait(true);
            ValueTask<WorldMutationOutcome> fly = world.SubmitCreativeFlightAsync(Cat, true);
            Step(1);
            this.Sink.Note("queued flight", await fly.ConfigureAwait(true));
            Walk(Cat, new Vector2(1f, 0f), 30, sprint: true);
            this.Sink.Note($"flight {world.TrySetCreativeFlight(Cat, false)}", world.TrySetCreativeFlight(Cat, true));
            Step(TickRate);
            world.ConfigureAccessPolicy(singleplayerMode: true, GameMode.Survival, null, roleTracker: null);
            this.Sink.Note("policy", world.EnforceSingleplayerGameModePolicy(allowCheats: false, GameMode.Survival, GameMode.Creative));
            this.Sink.Note("policy", world.EnforceSingleplayerGameModePolicy(allowCheats: true, GameMode.Survival, GameMode.Creative));
            Step(2);
            this.Sink.Note("policy", world.EnforceSingleplayerGameModePolicy(allowCheats: false, GameMode.Survival));
            Step(2 * TickRate);

            // ---- admin commands ----
            Place(Ada, stand);
            Place(Ben, stand + new Vector2(64f, 0f));
            this.Sink.Note("context", world.TryGetPlayerContext(Ada, out string context, out int level), context, level);
            this.Sink.Note("context", world.TryGetPlayerContext(0UL, out _, out _), world.TryGetPlayerContext(999UL, out _, out _));
            this.Sink.Note("ids", world.WorldIds.ToArray(), world.GetWorldSeed(), world.GetEnvironmentSnapshot());
            this.Sink.Note("elsewhere", await world.SubmitAdminActionAsync(new WorldAdminRequest(WorldAdminActionKind.QueryTime, Ada), "nowhere").ConfigureAwait(true));
            await AdminAsync(WorldAdminActionKind.QueryPosition, Ada).ConfigureAwait(true);
            await AdminAsync(WorldAdminActionKind.TeleportToCoords, Ada, f0: standX + 3, f1: standY + 3).ConfigureAwait(true);
            await AdminAsync(WorldAdminActionKind.TeleportToPlayer, Ada, i0: (long)Ben).ConfigureAwait(true);
            await AdminAsync(WorldAdminActionKind.TeleportToSpawn, Ada).ConfigureAwait(true);
            await AdminAsync(WorldAdminActionKind.ResolvePlayerSelector, Ada, s0: "@a").ConfigureAwait(true);
            await AdminAsync(WorldAdminActionKind.GiveItem, Ada, s0: "wood_plank", i0: 700).ConfigureAwait(true);
            await AdminAsync(WorldAdminActionKind.GiveItem, Ada, s0: "copper_sword", i0: 60).ConfigureAwait(true);
            await AdminAsync(WorldAdminActionKind.EnchantHeldItem, Ada, s0: "sharpness").ConfigureAwait(true);
            await AdminAsync(WorldAdminActionKind.RepairAll, Ada).ConfigureAwait(true);
            await AdminAsync(WorldAdminActionKind.ClearInventory, Ada).ConfigureAwait(true);
            await AdminAsync(WorldAdminActionKind.AddExperience, Ada, i0: 500000).ConfigureAwait(true);
            await AdminAsync(WorldAdminActionKind.SetLevel, Ada, i0: 25).ConfigureAwait(true);
            await AdminAsync(WorldAdminActionKind.SummonCreature, Ada, s0: creatures.Catalog.GetDefinition(0).Id, i0: 3).ConfigureAwait(true);
            await AdminAsync(WorldAdminActionKind.KillTarget, Ada, s0: "monsters").ConfigureAwait(true);
            await AdminAsync(WorldAdminActionKind.KillTarget, Ada, s0: "@a").ConfigureAwait(true);
            await AdminAsync(WorldAdminActionKind.HealPlayer, Ada, Ada).ConfigureAwait(true);
            await AdminAsync(WorldAdminActionKind.HealPlayer, Ada, Ben).ConfigureAwait(true);
            await AdminAsync(WorldAdminActionKind.HealPlayer, Ada, Cat).ConfigureAwait(true);
            await AdminAsync(WorldAdminActionKind.FeedPlayer, Ada).ConfigureAwait(true);
            await AdminAsync(WorldAdminActionKind.ClearStatusEffects, Ada).ConfigureAwait(true);
            await AdminAsync(WorldAdminActionKind.ToggleGodMode, Ada, i0: -1).ConfigureAwait(true);
            await AdminAsync(WorldAdminActionKind.ToggleGodMode, Ada, flag: false).ConfigureAwait(true);
            await AdminAsync(WorldAdminActionKind.SetTime, Ada, f0: 22f).ConfigureAwait(true);
            await AdminAsync(WorldAdminActionKind.AddTime, Ada, i0: 300).ConfigureAwait(true);
            await AdminAsync(WorldAdminActionKind.FreezeTime, Ada, flag: true).ConfigureAwait(true);
            await AdminAsync(WorldAdminActionKind.QueryTime, Ada).ConfigureAwait(true);
            await AdminAsync(WorldAdminActionKind.SetWeather, Ada).ConfigureAwait(true);
            await AdminAsync(WorldAdminActionKind.QueryMoon, Ada).ConfigureAwait(true);
            await AdminAsync(WorldAdminActionKind.SetMoon, Ada, i0: 5).ConfigureAwait(true);
            await AdminAsync(WorldAdminActionKind.SetNightEvent, Ada, i0: 1).ConfigureAwait(true);
            await AdminAsync(WorldAdminActionKind.LocatePoi, Ada, s0: "village").ConfigureAwait(true);
            Step(5 * TickRate);

            foreach (ulong connection in connections)
            {
                this.Sink.Note("leave", world.LeaveWorld(connection));
                parties.OnPlayerLeft(connection);
                Step(2);
            }

            await world.FlushDirtyPersistenceAsync().ConfigureAwait(true);
            this.NoteSaved();
            await achievements.Ledger.FlushAsync().ConfigureAwait(true);
            foreach (CharacterRecord record in records)
            {
                CharacterAchievementRecord? stored = await achievements.Store.LoadAsync(record.Id).ConfigureAwait(true);
                this.Sink.Note("achievement counters", stored?.Counters);
            }

            foreach ((ulong connection, SystemNoticeKind kind, string[] args) in notices.Lines)
            {
                this.Sink.Note("offered", connection, kind, args);
            }
        }
    }
}
