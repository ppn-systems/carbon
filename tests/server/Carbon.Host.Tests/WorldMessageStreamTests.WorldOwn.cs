// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Configuration;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Social;
using Carbon.Abstractions.World;
using Carbon.AI.Components;
using Carbon.Application.World;
using Carbon.Application.World.Players;
using Carbon.Combat.War;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities.Pets;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Social.GuildWars;
using Carbon.Contracts.Social.Guilds;
using Carbon.Creatures;
using Carbon.Creatures.Scaling;
using Carbon.Creatures.Spawning;
using Carbon.Items.Containers;
using Carbon.Maps.Props;
using Carbon.Maps.War;
using Carbon.Simulation.ECS;
using Carbon.Testing;
using Carbon.Simulation.ECS.Components;
using static Carbon.Testing.TestWorld;

namespace Carbon.Host.Tests;

/// <content>The features of the world's own: pets, prop regrowth and guild war.</content>
public sealed partial class WorldMessageStreamTests
{
    private sealed partial class Run
    {
        private static ItemSlot Stack(string code, ushort count = 1)
        {
            uint id = s_economy.Value.ItemRules.ItemCatalog.ResolveId(code);
            float durability = s_economy.Value.ItemRules.Items.TryGet(id, out Carbon.Items.Definitions.ItemArchetype? def) ? def.MaxDurability : 0f;
            return new ItemSlot(id, count, Durability: durability);
        }

        private AuthoritativeWorld Wild(CreatureContent creatures, Carbon.Maps.Props.Growth.PropRegrowthRules? regrowth = null) => TestWorld.Create(this.Sink, d => d with
        {
            WorldKind = Carbon.Contracts.Common.Worlds.WorldKind.Overworld,
            CharacterStore = _characters,
            WorldRows = new InMemoryWorldRowsStore(characters: _characters),
            Economy = s_economy.Value,
            Creatures = creatures,
            PropRegrowth = regrowth ?? d.PropRegrowth,
            Entropy = TestGameplayEntropy.Create(104UL),
            Time = _clock,
        });

        private Action<int> Stepper(Action tick) => ticks =>
        {
            for (int i = 0; i < ticks; i++)
            {
                _clock.Advance(TestWorld.TickStep);
                tick();
                this.Ticks++;
            }
        };

        // ---- pets ------------------------------------------------------------------------------------------------------

