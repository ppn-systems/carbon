// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Application.World;
using Carbon.Contracts.Entities.Presence;
using Carbon.Creatures;
using Carbon.Creatures.Scaling;
using Carbon.Creatures.Spawning;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Creatures.Components;
using Carbon.Items.Enchanting;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Simulation.ECS;
using Carbon.Testing;
using static Carbon.Testing.TestWorld;

namespace Carbon.Host.Tests;

/// <content>Every monster kind against a player who fights back with blade, bow, staff and skills.</content>
public sealed partial class WorldMessageStreamTests
{
    private sealed partial class Run
    {
        private async Task PlayBattleAsync()
        {
            const ulong Fighter = 61UL;
            const ulong Watcher = 62UL;
            CreatureContent creatures = TestCreatures.WithoutWanderers();
            AuthoritativeWorld world = TestWorld.Create(this.Sink, d => d with
            {
                CharacterStore = _characters,
                WorldRows = new InMemoryWorldRowsStore(characters: _characters),
                Economy = s_economy.Value,
                Creatures = creatures,
                Entropy = TestGameplayEntropy.Create(131UL),
                Time = _clock,
            });

            void Step(int ticks)
            {
                for (int i = 0; i < ticks; i++)
                {
                    _clock.Advance(TestWorld.TickStep);

                    // A map picked up in the fight is used by the next swing of its slot: the search it starts on the
                    // thread pool ends before the tick that asks for it, so the circle always comes on the same tick.
                    world.WaitForTreasureWorkAsync().GetAwaiter().GetResult();
                    world.StepFixedTick();
                    this.Ticks++;
                }
            }

            Vector2 spawn = world.DefaultSpawnWorldPosition;
            Vector2 stand = spawn + new Vector2(120f * 32f, 0f);
            int standX = (int)MathF.Floor(stand.X / 32f);
            int standY = (int)MathF.Floor(stand.Y / 32f);
            for (int y = standY - 8; y <= standY + 8; y++)
            {
                for (int x = standX - 10; x <= standX + 10; x++)
                {
                    world.Chunks.LayTile(x, y, new MapTile(BiomeKind.LushPlains, 0.5f, 0.5f, 0.5f, false, 0));
                }
            }

            stand = new((standX + 0.5f) * 32f, (standY + 0.5f) * 32f);
            ItemSlot plate = Item("iron_chestplate") with { Enchantments = new ItemEnchantments(15UL | (5UL << 8), 1) };
            (int, ItemSlot)[] arms =
            [
                (0, Item("emberite_saber")), (1, Item("crystal_bow")), (2, Item("crystal_staff")), (3, Item("iron_axe")),
                (4, Item("scroll_whirlwind")), (5, Item("scroll_arcane_nova")), (6, Item("scroll_vital_surge")), (7, Item("scroll_shadow_dash")),
                (8, Item("scroll_venom_volley")), (9, Item("scroll_flame_burst")), (PlayerInventoryLayout.ChestSlot, plate),
            ];
            this.Sink.Note("enter", world.TryEnterWorld(Fighter, this.Crafter("Fighter", "overworld", stand, arms)));
            this.Sink.Note("enter", world.TryEnterWorld(Watcher, this.Crafter("Watcher", "overworld", stand + new Vector2(0f, 96f))));
            Step(TickRate);
            for (byte slot = 4; slot <= 8; slot++)
            {
                this.Sink.Note("select", world.TrySelectHotbarSlot(Fighter, slot));
                this.Sink.Note("learn", world.EnqueueAttackInput(Fighter, 0UL, stand + new Vector2(40f, 0f), 0));
                Step(TickRate);
            }

            MonsterScaling scaling = new(creatures.Spawning);
            MonsterRank[] ranks = [MonsterRank.Normal, MonsterRank.Champion, MonsterRank.Mythic, MonsterRank.Boss];
            int kinds = creatures.Catalog.Definitions.Length;
            for (ushort index = 0; index < kinds; index++)
            {
                MonsterRank rank = ranks[index % ranks.Length];
                ScaledMonsterStats stats = scaling.Compute(0f, false, creatures.Catalog.GetDefinition(index));
                Entity monster = MonsterFactory.Spawn(world.Simulation, creatures.Catalog,
                    new MonsterBirth(index, stand + new Vector2(30f, 0f), stats, creatures.Spawning.MonsterLayer, creatures.Spawning.TargetLayerMask)
                    { Rank = rank, AffixMask = (byte)(index % 16), Traits = index % 3 == 0 ? MonsterTraits.RareProc : MonsterTraits.None });
                byte weapon = (byte)(index % 4);
                this.Sink.Note("select", world.TrySelectHotbarSlot(Fighter, weapon));
                for (int round = 0; round < 14 && world.Simulation.Entities.IsAlive(monster); round++)
                {
                    if (!world.IsPlayerDead(Fighter))
                    {
                        Move(world, State(world, Fighter).Entity, stand);
                        SetHealth(world, State(world, Fighter).Entity, world.Simulation.Entities.GetHealth(State(world, Fighter).Entity).Max);
                        State(world, Fighter).CurrentMana = State(world, Fighter).Stats.MaxMana;
                        Vector2 at = world.Simulation.Entities.GetTransform(monster).Position;
                        this.Sink.Note("attack", world.EnqueueAttackInput(Fighter, 0UL, at, (byte)(round % 3 == 2 ? 1 + (round % 4) : 0)));
                    }

                    Step(20);
                }

                Step(4 * TickRate);
                if (world.Simulation.Entities.IsAlive(monster))
                {
                    if (!world.IsPlayerDead(Fighter))
                    {
                        this.Strike(world, Fighter, monster, Step);
                        this.Sink.Note("select", world.TrySelectHotbarSlot(Fighter, weapon));
                    }

                    world.Simulation.DespawnEntity(monster);
                }

                Step(2);
                if (world.IsPlayerDead(Fighter))
                {
                    ValueTask<WorldMutationOutcome> respawn = world.SubmitRespawnAsync(Fighter);
                    Step(1);
                    this.Sink.Note("respawn", await respawn.ConfigureAwait(true));
                }

                foreach (Entity other in Monsters(world))
                {
                    world.Simulation.DespawnEntity(other);
                }

                Step(2);
            }

            // Left to stand: the monster wins, and the fallen player is forgotten.
            ScaledMonsterStats brute = scaling.Compute(0f, false, creatures.Catalog.GetDefinition(2));
            _ = MonsterFactory.Spawn(world.Simulation, creatures.Catalog,
                new MonsterBirth(2, stand + new Vector2(30f, 0f), brute, creatures.Spawning.MonsterLayer, creatures.Spawning.TargetLayerMask)
                { Rank = MonsterRank.Mythic });
            Move(world, State(world, Fighter).Entity, stand);
            SetHealth(world, State(world, Fighter).Entity, 1f);
            for (int i = 0; i < 60 * TickRate && !world.IsPlayerDead(Fighter); i++)
            {
                Step(1);
            }

            this.Sink.Note("fallen", world.IsPlayerDead(Fighter));
            Step(2 * TickRate);
            await world.FlushDirtyPersistenceAsync().ConfigureAwait(true);
            this.Sink.Note("leave", world.LeaveWorld(Watcher));
            this.Sink.Note("leave", world.LeaveWorld(Fighter));
            await world.FlushDirtyPersistenceAsync().ConfigureAwait(true);
            this.NoteSaved();
        }
    }
}
