// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using System.Numerics;
using System.Reflection;
using System.Threading.Tasks;
using Carbon.Application.World;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Loot;
using Carbon.Application.World.Persistence;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Economy;
using Carbon.Economy.Currency;
using Carbon.Items.Containers;
using Carbon.Application.World.Entropy;
using Carbon.Items.Catalog;
using Carbon.Primitives.Random;
using Carbon.Progression.Actors;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>ADR-019 D3 and ADR-104 D4: every drop of a kill has an owner, and a fetching pet takes all of them.</summary>
public sealed class KillDropOwnershipTests
{
    [Fact]
    public void GearDrop_OfALoneKiller_IsTheKillersKillLoot()
    {
        PetWorldFixture f = new();
        ushort sword = (ushort)f.Economy.Items.ResolveId("iron_sword");
        Vector2 at = f.Position(f.Hero.Entity) + new Vector2(64f, 0f);
        NpcActorProfile meta = Monster(at, MonsterRank.Normal) with { WeaponId = sword };
        ulong monster = RarestRollAt(f);

        f.World.Rewards.Pay(f.Hero, monster, in meta, at);

        GroundLootEntry drop = f.World.GroundLoot.Entries.Should().ContainSingle(e => e.Item.ItemId == sword).Subject;
        drop.OwnerCharacterId.Should().Be(f.Hero.SourceCharacter.Id);
        drop.IsKillLoot.Should().BeTrue();
    }

    [Fact]
    public void FetchingPet_TakesASeasonTokenAndATreasureMap()
    {
        // The whole shipped economy, for the festivals.
        PetWorldFixture f = new(economy: GameEconomy.LoadFromDirectory(GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!));
        _ = f.GivePet();
        f.World.Seasons.Switch.Force(SeasonKind.Tet);
        uint token = f.Economy.ItemRules.ItemCatalog.ResolveId("token_tet");
        uint map = f.Economy.ItemRules.ItemCatalog.ResolveId("old_treasure_map");
        Vector2 at = f.Position(f.Hero.Entity) + new Vector2(64f, 0f);
        NpcActorProfile meta = Monster(at, MonsterRank.Elite);

        for (ulong monster = 1UL; monster <= 600UL && !(Lies(f, token) && Lies(f, map)); monster++)
        {
            if (!Lies(f, token))
            {
                f.World.Seasons.TryDropTokenLocked(f.Hero, 1, in meta, monster, at);
            }

            if (!Lies(f, map))
            {
                f.World.Treasure.TryDropTreasureMapLocked(f.Hero, 1, in meta, monster, at);
            }
        }

        Lies(f, token).Should().BeTrue();
        Lies(f, map).Should().BeTrue();

        f.Step(5 * PetWorldFixture.TickRate);

        f.Hero.Inventory.CountItem(token).Should().Be(1);
        f.Hero.Inventory.CountItem(map).Should().Be(1);
    }

    [Fact]
    public async Task PartyShare_IsKillLootOfTheMemberWhoseTurnItIs()
    {
        using PartyFixture game = await PartyFixture.CreateAsync();
        ulong[] party = await game.PartyAsync("An", "Binh");
        for (int i = 0; i < 100; i++)
        {
            game.Kill(party[0], 100UL);
        }

        Guid member = game.Game.CharacterId(party[1]);
        GroundLootEntry[] shares = [.. game.Game.WorldOf(party[0]).GroundLoot.Entries.Where(e => e.OwnerCharacterId == member)];
        shares.Should().NotBeEmpty().And.OnlyContain(e => e.IsKillLoot);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void StackThatNoLongerFits_StaysItsOwners(bool offline)
    {
        PetWorldFixture f = new();
        Guid owner = f.Hero.SourceCharacter.Id;
        uint sword = f.Economy.Items.ResolveId("iron_sword");
        for (int slot = 0; slot < PlayerInventoryLayout.BagLimit; slot++)
        {
            f.Hero.Inventory.SetSlot(slot, new ItemSlot(sword, 1, InstanceId: (ulong)slot + 1UL, Durability: 10f));
        }

        HeldCharacterSettlement settlement = (HeldCharacterSettlement)typeof(AuthoritativeWorld)
            .GetField("_settlement", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(f.World)!;
        if (offline)
        {
            f.World.LeaveWorld(PetWorldFixture.Conn).Should().BeTrue();
        }

        settlement.Settle(owner, new ItemSlot(sword, 1), -1, 0L, CurrencyReason.MonsterLoot);

        GroundLootEntry rest = f.World.GroundLoot.Entries.Should().ContainSingle().Subject;
        rest.OwnerCharacterId.Should().Be(owner);
        rest.IsProtectedAt(f.World.CurrentTick).Should().BeTrue();
        rest.IsKillLoot.Should().BeFalse("goods are not kill loot");
    }

    private static bool Lies(PetWorldFixture f, uint item) =>
        f.World.GroundLoot.Entries.Any(e => e.Item.ItemId == item) || f.Hero.Inventory.CountItem(item) > 0;

    private static NpcActorProfile Monster(Vector2 at, MonsterRank rank) =>
        new(EntityKind.Monster, WorldActorCatalog.WildSlime, "slime", 1, at, 100f, 1f, 8f, 1f, 10UL) { Rank = rank };

    // The monster id whose gear roll at this tick is under the drop chance; the loadout's key is the world's secret one.
    private static ulong RarestRollAt(PetWorldFixture f)
    {
        GameplayEntropy entropy = TestGameplayEntropy.Create(104UL);
        ulong tick = f.World.CurrentTick;
        for (ulong monster = 1UL; monster < 1_000_000UL; monster++)
        {
            DeterministicRandom random = entropy.KeyAt(tick).CreateRandom(GameplayDomain.MonsterDrop, tick + 17UL, monster);
            if (random.NextFloat() < MonsterEquipmentPolicy.EquippedItemDropChance)
            {
                return monster;
            }
        }

        throw new InvalidOperationException("no monster id drops its gear");
    }
}
