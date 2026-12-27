// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Application.World.Players;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Application.World;
using Carbon.Application.World.Rift;
using Carbon.Contracts.Adventures.Rifts;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;
using Carbon.Items.Rift;
using Carbon.Progression.Achievements;
using FluentAssertions;
using Xunit;
using Hero = Carbon.Host.Tests.RiftWorldFixture.Hero;

namespace Carbon.Host.Tests;

/// <summary>What a cleared tier gives besides gold (ADR-120).</summary>
public sealed class RiftRewardTests
{
    private static uint Shard => RiftWorldFixture.Economy.Items.ResolveId(RiftRules.ShardItem);

    private static uint Scroll => RiftWorldFixture.Economy.Items.ResolveId(RiftRules.ScrollItem);

    [Fact]
    public async Task Clear_GivesShardsForThePaidRun_AndThreeMoreTheFirstTimeOnly()
    {
        using RiftWorldFixture f = new();
        Post post = Attach(f);
        Hero[] party = f.Party("An", "Binh");

        RiftStatusSnapshot first = await WinAsync(f, party, 1);

        first.Shards.Should().Be(4, "one for the paid run and three for the first clear");
        first.Scrolls.Should().Be(0);
        first.ItemsMailed.Should().BeFalse();
        Count(f, party[0], Shard).Should().Be(4);

        RiftStatusSnapshot second = await WinAsync(f, party, 1);

        second.Shards.Should().Be(1);
        Count(f, party[0], Shard).Should().Be(5);
        post.Letters.Should().BeEmpty();
    }

    [Fact]
    public async Task FirstClearOfAFifthTier_AddsAnAncientScroll_AndTheRunAfterDoesNot()
    {
        using RiftWorldFixture f = new();
        Attach(f);
        Hero[] party = f.Party("An", "Binh");
        await OpenTiersAsync(f, party, best: 4);

        RiftStatusSnapshot first = await WinAsync(f, party, 5);

        first.Shards.Should().Be(5, "1 + 5/5 for the paid run and 3 for the first clear");
        first.Scrolls.Should().Be(1);
        Count(f, party[0], Scroll).Should().Be(1);

        RiftStatusSnapshot second = await WinAsync(f, party, 5);

        second.Shards.Should().Be(2);
        second.Scrolls.Should().Be(0);
        Count(f, party[0], Scroll).Should().Be(1);
    }

    [Fact]
    public async Task AfterTheDaysRewards_AFirstClearStillPaysItsShards_AndAnOldTierNothing()
    {
        using RiftWorldFixture f = new();
        Attach(f);
        Hero[] party = f.Party("An", "Binh");
        foreach (Hero hero in party)
        {
            await f.Store.SaveAsync(hero.Record.Id, new RiftProgressRecord(0, RiftRules.DayOf(f.Time.Now), 5));
        }

        (await WinAsync(f, party, 1)).Shards.Should().Be(3);
        (await WinAsync(f, party, 1)).Shards.Should().Be(0);
        Count(f, party[0], Shard).Should().Be(3);
    }

    [Fact]
    public async Task FirstClear_IsPaidOnce_AcrossARestart()
    {
        using RiftWorldFixture f = new();
        Attach(f);
        Hero[] party = f.Party("An", "Binh");
        await WinAsync(f, party, 1);

        f.Restart();
        Attach(f);
        Hero[] back = [f.Join("An2"), f.Join("Binh2")];
        foreach (Hero hero in back)
        {
            // The same characters' progress, under the new fixture's heroes.
            await f.Store.SaveAsync(hero.Record.Id, await f.Store.LoadAsync(party[0].Record.Id));
        }

        f.Parties.Service.Command(back[0].Connection, Carbon.Contracts.Social.Parties.PartyAction.Invite, "Binh2");
        f.Notices.Answer(back[1].Connection, accept: true);

        (await WinAsync(f, back, 1)).Shards.Should().Be(1, "the stored best tier says it was cleared");
    }

