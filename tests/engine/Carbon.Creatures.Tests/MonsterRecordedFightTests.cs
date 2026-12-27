// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Numerics;
using System.Security.Cryptography;
using Carbon.AI.Components;
using Carbon.Combat.Attacks;
using Carbon.Combat.Components;
using Carbon.Combat.Statuses;
using Carbon.Combat.Statuses.Config;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Contracts.Entities.Presence;
using Carbon.Physics.Obstacles;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;

namespace Carbon.Creatures.Tests;

/// <summary>
/// One long fight, written down and hashed: packs of melee, ranged and caster monsters of five ranks and a boss against
/// two moving targets on ground with walls, water and mud. Position, velocity, health and attack order of every monster on
/// every tick go into the hash. A change that is meant to keep how monsters fight keeps it. ADR-144 (D7) replaced it: a
/// chaser strikes what it sees within reach, whether or not the straight way there is as wide as its body. ADR-158
/// replaced it again: swings, shots and spells lock at other moments, and the slams are blows of the body all round.
/// </summary>
public sealed class MonsterRecordedFightTests(ITestOutputHelper output)
{
    private const string GoldenHash = "A03B56DB224EF81F8A05A4E543806C800C824C0707D249E4C76F2224E80225F5";
    private const int Ticks = 2400;

    [Fact]
    public void Update_PacksAndABossAgainstMovingTargets_GivesTheRecordedHistory()
    {
        using Fight fight = new();
        Stopwatch clock = Stopwatch.StartNew();

        fight.Step(Ticks);

        output.WriteLine($"{clock.ElapsedMilliseconds} ms; attacks started {fight.Started}");
        fight.Started.Should().BeGreaterThan(300, "a fight nobody attacks in pins nothing");
        output.WriteLine(fight.Hash());
        fight.Hash().Should().Be(GoldenHash);
    }

    private sealed class Fight : IDisposable
    {
        private static readonly string[] s_melee = ["wild_slime", "frost_wolf", "rock_golem", "death_knight"];
        private static readonly string[] s_shooters = ["skeleton_archer", "dune_scorpion", "gnoll_trapper", "storm_harpy"];
        private static readonly string[] s_casters = ["ash_wraith", "orc_shaman", "bloom_moth", "abyss_gazer"];
        private static readonly string[] s_swimmers = ["shore_crab", "piranha_slime", "drift_jelly", "reef_siren"];
        private static readonly MonsterRank[] s_ranks =
        [
            MonsterRank.Normal, MonsterRank.Veteran, MonsterRank.Elite, MonsterRank.Champion, MonsterRank.Mythic,
        ];

        private readonly FightArena _arena = new();
        private readonly List<Entity> _monsters = [];
        private readonly Entity[] _targets = new Entity[2];
        private readonly Vector2[][] _routes;
        private readonly int[] _legs = new int[2];
        private readonly Dictionary<Entity, AttackPhase> _phases = [];
        private readonly StatusEffectCatalog _statuses = StatusEffectLoader.ShippedDefaults();
        private readonly MemoryStream _record = new();
        private readonly BinaryWriter _writer;

        public Fight()
        {
            _writer = new BinaryWriter(_record);
            this.Shape();
            _routes =
            [
                [FightArena.At(12, 12), FightArena.At(30, 10), FightArena.At(34, 28), FightArena.At(14, 30)],
                [FightArena.At(40, 40), FightArena.At(52, 30), FightArena.At(54, 50), FightArena.At(30, 46), FightArena.At(44, 56), FightArena.At(42, 27), FightArena.At(41, 8), FightArena.At(60, 27)],
            ];
            for (int t = 0; t < _targets.Length; t++)
            {
                _targets[t] = _arena.SpawnPlayer(_routes[t][0]);
            }

            this.Populate();
        }

        public int Started { get; private set; }

        public void Dispose()
        {
            _writer.Dispose();
            _record.Dispose();
        }

        public string Hash()
        {
            _writer.Flush();
            return Convert.ToHexString(SHA256.HashData(_record.ToArray()));
        }

        public void Step(int ticks)
        {
            for (int tick = 0; tick < ticks; tick++)
            {
                this.Script(tick);
                _arena.Step();
                this.Record();
            }
        }

        private void Shape()
        {
            FightGround ground = _arena.Ground;
            for (int i = 0; i < 64; i++)
            {
                ground.Wall(i, 0);
                ground.Wall(i, 63);
                ground.Wall(0, i);
                ground.Wall(63, i);
            }

            // A wall with two gaps, a pen with its mouth to the north, pillars, a lake with a deep middle and mud.
            for (int y = 4; y <= 36; y++)
            {
                if (y is not (10 or 11 or 24 or 25))
                {
                    ground.Wall(22, y);
                }
            }

            for (int i = 6; i <= 12; i++)
            {
                ground.Wall(i, 20);
                ground.Wall(6, 14 + (i - 6));
                ground.Wall(12, 14 + (i - 6));
            }

            for (int x = 28; x <= 52; x += 6)
            {
                ground.Wall(x, 36);
                ground.Wall(x + 2, 52);
            }

            ground.Water(42, 8, 60, 26, tier: 2);
            ground.Water(47, 13, 55, 21, tier: 4);
            ground.Mud(28, 12, 34, 24);
        }

