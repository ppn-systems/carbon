// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using Carbon.AI.Components;
using Carbon.Creatures.Components;
using Carbon.Creatures.Events;
using Carbon.Creatures.Spawning;
using Carbon.Creatures.Spawning.Config;
using Carbon.Maps.Biomes;
using Carbon.Maps.Hydrology;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;

namespace Carbon.Creatures.Tests;

/// <summary>
/// One long run of the spawner, written down and hashed: every spawn, rest, wake and despawn with tick, species, level,
/// rank and place. A change that is meant to keep the behaviour keeps the hash; one that changes it updates it.
/// </summary>
public sealed class MonsterSpawnerGoldenTests(ITestOutputHelper output)
{
    private const string GoldenHash = "83D82E06265F4BBB27572E306B75F93C813812F2489FE48A4455C5F13F09CC05";

    private static Vector2 Frontier => SpawnRun.Frontier;

    [Fact]
    public void Update_DuskBloodMoonAndDawnWithThreePlayers_GivesTheRecordedHistory()
    {
        Recording recording = new(new SpawnRun(seed: 162UL, config: GoldenConfig(), surface: new BandedSurface(), hour: 18.5f));
        SpawnRun run = recording.Run;
        Entity first = run.AddPlayer(Frontier);
        Entity second = run.AddPlayer(Frontier + new Vector2(300f, 100f));
        Vector2 alone = Frontier + new Vector2(6000f, 0f);
        Entity third = run.AddPlayer(alone);

        recording.Step(300);
        recording.KillEveryThird(Frontier);
        recording.Call(Frontier + new Vector2(900f, 0f));
        recording.Step(150);

        run.Spawner.TimeOfDayHours = 20f;
        recording.Disturb();
        recording.Step(300);
        recording.KillEveryThird(alone);
        recording.Step(150);

        run.Spawner.IsBloodMoon = true;
        recording.Step(300);
        recording.KillEveryThird(Frontier);
        recording.KillEveryThird(alone);
        recording.Step(30);

        run.World.DespawnEntity(third);
        recording.Step(300);
        third = run.AddPlayer(alone);
        recording.Step(150);
        recording.KillEveryThird(alone);
        recording.Step(30);

        run.Move(third, alone + new Vector2(5000f, 0f));
        recording.Step(150);
        run.Move(third, alone);
        recording.Step(150);

        recording.Scatter(Frontier);
        run.Move(second, Frontier + new Vector2(0f, -2500f));
        recording.Step(450);

        run.Spawner.TimeOfDayHours = 6f;
        run.Spawner.IsBloodMoon = false;
        recording.Step(900);
        run.Move(first, Frontier + new Vector2(3000f, 0f));
        recording.Step(300);
        run.World.DespawnEntity(first);
        run.World.DespawnEntity(second);
        run.World.DespawnEntity(third);
        recording.Step(60);

        output.WriteLine(recording.Summary);
        recording.Counts.Values.Should().OnlyContain(c => c > 10, "the run has to reach every kind of event: {0}", recording.Summary);
        recording.Hash().Should().Be(GoldenHash, "the history of this run is pinned: {0}", recording.Summary);
    }

    private static SpawningConfig GoldenConfig()
    {
        SpawningConfig config = CreatureTestData.LoadSpawning();
        config = config with { WorldBudget = 150 }; // fewer than the three ask for, so shares and surplus take part
        config.SpawnTables =
        [
            .. config.SpawnTables.Select(t => t.Biome != BiomeKind.LushPlains ? t : new SpawnTable
            {
                Biome = t.Biome,
                // Archers at night only, so that dawn has some to send away.
                Entries =
                [
                    .. t.Entries.Where(e => e.Monster != "skeleton_archer"),
                    new SpawnTableEntry { Monster = "skeleton_archer", Weight = 0f, NightWeight = 60f },
                ],
            }),
        ];
        return config;
    }

    // Plains west of the frontier point, forest east of it, open water to the north.
    private sealed class BandedSurface : ISpawnSurface
    {
        public bool TrySampleSpawnBiome(Vector2 worldPosition, out BiomeKind biome)
        {
            biome = worldPosition.Y < -700f ? BiomeKind.ShallowWater
                : worldPosition.X < Frontier.X + 500f ? BiomeKind.LushPlains : BiomeKind.AncientForest;
            return biome != BiomeKind.ShallowWater;
        }