    [Fact]
    public async Task FullBag_SendsEverythingByMail()
    {
        using RiftWorldFixture f = new();
        Post post = Attach(f);
        Hero[] party = f.Party("An", "Binh");
        InventoryContainer bag = f.State(party[0]).Inventory;
        ushort sword = (ushort)RiftWorldFixture.Economy.Items.ResolveId("wood_sword");
        for (int slot = 0; slot < bag.Slots.Length; slot++)
        {
            if (bag.Slots[slot].IsEmpty)
            {
                bag.SetSlot(slot, new ItemSlot(sword, 1));
            }
        }

        ItemSlot[] before = bag.Slots.ToArray();
        await OpenTiersAsync(f, party, best: 4);

        RiftStatusSnapshot status = await WinAsync(f, party, 5);

        status.ItemsMailed.Should().BeTrue();
        (Guid id, ItemSlot[] items) = post.Letters.Should().ContainSingle(l => l.Id == party[0].Record.Id).Subject;
        id.Should().Be(party[0].Record.Id);
        items.Select(i => (i.ItemId, i.Quantity)).Should().Equal((Shard, 5), (Scroll, 1));
        bag.Slots.ToArray().Should().Equal(before, "a reward is never split between the bag and a letter");
    }

    [Theory]
    [InlineData("free", "mailed False slots[5:494x5 8:262x1] gold 450 diamonds 0 wallet 2 bag unmarked")]
    [InlineData("one", "mailed True slots[] gold 450 diamonds 0 wallet 2 bag unmarked")]
    [InlineData("full", "mailed True slots[] gold 450 diamonds 0 wallet 2 bag unmarked")]
    [InlineData("cap", "mailed False slots[5:494x5 8:262x1] gold 0 diamonds 0 wallet 1 bag unmarked")]
    [InlineData("locked", "mailed True slots[] gold 450 diamonds 0 wallet 1 bag marked")]
    public async Task Clear_Table(string bag, string expected)
    {
        using RiftWorldFixture f = new();
        _ = Attach(f);
        Hero[] party = f.Party("An", "Binh");
        await OpenTiersAsync(f, party, best: 4);
        foreach (Hero hero in party)
        {
            f.StandByKeeper(hero);
        }

        await f.StartAsync(party, 5);
        for (int room = 0; room < 3; room++)
        {
            f.ClearRoom();
        }

        // The member as they are inside the rift: going home afterwards makes them anew.
        PlayerState state = f.State(party[0]);
        if (bag == "locked")
        {
            PaymentPicture.Lock(f.WorldOf(party[0]), state);
        }
        else if (bag == "cap")
        {
            PaymentPicture.FillPurse(state);
        }
        else if (bag != "free")
        {
            PaymentPicture.LeaveFree(state, bag == "one" ? 1 : 0);
        }

        PaymentPicture picture = PaymentPicture.Take(state, f.Sink);

        f.ClearRoom();
        RiftStatusSnapshot status = f.Statuses(party[0]).Last(s => s.Phase == RiftPhase.Ended && s.EndReason == RiftEndReason.Completed);

        $"mailed {status.ItemsMailed} {picture.Read()}".Should().Be(expected);
    }

    [Fact]
    public async Task DisconnectedMember_IsMailedTheirShare()
    {
        using RiftWorldFixture f = new();
        Post post = Attach(f);
        Hero[] party = f.Party("An", "Binh");
        await WinWithOneAwayAsync(f, party);

        post.Letters.Should().ContainSingle().Which.Items.Should().ContainSingle().Which.Quantity.Should().Be(4);
    }

    [Fact]
    public async Task Letter_WaitsUntilTheProgressIsStored()
    {
        FailingStore store = new() { Fail = true };
        using RiftWorldFixture f = new(store);
        Post post = Attach(f);
        Hero[] party = f.Party("An", "Binh");
        await WinWithOneAwayAsync(f, party);
        post.Letters.Should().BeEmpty("the tier that earned it is not stored");

        store.Fail = false;
        Save(f.Rift);

        post.Letters.Should().ContainSingle();
    }

    [Fact]
    public async Task FirstClear_RaisesTheRiftTierAchievement()
    {
        using RiftWorldFixture f = new();
        AchievementProbe probe = new();
        f.Rift.Shared.Achievements.Set(probe.Ledger);
        Attach(f);
        Hero[] party = f.Party("An", "Binh");
        await OpenTiersAsync(f, party, best: 4);

        await WinAsync(f, party, 5);

        (await probe.CountAsync(party[0].Record.Id, AchievementCounter.RiftTier)).Should().Be(5U);
    }

