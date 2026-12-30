// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using Carbon.AI.Components;
using Carbon.AI.Threat;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Abstractions.Persistence.Progression;
using Carbon.Application.World;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Core;
using Carbon.Application.World.Players.Activities;
using Carbon.Combat.Stats;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Characters;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Entities.Presence;
using Carbon.Creatures;
using Carbon.Creatures.Components;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Spawning;
using Carbon.Economy;
using Carbon.Items.Containers;
using Carbon.Maps.Generators;
using Carbon.Simulation.ECS;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>
/// What a monster is given when it is born: its profile, gear and worth, whether it may think less often while nobody is
/// near, and whether its birth is announced; for every kind of birth, by day, by night and under a blood moon.
/// </summary>
public sealed class MonsterBirthTableTests
{
    private const ulong Conn = 3UL;

    private static readonly string[] s_expected =
    [
        "day ordinary: Death Knight lv7 Normal hp=377.5/377.5 dmg=56.0/56.0 xp=198 gear=13,0,15,0,189+0 sheet=377.5,56.0,17.9 battle=False slows=True threat=True notices=0",
        "day elite: Death Knight lv7 Elite hp=379.8/379.8 dmg=62.7/62.7 xp=438 gear=0,14,0,0,3+0 sheet=379.8,62.7,17.5 battle=False slows=True threat=True notices=0",
        "day boss: Slime King lv7 Boss hp=967.8/967.8 dmg=55.7/55.7 xp=928 gear=0,0,0,0,0+0 sheet=967.8,55.7,14.8 battle=False slows=False threat=True notices=1",
        "day raid: Orc Warlord lv7 Elite hp=1129.1/1129.1 dmg=83.5/83.5 xp=0 gear=0,0,0,0,0+0 sheet=1129.1,83.5,35.5 battle=True slows=False threat=True notices=0",
        "day eventboss: Slime King lv7 Boss hp=967.8/967.8 dmg=55.7/55.7 xp=0 gear=0,0,0,0,0+0 sheet=967.8,55.7,14.8 battle=True slows=False threat=True notices=0",
        "day guard: Skeleton Archer lv7 Veteran hp=226.3/226.3 dmg=36.0/36.0 xp=189 gear=0,0,15,16,0+0 sheet=226.3,36.0,10.5 battle=False slows=False threat=True notices=0",
        "day arena: Death Knight lv7 Elite hp=373.0/373.0 dmg=50.8/50.8 xp=431 gear=13,18,15,0,189+0 sheet=373.0,50.8,14.8 battle=False slows=False threat=True notices=0",
        "night ordinary: Death Knight lv7 Normal hp=496.2/496.2 dmg=71.2/71.2 xp=339 gear=13,14,15,0,189+0 sheet=496.2,71.2,25.0 battle=False slows=True threat=True notices=0",
        "night elite: Death Knight lv7 Elite hp=509.7/509.7 dmg=77.9/77.9 xp=763 gear=17,14,15,20,3+0 sheet=509.7,77.9,29.5 battle=False slows=True threat=True notices=0",
        "night boss: Slime King lv7 Boss hp=1258.1/1258.1 dmg=72.4/72.4 xp=1604 gear=0,0,0,0,0+0 sheet=1258.1,72.4,19.2 battle=False slows=False threat=True notices=1",
        "night raid: Orc Warlord lv7 Elite hp=1467.8/1467.8 dmg=108.6/108.6 xp=0 gear=0,0,0,0,0+0 sheet=1467.8,108.6,46.2 battle=True slows=False threat=True notices=0",
        "night eventboss: Slime King lv7 Boss hp=1258.1/1258.1 dmg=72.4/72.4 xp=0 gear=0,0,0,0,0+0 sheet=1258.1,72.4,19.2 battle=True slows=False threat=True notices=0",
        "night guard: Skeleton Archer lv7 Veteran hp=292.8/292.8 dmg=46.8/46.8 xp=313 gear=0,0,15,16,0+0 sheet=292.8,46.8,12.7 battle=False slows=False threat=True notices=0",
        "night arena: Death Knight lv7 Elite hp=484.9/484.9 dmg=66.0/66.0 xp=730 gear=0,18,19,0,180+1 sheet=484.9,66.0,19.2 battle=False slows=False threat=True notices=0",
        "bloodmoon ordinary: Death Knight lv7 Normal hp=552.2/552.2 dmg=78.8/78.8 xp=484 gear=13,14,15,0,189+0 sheet=552.2,78.8,27.3 battle=False slows=True threat=True notices=0",
        "bloodmoon elite: Death Knight lv7 Elite hp=565.7/565.7 dmg=85.5/85.5 xp=1086 gear=17,14,15,20,3+0 sheet=565.7,85.5,31.8 battle=False slows=True threat=True notices=0",
        "bloodmoon boss: Slime King lv7 Boss hp=1403.3/1403.3 dmg=80.8/80.8 xp=2307 gear=0,0,0,0,0+0 sheet=1403.3,80.8,21.5 battle=False slows=False threat=True notices=1",
        "bloodmoon raid: Orc Warlord lv7 Elite hp=1637.2/1637.2 dmg=121.1/121.1 xp=0 gear=0,0,0,0,0+0 sheet=1637.2,121.1,51.5 battle=True slows=False threat=True notices=0",
        "bloodmoon eventboss: Slime King lv7 Boss hp=1403.3/1403.3 dmg=80.8/80.8 xp=0 gear=0,0,0,0,0+0 sheet=1403.3,80.8,21.5 battle=True slows=False threat=True notices=0",
        "bloodmoon guard: Skeleton Archer lv7 Veteran hp=326.1/326.1 dmg=52.3/52.3 xp=443 gear=0,0,15,16,0+0 sheet=326.1,52.3,13.8 battle=False slows=False threat=True notices=0",
        "bloodmoon arena: Death Knight lv7 Elite hp=540.9/540.9 dmg=73.6/73.6 xp=1044 gear=0,18,19,0,180+1 sheet=540.9,73.6,21.5 battle=False slows=False threat=True notices=0",
    ];