        public bool TrySampleSpawnWater(Vector2 worldPosition, out WaterDepthTier tier)
        {
            tier = worldPosition.Y < -700f ? worldPosition.Y < -1500f ? WaterDepthTier.Medium : WaterDepthTier.Shallow : WaterDepthTier.Dry;
            return tier != WaterDepthTier.Dry;
        }
    }

    private sealed class Recording(SpawnRun run)
    {
        private readonly StringBuilder _text = new();
        private readonly List<Known> _known = [];
        private ulong _tick;

        public SpawnRun Run { get; } = run;

        public Dictionary<string, int> Counts { get; } = new() { ["spawn"] = 0, ["rest"] = 0, ["wake"] = 0, ["despawn"] = 0 };

        public string Summary => string.Join(", ", this.Counts.Select(p => $"{p.Key} {p.Value}"));

        public string Hash() => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(_text.ToString())));

        public void Step(int ticks)
        {
            for (int i = 0; i < ticks; i++)
            {
                this.Run.Step();
                _tick++;
                for (int k = 0; k < _known.Count; k++)
                {
                    Known known = _known[k];
                    if (!this.Run.World.Entities.IsAlive(known.Entity))
                    {
                        this.Write("despawn", known);
                        _known.RemoveAt(k--);
                        continue;
                    }

                    known.Position = this.Run.PositionOf(known.Entity);
                    this.ReadRest(known);
                }

                foreach (MonsterSpawnedEvent spawn in this.Run.Spawns)
                {
                    MonsterComponent monster = this.Run.World.Entities.GetComponent<MonsterComponent>(spawn.Monster);
                    Known known = new(spawn.Monster, monster) { Position = spawn.Position };
                    _known.Add(known);
                    this.Write("spawn", known);
                    this.ReadRest(known);
                }

                this.Run.Spawns.Clear();
            }
        }

        // The kills of a test are not the spawner's doing: they leave the record without a despawn.
        public void KillEveryThird(Vector2 centre)
        {
            List<Known> near = _known.FindAll(k => Vector2.Distance(k.Position, centre) <= this.Run.Config.SpawnRadius);
            for (int i = 0; i < near.Count; i += 3)
            {
                this.Run.Kill(near[i].Entity);
                _ = _known.Remove(near[i]);
            }
        }

        public void Call(Vector2 position)
        {
            Entity minion = MonsterFactory.Spawn(this.Run.World, CreatureTestData.LoadCatalog(),
                new MonsterBirth(
                    _known[0].Monster.MonsterIndex, position,
                    this.Run.Spawner.Scaling.Compute(position.Length(), false, CreatureTestData.LoadCatalog().GetDefinition(_known[0].Monster.MonsterIndex)),
                    this.Run.Config.MonsterLayer, this.Run.Config.TargetLayerMask));
            this.Run.Spawner.TrackCalled(minion);
        }

        // Some fight and some are hurt, so that not everything may leave or rest.
        public void Disturb()
        {
            for (int i = 0; i < _known.Count; i += 7)
            {
                Entity entity = _known[i].Entity;
                if (i % 2 == 0)
                {
                    ref AiBrainComponent brain = ref this.Run.World.Entities.GetComponent<AiBrainComponent>(entity);
                    brain = brain with { State = AiState.Chase };
                }
                else
                {
                    HealthComponent health = this.Run.World.Entities.GetHealth(entity);
                    this.Run.World.Entities.SetHealth(entity, new HealthComponent(health.Current - 1f, health.Max));
                }
            }
        }

        // Moves monsters between the near and the far distance, which the spawner reads only later.
        public void Scatter(Vector2 centre)
        {
            for (int i = 0; i < _known.Count; i += 2)
            {
                this.Run.Move(_known[i].Entity, centre + new Vector2(-2000f - (i % 5 * 150f), i % 11 * 40f));
            }
        }

        private void ReadRest(Known known)
        {
            bool resting = this.Run.World.Entities.HasComponent<Dormant>(known.Entity);
            if (resting != known.Resting)
            {
                known.Resting = resting;
                this.Write(resting ? "rest" : "wake", known);
            }
        }

        private void Write(string what, Known known)
        {
            this.Counts[what]++;
            _ = _text.Append(
                CultureInfo.InvariantCulture,
                $"{_tick} {what} {known.Monster.MonsterIndex} {known.Monster.Level} {known.Monster.Rank} {known.Position.X:F1} {known.Position.Y:F1}\n");
        }

        private sealed class Known(Entity entity, MonsterComponent monster)
        {
            public Entity Entity { get; } = entity;

            public MonsterComponent Monster { get; } = monster;

            public Vector2 Position { get; set; }

            public bool Resting { get; set; }
        }
    }
}