    [Theory]
    [InlineData("rift_ancient_scroll", 12, "enchant_scroll_ancient", 1)]
    [InlineData("rift_rough_gems", 8, "rough_gem", 3)]
    [InlineData("rift_bronze_drum", 15, "bronze_drum", 1)]
    [InlineData("rift_ruby_3", 40, "ruby_3", 1)]
    [InlineData("rift_sapphire_3", 40, "sapphire_3", 1)]
    [InlineData("rift_emerald_3", 40, "emerald_3", 1)]
    [InlineData("rift_topaz_3", 40, "topaz_3", 1)]
    [InlineData("rift_amethyst_3", 40, "amethyst_3", 1)]
    public void Shards_AreSpentByTheirRecipes(string code, int shards, string output, int count)
    {
        CraftingRecipe? recipe = null;
        foreach (CraftingRecipe candidate in RiftWorldFixture.Economy.Recipes.All)
        {
            recipe = candidate.Code == code ? candidate : recipe;
        }

        recipe.Should().NotBeNull();
        recipe!.Ingredients.Should().ContainSingle().Which.Should().Be(new RecipeIngredient(Shard, shards));
        recipe.Output.ItemId.Should().Be(RiftWorldFixture.Economy.Items.ResolveId(output));
        recipe.Output.Quantity.Should().Be(count);
    }

    // The second member drops before the boss room, so the run ends inside their time to come back.
    private static async Task WinWithOneAwayAsync(RiftWorldFixture f, Hero[] party)
    {
        await f.StartAsync(party).ConfigureAwait(true);
        for (int room = 0; room < 3; room++)
        {
            f.ClearRoom();
        }

        await f.DisconnectAsync(party[1]).ConfigureAwait(true);
        f.ClearRoom();
    }

    private static Post Attach(RiftWorldFixture f)
    {
        Post post = new();
        f.Directory.Shared.SystemMail.Set(post);
        return post;
    }

    private static async Task OpenTiersAsync(RiftWorldFixture f, Hero[] heroes, int best)
    {
        foreach (Hero hero in heroes)
        {
            await f.Store.SaveAsync(hero.Record.Id, new RiftProgressRecord((byte)best, RiftRules.DayOf(f.Time.Now), 0)).ConfigureAwait(true);
        }
    }

    private static async Task<RiftStatusSnapshot> WinAsync(RiftWorldFixture f, Hero[] heroes, int tier)
    {
        foreach (Hero hero in heroes)
        {
            f.StandByKeeper(hero);
        }

        await f.StartAsync(heroes, tier).ConfigureAwait(true);
        f.Win();
        return f.Statuses(heroes[0]).Last(s => s.Phase == RiftPhase.Ended && s.EndReason == RiftEndReason.Completed);
    }

    private static int Count(RiftWorldFixture f, Hero hero, uint item) =>
        f.State(hero).Inventory.Slots.ToArray().Where(s => s.ItemId == item).Sum(s => s.Quantity);

    private static void Save(AuthoritativeWorld world) => WorldProbe.SaveRiftProgressAsync(world).GetAwaiter().GetResult();

    private sealed class Post : ISystemMail
    {
        public List<(Guid Id, ItemSlot[] Items)> Letters { get; } = [];

        public Task DeliverAsync(Guid characterId, string characterName, ItemSlot[] items, CancellationToken ct = default)
        {
            this.Letters.Add((characterId, items));
            return Task.CompletedTask;
        }
    }

    private sealed class FailingStore : IRiftStore
    {
        private readonly InMemoryRiftStore _inner = new();

        public bool Fail { get; set; }

        public Task<RiftProgressRecord> LoadAsync(Guid characterId, CancellationToken ct = default) => _inner.LoadAsync(characterId, ct);

        public Task SaveAsync(Guid characterId, RiftProgressRecord progress, CancellationToken ct = default) =>
            this.Fail ? Task.FromException(new InvalidOperationException("the database is down")) : _inner.SaveAsync(characterId, progress, ct);
    }
}
