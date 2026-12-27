// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;
using Carbon.Application.World;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Players;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Maps.Environment;
using Carbon.Creatures.Definitions;
using Carbon.Economy.Currency;
using Carbon.Economy.Loot;
using Carbon.Simulation.ECS;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>
/// What a fixed key drops: 2,000 kills alone and in a party, over level gaps, ranks, a blood moon and worn gear, 100
/// rewards of a won defence and 100 deaths, written down as stacks, piles, claims and places. A refactor compares the
/// text of two commits: set <c>CARBON_LOOT_RECORD_OUT</c> to a file and run.
/// </summary>
public sealed class LootRecordingTests
{
    private const int KillsEach = 1_000;

    private static readonly MonsterRank[] s_ranks =
        [MonsterRank.Normal, MonsterRank.Normal, MonsterRank.Veteran, MonsterRank.Elite, MonsterRank.Champion, MonsterRank.Mythic, MonsterRank.Boss];

    [Fact]
    public async Task What_falls_from_kills_rewards_and_deaths_is_written_down()
    {
        using PartyFixture f = await PartyFixture.CreateAsync();
        Recorder record = new(f);
        ulong[] heroes = [await f.EnterAsync("Alpha")];
        record.Kills("alone", heroes[0]);
        heroes = [heroes[0], await f.EnterAsync("Bravo"), await f.EnterAsync("Coral")];
        f.Invite(heroes[0], heroes[1]);
        f.Notices.Answer(heroes[1], accept: true);
        f.Invite(heroes[0], heroes[2]);
        f.Notices.Answer(heroes[2], accept: true);
        record.Kills("party", heroes[0]);
        record.DefenceRewards(heroes[0]);
        record.Deaths(heroes[1]);

        record.Seen.Should().Contain(
            ["item", "gold", "diamond", "shared", "bonus", "worn", "Defence", "DeathDrop"],
            "the recording must reach what it is meant to hold");
        if (Environment.GetEnvironmentVariable("CARBON_LOOT_RECORD_OUT") is { Length: > 0 } path)
        {
            await File.WriteAllTextAsync(path, record.Text);
        }
    }

    private sealed class Recorder(PartyFixture fixture)
    {
        private readonly StringBuilder _text = new();
        private readonly Dictionary<Guid, string> _names = [];
        private ulong _monster = 800_000UL;

        public HashSet<string> Seen { get; } = [];

        public string Text => _text.ToString();

        public void Kills(string label, ulong connection)
        {
            AuthoritativeWorld world = fixture.Game.WorldOf(connection);
            PlayerState killer = fixture.Game.Player(connection);
            Vector2 at = fixture.Game.Position(connection);
            MonsterDefinition[] monsters = WorldProbe.Creatures(world).Definitions.ToArray();
            ushort armour = (ushort)fixture.Game.Economy.Items.ResolveId("iron_helmet");
            ushort weapon = (ushort)fixture.Game.Economy.Items.ResolveId("copper_sword");
            this.Name(killer);
            for (int kill = 0; kill < KillsEach; kill++)
            {
                if (kill == KillsEach / 2)
                {
                    ulong tick = world.CurrentTick;
                    WorldProbe.Environment(world).SetTimeOfDayHours(0f, tick, 30);
                    WorldProbe.Environment(world).SetNightEventManual(NightEventKind.BloodMoon, tick, 30);
                    WorldProbe.Environment(world).IsBloodMoon.Should().BeTrue();
                }

                MonsterDefinition def = monsters[kill % monsters.Length];
                MonsterRank rank = s_ranks[kill % s_ranks.Length];
                ushort level = (ushort)(1 + (kill * 7 % 90));
                killer.Power = kill % 3 == 0 ? 100UL : (ulong)(1 + (kill % 11 * 400));
                ulong id = ++_monster;
                Entity monster = world.Simulation.SpawnNetworkEntity(id, at, 8f);
                bool armed = kill % 2 == 0;
                WorldProbe.Actors(world)[id] = new NpcActorProfile(
                    EntityKind.Monster, def.ArchetypeId, def.Id, level, at, 100f, 1f, 8f, 1f, 10UL, def.LootTableId, Rank: rank,
                    HeadId: armed ? armour : (ushort)0, WeaponId: armed ? weapon : (ushort)0);
                world.Hurters.Note(killer, id);
                world.Deaths.Die(monster);
                this.Note($"{label} kill {kill} {def.Id} {rank} {level} power {killer.Power} pity {killer.LootPity.KillsSinceDiamond}", world);
                if (rank is MonsterRank.Elite or MonsterRank.Champion or MonsterRank.Mythic)
                {
                    this.Seen.Add("bonus");
                }
            }

            WorldProbe.Environment(world).SetNightEventManual(NightEventKind.None, world.CurrentTick, 30);
        }