        private async Task PlayPetsAsync()
        {
            const ulong Hero = 41UL;
            CreatureContent creatures = TestCreatures.WithoutWanderers();
            AuthoritativeWorld world = this.Wild(creatures);
            Action<int> step = this.Stepper(world.StepFixedTick);
            Vector2 spawn = world.DefaultSpawnWorldPosition;
            int standX = (int)MathF.Floor(spawn.X / 32f);
            int standY = (int)MathF.Floor(spawn.Y / 32f);
            for (int y = standY - 6; y <= standY + 6; y++)
            {
                for (int x = standX - 6; x <= standX + 12; x++)
                {
                    world.Chunks.LayTile(x, y, new Carbon.Maps.Data.MapTile(Carbon.Maps.Biomes.BiomeKind.LushPlains, 0.5f, 0.5f, 0.5f, false, 0));
                }
            }

            Vector2 stand = new((standX + 0.5f) * 32f, (standY + 0.5f) * 32f);
            CharacterRecord record = this.Character("Tamer", "overworld", stand);
            this.Sink.Note("enter", world.TryEnterWorld(Hero, record));
            PlayerState hero = State(world, Hero);
            hero.Inventory.SetSlot(0, new ItemSlot(creatures.Pets!.Settings.TreatItem, 40));
            hero.Inventory.SetSlot(1, Stack("copper_sword"));
            hero.Inventory.SetSlot(2, Stack("wheat", 6));
            hero.Inventory.SetSlot(5, new ItemSlot(440, 1, InstanceId: 9, Durability: s_economy.Value.ItemRules.Items.TryGet(440U, out Carbon.Items.Definitions.ItemArchetype? horse) ? horse.MaxDurability : 0f));
            hero.IsGodMode = true;
            step(TickRate);

            Entity Spawn(string id, float health, MonsterRank rank = MonsterRank.Normal, float max = 100f, float tiles = 1f)
            {
                _ = creatures.Catalog.TryGetIndex(id, out ushort index);
                ScaledMonsterStats stats = new MonsterScaling(creatures.Spawning).Compute(0f, false, creatures.Catalog.GetDefinition(index));
                Entity monster = MonsterFactory.Spawn(world.Simulation, creatures.Catalog,
                    new MonsterBirth(
                        index, Position(world, hero.Entity) + new Vector2(32f * tiles, 0f), stats, creatures.Spawning.MonsterLayer,
                        creatures.Spawning.TargetLayerMask)
                    { Rank = rank });
                world.Simulation.Entities.SetHealth(monster, new HealthComponent(max * health, max));
                step(1);
                return monster;
            }

            ulong IdOf(Entity monster)
            {
                _ = world.Simulation.TryGetNetworkIdentity(monster, out NetworkIdentity identity);
                return identity.NetworkId;
            }

            void Gone(Entity monster)
            {
                if (world.Simulation.Entities.IsAlive(monster))
                {
                    world.Simulation.DespawnEntity(monster);
                }
            }

            // A beast that stands still, for the treat to find.
            Entity Beast(string id, float health, MonsterRank rank = MonsterRank.Normal)
            {
                Entity beast = Spawn(id, health, rank);
                world.Simulation.Entities.SetComponent(
                    beast,
                    world.Simulation.Entities.GetComponent<AiBrainComponent>(beast) with { AggroRadius = 0f, MoveSpeed = 0f, PatrolRadius = 0f, State = AiState.Idle });
                world.Simulation.Entities.SetHealth(beast, new HealthComponent(100f * health, 100f));
                Move(world, beast, Position(world, hero.Entity) + new Vector2(32f, 0f));
                return beast;
            }

            void Treat(Vector2 at)
            {
                this.Sink.Note("select", world.TrySelectHotbarSlot(Hero, 0));
                step(2 * TickRate);
                this.Sink.Note("treat", world.EnqueueAttackInput(Hero, 0UL, at, 0));
                step(2);
            }

            // Taming: healthy, unfought, elite, then fought and weak until one is caught.
            Treat(stand + new Vector2(32f, 0f));
            foreach ((float health, bool fought, MonsterRank rank) in new[]
            {
                (0.9f, true, MonsterRank.Normal), (0.2f, false, MonsterRank.Normal), (0.2f, true, MonsterRank.Elite),
            })
            {
                Entity beast = Beast("wild_slime", health, rank);
                if (fought)
                {
                    WorldProbe.NoteTameDamage(world, hero, IdOf(beast), 5f);
                }

                Treat(Position(world, beast));
                Gone(beast);
            }

            for (int i = 0; i < 12 && hero.Pets.Count < 2; i++)
            {
                Entity beast = Beast(i % 2 == 0 ? "wild_slime" : "frost_wolf", 0.2f);
                WorldProbe.NoteTameDamage(world, hero, IdOf(beast), 5f);
                Treat(Position(world, beast));
                Gone(beast);
            }

            foreach (ushort species in new ushort[] { 101, 131, 118, 103, 123, 102 })
            {
                bool held = false;
                for (int i = 0; i < hero.Pets.Count; i++)
                {
                    held |= hero.Pets[i].Species == species;
                }

                if (!held)
                {
                    _ = hero.Pets.TryAdd(species);
                }
            }

            this.Sink.Note("full", hero.Pets.Count);
            Treat(stand + new Vector2(32f, 0f));

            // One fight with each pet: bites, traits, kills, hunger and drops.
            for (byte slot = 0; slot < hero.Pets.Count; slot++)
            {
                this.Sink.Note("summon", world.TryPetCommand(Hero, PetAction.Summon, slot, 0));
                this.Sink.Note("select", world.TrySelectHotbarSlot(Hero, 1));
                step(3 * TickRate);
                WorldProbe.SetPet(hero.Pets[slot], experience: 39U);
                Entity foe = Spawn(slot % 2 == 0 ? "rock_golem" : "wild_slime", 1f, max: 5000f, tiles: 2f);
                for (int swing = 0; swing < 6; swing++)
                {
                    this.Sink.Note("swing", world.EnqueueAttackInput(Hero, IdOf(foe), Position(world, foe), 0));
                    step(2 * TickRate);
                }

                Gone(foe);
                WorldProbe.SetPet(hero.Pets[slot], knockedOutUntilMs: 0L);
                WorldProbe.SetPet(hero.Pets[slot], health: 1f);
                WorldProbe.SetPet(hero.Pets[slot], experience: (hero.Pets[slot].Level * 40U) - 1U);
                step(3);
                this.Strike(world, Hero, Spawn("wild_slime", 1f), step);
                Entity weak = Spawn("wild_slime", 1f, max: 1f);
                hero.Companion.Aim.NoteStruck(weak, world.CurrentTick + (20 * TickRate));
                step(5 * TickRate);
                Gone(weak);
                Move(world, hero.Entity, stand + new Vector2(12f * 32f, 0f));
                step(TickRate);
                Move(world, hero.Entity, stand);
                step(3 * TickRate);
            }

            // Feeding, both the queued command and the direct one.
            this.Sink.Note("summon", world.TryPetCommand(Hero, PetAction.Summon, 0, 0));
            WorldProbe.SetPet(hero.Pets[0], fullness: 40f);
            this.Sink.Note("feed", world.TryPetCommand(Hero, PetAction.Feed, 0, 2));
            this.Sink.Note("feed the treats", world.TryPetCommand(Hero, PetAction.Feed, 0, 0));
            this.Sink.Note("feed past the bag", world.TryPetCommand(Hero, PetAction.Feed, 0, 255));
            ValueTask<WorldMutationOutcome> queued = world.SubmitPetCommandAsync(Hero, PetAction.Feed, 0, 2);
            step(1);
            this.Sink.Note("queued feed", await queued.ConfigureAwait(true));
            WorldProbe.SetPet(hero.Pets[0], fullness: 0.01f);
            step(2 * TickRate);

            // Ridden past, knocked out, and back after the wait.
            this.Sink.Note("select", world.TrySelectHotbarSlot(Hero, 5));
            step(3);
            this.Sink.Note("select", world.TrySelectHotbarSlot(Hero, 1));
            step(3);
            WorldProbe.SetPet(hero.Pets[0], fullness: 80f);
            WorldProbe.SetPet(hero.Pets[0], health: 0.01f);
            Entity brute = Spawn("rock_golem", 1f, max: 100_000f);
            for (int i = 0; i < 30 * TickRate && hero.Companion.News.Presence != PetPresence.KnockedOut; i++)
            {
                hero.Companion.Aim.NoteStruck(brute, world.CurrentTick + TickRate);
                step(1);
            }

            Gone(brute);
            step(TickRate);
            _clock.Now += TimeSpan.FromSeconds(181);
            step(3 * TickRate);

            this.Sink.Note("dismiss", world.TryPetCommand(Hero, PetAction.Dismiss, 0, 0));
            step(2);
            this.Sink.Note("release", world.TryPetCommand(Hero, PetAction.Release, 1, 0));
            step(2);
            this.Sink.Note("release none", world.TryPetCommand(Hero, PetAction.Release, 9, 0));
            this.Sink.Note("summon", world.TryPetCommand(Hero, PetAction.Summon, 0, 0));
            step(2 * TickRate);
            hero.IsGodMode = false;
            WorldProbe.Kill(world, State(world, Hero));
            this.Sink.Note("dead", world.TryPetCommand(Hero, PetAction.Dismiss, 0, 0));
            step(TickRate);
            this.Sink.Note("leave", world.LeaveWorld(Hero));
            step(3);
            await world.FlushDirtyPersistenceAsync().ConfigureAwait(true);
            this.NoteSaved();
        }