        private void Populate()
        {
            Vector2[] camps =
            [
                FightArena.At(16, 10), FightArena.At(30, 16), FightArena.At(9, 17), FightArena.At(26, 30),
                FightArena.At(42, 42), FightArena.At(52, 46), FightArena.At(34, 48), FightArena.At(14, 32),
            ];
            int rank = 0;
            for (int camp = 0; camp < camps.Length; camp++)
            {
                for (int i = 0; i < 3; i++)
                {
                    this.Add(s_melee[camp % s_melee.Length], camps[camp] + new Vector2(i * 14f, i % 2 * 14f), s_ranks[rank++ % s_ranks.Length]);
                }

                this.Add(s_shooters[camp % s_shooters.Length], camps[camp] + new Vector2(0f, 40f), s_ranks[rank++ % s_ranks.Length]);
                this.Add(s_casters[camp % s_casters.Length], camps[camp] + new Vector2(40f, 40f), s_ranks[rank++ % s_ranks.Length]);
            }

            for (int i = 0; i < 8; i++)
            {
                this.Add(s_swimmers[i % s_swimmers.Length], FightArena.At(44 + (i % 4), 24 - (i / 4 * 4)), s_ranks[i % s_ranks.Length]);
            }

            this.Add("crimson_overlord", FightArena.At(36, 30), MonsterRank.Boss);

            // Some hurry, some hit weakly, and some cannot go into the deep.
            for (int i = 0; i < _monsters.Count; i++)
            {
                if (i % 5 == 1)
                {
                    this.Afflict(_monsters[i], "war_haste");
                }
                else if (i % 7 == 2)
                {
                    this.Afflict(_monsters[i], "weakness");
                }

                if (i % 6 == 3 && i < 40)
                {
                    Collider2D collider = _arena.World.Entities.GetCollider(_monsters[i]);
                    _arena.World.Entities.SetCollider(_monsters[i], collider with { Mask = collider.Mask & ~TerrainMask.DeepWater });
                }
            }
        }

        private void Add(string id, Vector2 position, MonsterRank rank) => _monsters.Add(_arena.SpawnMonster(id, position, rank));

        private void Afflict(Entity monster, string key)
        {
            _statuses.TryGetByKey(key, out StatusEffectDefinition effect).Should().BeTrue();
            _ = _arena.World.Entities.GetAttachmentStore<StatusEffectBuffer>()
                .GetOrAdd(monster, static () => new StatusEffectBuffer())
                .ApplyOrRefresh(new StatusApplication(effect, Entity.Null, StatusSource.Monster, 101, Level: 1).ToEffect(30, 0f));
        }

        private void Script(int tick)
        {
            EntityRegistry entities = _arena.World.Entities;
            for (int t = 0; t < _targets.Length; t++)
            {
                Vector2 position = entities.GetTransform(_targets[t]).Position;
                Vector2 to = _routes[t][_legs[t] % _routes[t].Length] - position;
                if (to.LengthSquared() < 24f * 24f || tick % 400 == 399)
                {
                    _legs[t]++;
                }

                float speed = t == 0 ? 75f : 105f;
                entities.SetVelocity(_targets[t], new Velocity2D(to == Vector2.Zero ? Vector2.Zero : Vector2.Normalize(to) * speed));
            }

            for (int i = 0; i < _monsters.Count; i++)
            {
                Entity monster = _monsters[i];
                if (!entities.IsAlive(monster))
                {
                    continue;
                }

                // Hurt one in turn, down to a sliver: phase gated skills, a boss's rage, and one death in six.
                if ((tick + (i * 17)) % 180 == 0 && tick > 200)
                {
                    HealthComponent health = entities.GetHealth(monster);
                    float left = health.Current - (health.Max * 0.12f);
                    entities.SetHealth(monster, health with { Current = i % 6 == 0 ? MathF.Max(0f, left) : MathF.Max(health.Max * 0.2f, left) });
                }

                if (i % 4 == 0 && (tick + (i * 11)) % 300 == 100)
                {
                    this.Afflict(monster, "stunned");
                }
                else if (i % 4 == 0 && (tick + (i * 11)) % 300 == 115 &&
                    entities.GetAttachmentStore<StatusEffectBuffer>().TryGet(monster, out StatusEffectBuffer? buffer))
                {
                    _ = buffer.RemoveByEffectId(4);
                }

                // Silenced casters are told no when they begin, and have to move instead.
                if (i % 5 == 4)
                {
                    entities.SetComponent(monster, new CombatStateComponent((tick + (i * 7)) % 240 < 90 ? CrowdControlMask.Silenced : CrowdControlMask.None));
                }
            }
        }

        private void Record()
        {
            EntityRegistry entities = _arena.World.Entities;
            foreach (Entity monster in _monsters)
            {
                _writer.Write(entities.IsAlive(monster));
                if (!entities.IsAlive(monster))
                {
                    continue;
                }

                Vector2 position = entities.GetTransform(monster).Position;
                Vector2 velocity = entities.GetVelocity(monster).Linear;
                _writer.Write(position.X);
                _writer.Write(position.Y);
                _writer.Write(velocity.X);
                _writer.Write(velocity.Y);
                _writer.Write(entities.GetHealth(monster).Current);
                _writer.Write((byte)entities.GetComponent<AiBrainComponent>(monster).State);

                AttackStateComponent attack = entities.GetComponent<AttackStateComponent>(monster);
                _writer.Write((byte)attack.Phase);
                if (attack.IsBusy)
                {
                    _writer.Write(attack.ProfileId);
                    _writer.Write(attack.Target.Id);
                    _writer.Write(attack.Damage);
                    _writer.Write(attack.TargetLayerMask);
                    _writer.Write(attack.Accuracy);
                    _writer.Write(attack.TargetPosition.X);
                    _writer.Write(attack.TargetPosition.Y);
                }

                if (attack.IsBusy && _phases.GetValueOrDefault(monster) == AttackPhase.None)
                {
                    this.Started++;
                }

                _phases[monster] = attack.Phase;
            }

            foreach (Entity target in _targets)
            {
                _writer.Write(entities.GetHealth(target).Current);
            }
        }
    }
}