    [Fact]
    public void Births_OfEveryKind_GetTheSameProfileGearAndWorth()
    {
        List<string> rows = [];
        foreach ((string sky, bool isNight, bool isBloodMoon) in new[] { ("day", false, false), ("night", true, false), ("bloodmoon", true, true) })
        {
            AuthoritativeWorld world = Create(WorldKind.Overworld, "procedural");
            rows.Add(Born(world, sky, "ordinary", "death_knight", MonsterRank.Normal, isNight, isBloodMoon, null));
            rows.Add(Born(world, sky, "elite", "death_knight", MonsterRank.Elite, isNight, isBloodMoon, null));
            rows.Add(Born(world, sky, "boss", "slime_king", MonsterRank.Boss, isNight, isBloodMoon, null));
            rows.Add(Born(world, sky, "raid", "orc_warlord", MonsterRank.Elite, isNight, isBloodMoon, monster =>
                WorldProbe.DefenceGrounds(world).Open(0, 0, 1UL, Guid.NewGuid(), 10).Monsters.Add(monster)));
            rows.Add(Born(world, sky, "eventboss", "slime_king", MonsterRank.Boss, isNight, isBloodMoon, monster =>
                WorldProbe.BossFight(world).Raise(monster, 20, 100f, 100f, 60)));
            rows.Add(Born(world, sky, "guard", "skeleton_archer", MonsterRank.Veteran, isNight, isBloodMoon, monster =>
                WorldProbe.TreasureGuards(world).AddLocked(
                    new TreasureHunt(new TreasureHuntRecord(Guid.NewGuid(), 1, "overworld", 0, 0, 0, 0)), monster)));
            rows.Add(Born(Create(WorldKind.Dungeon, WorldGeneratorFactory.TowerKind), sky, "arena", "death_knight", MonsterRank.Elite, isNight, isBloodMoon, null));
        }

        rows.Should().Equal(s_expected);
    }