        // ---- prop regrowth ----------------------------------------------------------------------------------------------

        private async Task PlayRegrowthAsync()
        {
            const ulong Hero = 51UL;
            CreatureContent creatures = TestCreatures.WithoutWanderers();
            AuthoritativeWorld world = this.Wild(creatures, RegrowthWorldFixture.Rules(forageSeconds: 4, deferWithinTiles: 3, bushSeconds: 6));
            Action<int> step = this.Stepper(world.StepFixedTick);
            this.Sink.Note("enter", world.TryEnterWorld(Hero, this.Character("Grower", "overworld", world.DefaultSpawnWorldPosition)));
            PlayerState hero = State(world, Hero);
            hero.Inventory.SetSlot(0, Stack("iron_axe"));
            hero.Inventory.SetSlot(1, Stack("sapling", 90));
            hero.Inventory.SetSlot(2, Stack("crystal_pickaxe"));
            hero.IsGodMode = true;
            step(TickRate);

            static Vector2 Centre(int x, int y) => new((x + 0.5f) * 32f, (y + 0.5f) * 32f);

            void Fell(int x, int y, byte toolSlot)
            {
                Move(world, hero.Entity, Centre(x, y) + new Vector2(40f, 0f));
                this.Sink.Note("select", world.TrySelectHotbarSlot(Hero, toolSlot));
                for (int i = 0; i < 600; i++)
                {
                    PropHarvestStatus(x, y, out bool gone);
                    step(1);
                    if (gone)
                    {
                        break;
                    }
                }
            }

            void PropHarvestStatus(int x, int y, out bool gone)
            {
                OpStatus status = world.TryHarvestProp(Hero, x, y).Status;
                gone = world.Chunks.Props.TryGetPropAt(x, y, out MapProp prop) && prop.Destructibility.IsDestroyed;
                if (status != OpStatus.RateLimited)
                {
                    this.Sink.Note("strike", status, x, y, gone);
                }
            }

            (int X, int Y) tree = RegrowthWorldFixture.FindProp(p => MapProp.IsTree(p.Type), outsideClearing: true);
            (int X, int Y) bush = RegrowthWorldFixture.FindProp(p => p.Type == MapPropKind.Bush, outsideClearing: true);
            (int X, int Y) boulder = RegrowthWorldFixture.FindProp(p => p.Type == MapPropKind.Boulder, outsideClearing: true);
            foreach ((int spotX, int spotY) in new[] { tree, bush, boulder })
            {
                Fell(spotX, spotY, spotX == boulder.X && spotY == boulder.Y ? (byte)2 : (byte)0);
                Move(world, hero.Entity, Centre(spotX, spotY));
                step(12 * TickRate);
                Move(world, hero.Entity, Centre(spotX, spotY) + new Vector2(64f, 0f));
                step(12 * TickRate);
                Move(world, hero.Entity, Centre(spotX + 20, spotY));
                step(30 * TickRate);
                if (world.Chunks.Props.TryGetPropAt(spotX, spotY, out MapProp back))
                {
                    this.Sink.Note(
                        back.Destructibility.IsDestroyed ? "gone" : "regrown", spotX, spotY, back.Type, back.Destructibility.CurrentDurability);
                }
            }

            // Planting: open ground round the spawn, then the refusals.
            (int spawnX, int spawnY) = world.Chunks.SpawnTile;
            Move(world, hero.Entity, Centre(spawnX, spawnY));
            this.Sink.Note("select", world.TrySelectHotbarSlot(Hero, 1));
            (int X, int Y)? planted = null;
            for (int dx = -3; dx <= 3; dx++)
            {
                for (int dy = -3; dy <= 3; dy++)
                {
                    OpStatus status = world.TryPlantSapling(Hero, spawnX + dx, spawnY + dy);
                    this.Sink.Note($"plant {status}", dx, dy);
                    planted ??= status == OpStatus.Ok ? (spawnX + dx, spawnY + dy) : null;
                }
            }

            step(2);
            if (planted is { } at)
            {
                this.Sink.Note($"plant {world.TryPlantSapling(Hero, at.X, at.Y)}");
                this.Sink.Note("plant by hand", world.EnqueueAttackInput(Hero, 0UL, Centre(at.X + 1, at.Y + 1), 0));
                step(2);
            }

            this.Sink.Note($"plant {world.TryPlantSapling(Hero, spawnX + 40, spawnY)}");
            this.Sink.Note("select", world.TrySelectHotbarSlot(Hero, 0));
            this.Sink.Note($"plant {world.TryPlantSapling(Hero, spawnX, spawnY)}");
            this.Sink.Note($"plant {world.TryPlantSapling(99UL, spawnX, spawnY)}");
            Move(world, hero.Entity, Centre(spawnX + 30, spawnY));
            step(40 * TickRate);

            // The screenshot stages, through the same rules.
            this.Sink.Note("debug", world.ApplyDebugOverrides(new WorldDebugOverrides { UseTreeStages = true, UsePlantedGrove = true }));
            Move(world, hero.Entity, Centre(spawnX, spawnY));
            step(2 * TickRate);
            for (int dy = -14; dy <= 14; dy++)
            {
                for (int dx = -14; dx <= 14; dx++)
                {
                    if (world.Chunks.Props.TryGetPropAt(spawnX + dx, spawnY + dy, out MapProp prop) && MapProp.IsTree(prop.Type))
                    {
                        this.Sink.Note("tree", dx, dy, prop.Type, prop.Destructibility.CurrentDurability);
                    }
                }
            }

            this.Sink.Note("leave", world.LeaveWorld(Hero));
            await world.FlushDirtyPersistenceAsync().ConfigureAwait(true);
            this.NoteSaved();
        }

