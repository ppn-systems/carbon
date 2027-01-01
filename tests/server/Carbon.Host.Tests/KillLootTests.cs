// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Abstractions.World;
using Carbon.Application.World.Combat.Kills;
using Carbon.Application.World.Core;
using Carbon.Application.World.Core.Spatial;
using Carbon.Application.World.Loot;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Economy;
using Carbon.Economy.Currency;
using Carbon.Economy.Loot;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Simulation.World;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

public sealed class KillLootTests
{
    private static readonly GameEconomy s_shipped = GameEconomy.LoadFromDirectory(GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!);

    [Fact]
    public void TryRollLocked_WithoutAnEconomy_RollsNothing()
    {
        Harness h = new(economy: null);

        h.Falls.Kill.TryRollLocked(h.Player, new FallenMonster("slime", 1, 1UL, Vector2.Zero)).Should().BeFalse();
    }

    [Fact]
    public void TryRollLocked_ShippedSlimeTable_IsDeterministicPerVictimAndTick()
    {
        Harness first = new(s_shipped);
        Harness second = new(s_shipped);

        first.Falls.Kill.TryRollLocked(first.Player, new FallenMonster("slime", 3, 77UL, Vector2.Zero)).Should().BeTrue();
        second.Falls.Kill.TryRollLocked(second.Player, new FallenMonster("slime", 3, 77UL, Vector2.Zero)).Should().BeTrue();

        second.Book.Count.Should().Be(first.Book.Count);
        second.Player.Wallet.Gold.Should().Be(first.Player.Wallet.Gold);
        if (first.Player.Wallet.Sequence != 0UL)
        {
            first.Outbound.Pending.WalletSyncs.Should().ContainSingle().Which.Gold.Should().Be(first.Player.Wallet.Gold);
        }
    }

    [Fact]
    public void TryRollLocked_BonusRoll_NeverRepeatsTheRollOfTheNextMonster()
    {
        // Each bonus roll has a slot of its own: the same victims in the same tick drop something else in another slot.
        Harness first = new(s_shipped);
        Harness second = new(s_shipped);
        for (ulong victim = 500UL; victim < 510UL; victim++)
        {
            first.Falls.Kill.TryRollLocked(first.Player, new FallenMonster("leviathan", 60, victim, Vector2.Zero), bonusRoll: 1).Should().BeTrue();
            second.Falls.Kill.TryRollLocked(second.Player, new FallenMonster("leviathan", 60, victim, Vector2.Zero), bonusRoll: 2).Should().BeTrue();
        }

        second.Piles().Should().NotEqual(first.Piles());
    }

    [Fact]
    public void TryRollLocked_AbyssBossTable_AlwaysDropsGoldAtTheBossMultiplier()
    {
        // ADR-032 D15: the leviathan's table is a boss table, so every kill drops gold, scaled by the boss multiplier.
        const ushort Level = 60;
        const int Kills = 20;
        s_shipped.Loot.TryGet("leviathan", out LootTable? table).Should().BeTrue();
        table!.IsBoss.Should().BeTrue();
        double normalKill = table.ExpectedGoldPerKill(new LootContext(Level, Level));
        Harness h = new(s_shipped);
        long gold = 0;
        int piles = 0;

        for (int kill = 0; kill < Kills; kill++)
        {
            h.Falls.Kill.TryRollLocked(h.Player, new FallenMonster("leviathan", Level, 500UL + (ulong)kill, Vector2.Zero)).Should().BeTrue();
            for (ulong id = 3001UL; id <= 3000UL + ((ulong)(kill + 1) * 16UL); id++)
            {
                if (h.Book.TryGet(id, out GroundDrop entry) && entry.Currency == CurrencyKind.Gold && entry.SpawnTick == 50UL)
                {
                    gold += entry.CurrencyAmount;
                    piles++;
                    h.Book.Forget(id);
                }
            }
        }

        piles.Should().Be(Kills, "a boss always drops gold");
        ((double)gold / Kills).Should().BeGreaterThan(normalKill * 6, "the boss multiplier applies to its gold");
    }

    private sealed class Harness
    {
        private readonly NetworkIds _ids = new(3000UL);

        public Harness(GameEconomy? economy)
        {
            ItemRules rules = economy?.ItemRules ?? ItemRules.LoadShippedDefaults();
            WorldSimulation simulation = new();
            WorldTables tables = TestTables.Of(rules, economy);
            GroundLootRig loot = new(simulation, tables, _ids, TestClock.At(50UL));
            this.GroundLoot = loot.Drops;
            this.Book = loot.Book;
            this.Falls = new LootRig(TestGameplayEntropy.Create(42UL), TestClock.At(50UL), tables, this.GroundLoot, new BagReplicator(this.Outbound));

            ConnectedPlayerSession session = new(9UL, Guid.NewGuid(), Guid.NewGuid(), "Tester", 900UL, 0, 0);
            CharacterRecord character = new(
                session.CharacterId, session.AccountId, "Tester", 1, default, 0f, 0f, 100f, 100f, 0, [], DateTimeOffset.UnixEpoch);
            this.Player = new PlayerState(session, simulation.SpawnNetworkEntity(900UL, Vector2.Zero, 7f), character, new InventoryContainer(PlayerInventoryLayout.TotalCapacity));
        }

        public OutboundTickBuffer Outbound { get; } = new();

        public GroundLootService GroundLoot { get; }

        public GroundLootBook Book { get; }

        public LootRig Falls { get; }

        public PlayerState Player { get; }

        public List<(bool Currency, long Amount)> Piles()
        {
            List<(bool Currency, long Amount)> piles = [];
            for (ulong id = 3001UL; id <= _ids.Last; id++)
            {
                if (this.Book.TryGet(id, out GroundDrop entry))
                {
                    piles.Add((entry.IsCurrency, entry.IsCurrency ? entry.CurrencyAmount : entry.Item.Quantity));
                }
            }

            return piles;
        }
    }
}
