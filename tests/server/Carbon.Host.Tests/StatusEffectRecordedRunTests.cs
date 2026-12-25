// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using Carbon.Application.World.StatusEffects;
using Carbon.Combat.Statuses;
using Carbon.Combat.Statuses.Config;
using Carbon.Creatures;
using Carbon.Creatures.Definitions;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;
using Carbon.Survival.Components;
using Carbon.Survival.Config;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>Recorded outcomes of the status rules: a run of monster hits on a fixed secret, and the saved text.</summary>
public sealed class StatusEffectRecordedRunTests
{
    private static readonly string[] s_attackers = ["wild_slime", "rock_golem", "frost_wolf", "orc_warlord", "crimson_overlord"];

    [Fact]
    public void MonsterHits_FixedEntropy_KeepTheRecordedOutcome()
    {
        Run run = new(entropyLabel: 7UL);
        List<string> transcript = [];
        for (ulong tick = 1UL; tick <= 200UL; tick++)
        {
            run.Service.Clear(run.Player);
            if (tick % 5UL == 0UL)
            {
                _ = run.Service.Apply(run.Player, "dungeon_ward", StatusSource.None);
            }

            MonsterDefinition attacker = run.Monster(s_attackers[(int)(tick % (ulong)s_attackers.Length)]);
            bool changed = run.Service.OnMonsterHit(
                run.Player,
                10UL,
                Entity.Null,
                20UL,
                attacker.ArchetypeId,
                dealt: (tick % 3UL) switch { 0UL => 30f, 1UL => 5f, _ => 14f },
                victimMaxHealth: 100f,
                tick,
                attackerLevel: (int)(tick % 60UL),
                isNight: tick % 2UL == 0UL,
                extraProcLevel: (int)(tick % 3UL),
                attackProcEffectKey: tick % 7UL == 0UL ? null : "poisoned",
                attackProcChance: 0.5f,
                attackProcLevel: (byte)(tick % 4UL),
                ward: tick % 4UL == 0UL ? new StatusDurationWard(0.3f, 0.4f, 0.5f, 0.2f) : default,
                rareProcEffectKey: tick % 11UL == 0UL ? null : "burning",
                rareProcChance: 0.25f,
                rareProcLevel: (byte)(tick % 2UL));
            transcript.Add(string.Create(CultureInfo.InvariantCulture, $"{tick}:{changed}:{run.Describe()}"));
        }

        string all = string.Join('\n', transcript);
        transcript.Take(5).Should().Equal(
            "1:True:[poisoned L2 x1 300]",
            "2:True:[slowed L4 x1 90][frostbite L3 x1 180]",
            "3:True:[stunned L1 x1 15][bleeding L1 x1 180]",
            "4:True:[burning L5 x2 90]",
            "5:True:[dungeon_ward L1 x1 5400][slowed L3 x1 90]");
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(all))).Should().Be("C6F48367BBA1432B204F0A7725D6032B1B9906EA24EC3152691068CFBB2EC893");
    }

    [Fact]
    public void SavedText_OfEveryEffectKind_ComesBackByteForByte()
    {
        List<string> texts = [];
        StatusEffectCatalog catalog = StatusEffectCatalog.LoadShippedDefaults();
        foreach (StatusEffectDefinition definition in Enumerable.Range(1, 30).Select(id => catalog.TryGet((uint)id, out StatusEffectDefinition d) ? d : null!))
        {
            if (definition.Derived != StatusDerivation.None)
            {
                continue;
            }

            Run saved = new(entropyLabel: 1UL);
            _ = saved.Service.Apply(saved.Player, definition.Key, StatusSource.Monster, level: definition.MaxLevel);
            _ = saved.Service.Apply(saved.Player, definition.Key, StatusSource.Monster, level: definition.MaxLevel);
            string text = saved.Service.Serialize(saved.Player);
            texts.Add($"{definition.Key}={text}");

            Run loaded = new(entropyLabel: 1UL);
            loaded.Service.Restore(loaded.Player, text, loaded.Needs);
            loaded.Service.Serialize(loaded.Player).Should().Be(text, definition.Key);
            loaded.Describe().Should().Be(definition.Persist ? saved.Describe() : string.Empty, definition.Key);
        }

        texts.Should().Equal(
            "poisoned=v1;poisoned:10000:2:5",
            "slowed=",
            "bleeding=v1;bleeding:6000:2:5",
            "stunned=",
            "rested=v1;rested:600000:1:1",
            "drowning=",
            "weakness=",
            "blindness=",
            "burning=",
            "frostbite=",
            "iron_aegis=",
            "war_haste=",
            "slimed=",
            "night_vision=v1;night_vision:180000:1:1",
            "dungeon_ward=v1;dungeon_ward:180000:1:1",
            "hearty_meal=v1;hearty_meal:900000:1:2",
            "unsaddled=v1;unsaddled:6000:1:1",
            "protected=",
            "vigor=v1;vigor:900000:1:1",
            "second_wind=v1;second_wind:900000:1:1",
            "light_step=v1;light_step:900000:1:1",
            "focus=v1;focus:900000:1:1",
            "shrine_bounty=v1;shrine_bounty:600000:1:1",
            "shrine_stride=v1;shrine_stride:600000:1:1",
            "shrine_vigor=v1;shrine_vigor:600000:1:1",
            "shrine_sight=v1;shrine_sight:600000:1:1");
    }

    private sealed class Run
    {
        private readonly StatusEffectCatalog _catalog = StatusEffectCatalog.LoadShippedDefaults();
        private readonly MonsterCatalog _monsters = CreatureContent.LoadDefault().Catalog;

        public Run(ulong entropyLabel)
        {
            this.Service = new StatusEffectService(this.Simulation, 30, _catalog, _monsters, TestGameplayEntropy.Create(entropyLabel));
            this.Player = this.Simulation.SpawnEntity(Vector2.Zero, radius: 8f);
            this.Simulation.Entities.SetComponent(this.Player, NeedsComponent.CreateFull(this.Needs));
            _ = this.Service.Attach(this.Player);
        }

        public WorldSimulation Simulation { get; } = new(tickRate: 30);

        public NeedsConfig Needs { get; } = new();

        public StatusEffectService Service { get; }

        public Entity Player { get; }

        public MonsterDefinition Monster(string id)
        {
            foreach (MonsterDefinition definition in _monsters.Definitions)
            {
                if (definition.Id == id)
                {
                    return definition;
                }
            }

            throw new InvalidOperationException(id);
        }

        public string Describe()
        {
            _ = this.Service.TryGetBuffer(this.Player, out StatusEffectBuffer buffer);
            StringBuilder text = new();
            foreach (ActiveStatusEffect effect in buffer.ActiveEffects)
            {
                _ = _catalog.TryGet(effect.EffectId, out StatusEffectDefinition definition);
                _ = text.Append(CultureInfo.InvariantCulture, $"[{definition.Key} L{effect.Level} x{effect.Stacks} {effect.RemainingTicks}]");
            }

            return text.ToString();
        }
    }
}