        // ---- guild war --------------------------------------------------------------------------------------------------

        private async Task PlayWarAsync()
        {
            WorldDirectory directory = this.Directory(out _, out _);
            GuildWarFixture.FakeRoster roster = new();
            await directory.OpenGuildWarsAsync(roster, new MemoryGuildWarStore()).ConfigureAwait(true);
            _ = directory.TryGetWorld("warfield", out AuthoritativeWorld? found);
            _ = directory.TryGetWorld("skyhaven", out AuthoritativeWorld? town);
            AuthoritativeWorld field = found!;
            Action<int> step = this.Stepper(directory.StepFixedTick);

            ulong[][] guilds = [[61UL, 62UL, 63UL, 64UL], [71UL, 72UL, 73UL]];
            string[] tags = ["AAA", "BBB"];
            for (int side = 0; side < 2; side++)
            {
                GuildWarGuild guild = new(this.NextGuid(), $"Guild {tags[side]}", tags[side]);
                roster.Guilds[guild.GuildId] = guild;
                for (int i = 0; i < guilds[side].Length; i++)
                {
                    ulong connection = guilds[side][i];
                    CharacterRecord record = this.Character($"{tags[side]}{i}", "skyhaven", town!.DefaultSpawnWorldPosition, (0, "copper_sword", 1));
                    this.Sink.Note("enter", directory.TryEnterWorld(connection, record));
                    roster.Members[connection] = new GuildWarMember(
                        record.Id, connection, guild.GuildId, i == 0 ? GuildRank.Leader : GuildRank.Member,
                        _clock.Now.ToUnixTimeSeconds() - (2 * 86_400));
                    step(1);
                }
            }

            async Task CommandAsync(ulong from, GuildWarAction action, string tag = "")
            {
                ValueTask<WorldMutationOutcome> pending = directory.SubmitGuildWarCommandAsync(from, action, tag);
                step(1);
                this.Sink.Note($"war {action}", from, await pending.ConfigureAwait(true));
            }

            async Task FightAsync()
            {
                await CommandAsync(guilds[0][0], GuildWarAction.Challenge, "BBB").ConfigureAwait(true);
                await CommandAsync(guilds[1][0], GuildWarAction.Accept).ConfigureAwait(true);
                foreach (ulong connection in guilds.SelectMany(g => g))
                {
                    await CommandAsync(connection, GuildWarAction.SignUp).ConfigureAwait(true);
                }

                step(GuildWarRules.SignUpSeconds * TickRate);
                step((GuildWarRules.DeploySeconds + 2) * TickRate);
            }

            // Refused first, then a declined challenge.
            await CommandAsync(guilds[0][1], GuildWarAction.Challenge, "BBB").ConfigureAwait(true);
            await CommandAsync(guilds[0][0], GuildWarAction.Challenge, "BBB").ConfigureAwait(true);
            await CommandAsync(guilds[1][0], GuildWarAction.Decline).ConfigureAwait(true);
            // The declined challenge cools the pair off (ADR-097), or no war would follow.
            _clock.Advance(TimeSpan.FromSeconds(GuildWarRules.ChallengeCooldownSeconds));
            step(10 * TickRate);

            await FightAsync().ConfigureAwait(true);
            ulong first = guilds[0][0];
            ulong second = guilds[1][0];
            if (ReferenceEquals(directory.ResolveForConnection(first), field))
            {
                int arena = 0;
                (int x, int y) = WarfieldLayout.GetFlagTile(arena, 0);
                Move(field, State(field, first).Entity, new Vector2((x + 0.5f) * 32f, (y + 0.5f) * 32f));
                step(20 * TickRate);

                // A blow from the other side, a death by the world's own path, and a fighter who walks out.
                Move(field, State(field, second).Entity, Position(field, State(field, first).Entity) + new Vector2(24f, 0f));
                SetHealth(field, State(field, second).Entity, 1f);
                this.Sink.Note("swing", field.EnqueueAttackInput(first, 0UL, Position(field, State(field, second).Entity), 0));
                step(15 * TickRate);
                WorldProbe.Kill(field, State(field, guilds[1][1]));
                step(15 * TickRate);
                await CommandAsync(guilds[0][1], GuildWarAction.Leave).ConfigureAwait(true);
                step(8 * TickRate);
                this.Sink.Note("disconnect", directory.LeaveWorld(guilds[0][2]));
                step(TickRate);
                step(60 * TickRate);
                foreach (ulong connection in guilds[1])
                {
                    await CommandAsync(connection, GuildWarAction.Leave).ConfigureAwait(true);
                }

                step(GuildWarRules.FightSeconds * TickRate);
                step((GuildWarRules.ResultSeconds + 8) * TickRate);
            }

            this.Sink.Note("world", directory.ResolveForConnection(first).WorldId);
            await directory.FlushDirtyPersistenceAsync().ConfigureAwait(true);
            foreach (ulong connection in guilds.SelectMany(g => g))
            {
                this.Sink.Note("leave", directory.LeaveWorld(connection));
            }

            await directory.FlushDirtyPersistenceAsync().ConfigureAwait(true);
            this.NoteSaved();
        }
    }
}