    private static AuthoritativeWorld Create(WorldKind kind, string generator)
    {
        AuthoritativeWorld world = TestWorld.Create(new TestSinks(), d => d with
        {
            WorldKind = kind,
            GeneratorKind = generator,
            Creatures = TestCreatures.WithoutWanderers(),
            Entropy = TestGameplayEntropy.Create(4UL),
            Economy = GameEconomy.LoadFromDirectory(GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!),
        });
        Vector2 spawn = world.DefaultSpawnWorldPosition;
        world.TryEnterWorld(Conn, new CharacterRecord(
            Guid.Parse("00000000-0000-0000-0000-000000000001"), Guid.Parse("00000000-0000-0000-0000-000000000002"), "Watcher", 100UL, default,
            spawn.X, spawn.Y, 100f, 100f, 0,
            InventoryBinaryCodec.Serialize(new InventoryContainer(PlayerInventoryLayout.TotalCapacity)), DateTimeOffset.UnixEpoch,
            Flags: CharacterTraits.StarterLoadoutGranted)).Status.Should().Be(OpStatus.Ok);
        return world;
    }

    private static string Born(
        AuthoritativeWorld world, string sky, string kind, string monsterId, MonsterRank rank, bool isNight, bool isBloodMoon, Action<Entity>? mark)
    {
        MonsterCatalog catalog = WorldProbe.Creatures(world);
        CreatureSystems creatures = WorldProbe.CreatureSystemsOf(world);
        catalog.TryGetIndex(monsterId, out ushort index).Should().BeTrue();
        lock (WorldProbe.Gate(world))
        {
            creatures.Spawner.IsBloodMoon = isBloodMoon;
            MonsterDefinition def = catalog.GetDefinition(index);
            MonsterBirth birth = new(
                index, world.DefaultSpawnWorldPosition + new Vector2(64f, 0f),
                creatures.Spawner.Scaling.Compute(6_000f, isNight, def, isBloodMoon), WorldLayers.Monster, WorldLayers.Player)
            {
                Rank = rank,
            };
            Entity monster = MonsterFactory.Spawn(world.Simulation, catalog, in birth);
            mark?.Invoke(monster);
            int notices = WorldProbe.Outbound(world).Pending.SystemNotices.Count;

            WorldProbe.BindSpawned(world);

            ulong id = world.Simulation.Entities.GetComponent<Simulation.ECS.Components.NetworkIdentity>(monster).NetworkId;
            NpcActorProfile p = WorldProbe.Actors(world)[id];
            AiBrainComponent brain = world.Simulation.Entities.GetComponent<AiBrainComponent>(monster);
            MonsterComponent body = world.Simulation.Entities.GetComponent<MonsterComponent>(monster);
            StatSheet sheet = world.Simulation.Entities.GetAttachmentStore<StatSheet>().TryGet(monster, out StatSheet? found) ? found : null!;
            bool threat = world.Simulation.Entities.GetAttachmentStore<ThreatTable>().TryGet(monster, out _);
            return string.Create(
                CultureInfo.InvariantCulture,
                $"{sky} {kind}: {p.Name} lv{p.Level} {p.Rank} hp={p.MaxHealth:F1}/{world.Simulation.Entities.GetHealth(monster).Max:F1} dmg={p.AttackDamage:F1}/{body.Damage:F1} xp={p.ExperienceReward} gear={p.HeadId},{p.ChestId},{p.LegsId},{p.FeetId},{p.WeaponId}+{p.WeaponUpgrade} sheet={sheet.GetBase(StatKind.MaxHealth):F1},{sheet.GetBase(StatKind.AttackPower):F1},{sheet.GetBase(StatKind.Defense):F1} battle={p.IsBattleMonster} slows={brain.SlowsWhenUnwatched} threat={threat} notices={WorldProbe.Outbound(world).Pending.SystemNotices.Count - notices}");
        }
    }
}