        public void DefenceRewards(ulong connection)
        {
            AuthoritativeWorld world = fixture.Game.WorldOf(connection);
            PlayerState claimant = fixture.Game.Player(connection);
            Vector2 at = fixture.Game.Position(connection);
            for (int battle = 0; battle < 100; battle++)
            {
                WorldProbe.DropDefenceReward(world, TestGameplayEntropy.Create(1337UL), claimant, 1 + battle, 4_000UL + (ulong)battle, at);
                this.Note($"defence {battle}", world);
            }
        }

        public void Deaths(ulong connection)
        {
            AuthoritativeWorld world = fixture.Game.WorldOf(connection);
            PlayerState victim = fixture.Game.Player(connection);
            this.Name(victim);
            for (int death = 0; death < 100; death++)
            {
                victim.Power = death % 5 == 0 ? 100UL : (ulong)(100 + (death * 90));
                long purse = death % 7 == 0 ? 0L : 1L + (death * 997L);
                victim.Wallet.Restore(purse, victim.Wallet.Diamonds, victim.Wallet.Sequence);
                WorldProbe.Kill(world, victim);
                this.Note($"death {death} power {victim.Power} purse {purse} left {victim.Wallet.Gold}", world);
                victim.IsDead = false;
                fixture.Game.SetHealth(connection, 100f);
            }
        }

        private void Name(PlayerState player) => _names[player.Session.CharacterId] = player.SourceCharacter.Name;

        private void Note(string what, AuthoritativeWorld world)
        {
            _ = _text.Append(what).Append('\n');
            foreach (PlayerState player in WorldProbe.Players(world).Values)
            {
                this.Name(player);
            }

            foreach ((ulong id, GroundDrop drop, Vector2 at) in WorldProbe.LyingStacks(world))
            {
                string owner = drop.OwnerCharacterId == Guid.Empty ? "nobody" : _names[drop.OwnerCharacterId];
                _ = _text.Append(string.Create(
                    CultureInfo.InvariantCulture,
                    $"  {id} at {at.X:R},{at.Y:R} {drop.Item.ItemId}x{drop.Item.Quantity} d{drop.Item.Durability:R} u{drop.Item.UpgradeLevel} {drop.Currency} {drop.CurrencyAmount} {drop.CreditReason} for {owner}/{drop.OwnerNetworkId} from {drop.SpawnTick} held {drop.ProtectedUntilTick} lives {drop.LifetimeTicks}\n"));
                this.Seen.Add(drop.CurrencyAmount == 0L ? "item" : drop.Currency == CurrencyKind.Gold ? "gold" : "diamond");
                this.Seen.Add(drop.CreditReason.ToString());
                if (what.StartsWith("party", StringComparison.Ordinal) && owner != "Alpha")
                {
                    this.Seen.Add("shared");
                }

                if (drop.Item.ItemId == fixture.Game.Economy.Items.ResolveId("iron_helmet"))
                {
                    this.Seen.Add("worn");
                }
            }

            WorldProbe.ClearGround(world);
        }
    }
}
