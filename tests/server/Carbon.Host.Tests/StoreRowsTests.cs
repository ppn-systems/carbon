// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Security;
using Carbon.Abstractions.Social;
using Carbon.Contracts.Social;
using Carbon.Contracts.Social.Guilds;
using Carbon.Contracts.Social.GuildVault;
using Carbon.Economy.Bounties;
using Carbon.Items.Containers;
using Carbon.Social.Guilds;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>A commit that writes several rows of a table writes all of them or nothing, the last one failing included.</summary>
public sealed class StoreRowsTests
{
    private const long Now = 1_800_000_000_000L;

    private static readonly DateTimeOffset s_time = DateTimeOffset.FromUnixTimeMilliseconds(Now);

    [Fact]
    public async Task Guild_OfFiftyMembers_IsSavedAndReadBack()
    {
        using TestDatabase database = TestDatabase.Create();
        using CarbonDatabase stores = database.Open();
        GuildMember[] members = await CreateMembersAsync(stores, SocialLimits.MaxGuildMembers).ConfigureAwait(true);
        GuildRecord guild = Guild(members);

        await stores.Social.Guilds.SaveGuildAsync(guild).ConfigureAwait(true);
        await stores.Social.Guilds.SaveGuildAsync(guild).ConfigureAwait(true);

        GuildRecord loaded = (await stores.Social.Guilds.LoadGuildsAsync().ConfigureAwait(true)).Should().ContainSingle().Subject;
        loaded.Members.Should().BeEquivalentTo(guild.Members);
    }

    [Fact]
    public async Task SaveGuild_FailingAtTheLastMember_LeavesTheGuildAsItWas()
    {
        using TestDatabase database = TestDatabase.Create();
        using CarbonDatabase stores = database.Open();
        GuildRecord before = Guild(await CreateMembersAsync(stores, 3).ConfigureAwait(true));
        await stores.Social.Guilds.SaveGuildAsync(before).ConfigureAwait(true);
        database.Break("guild_members", "INSERT");

        GuildMember[] updatedMembers = await CreateMembersAsync(stores, SocialLimits.MaxGuildMembers, prefix: "NewMember").ConfigureAwait(true);
        await FluentActions.Awaiting(() => stores.Social.Guilds.SaveGuildAsync(
                before with { Notice = "new", Members = updatedMembers }))
            .Should().ThrowAsync<Exception>();

        GuildRecord loaded = (await stores.Social.Guilds.LoadGuildsAsync().ConfigureAwait(true)).Should().ContainSingle().Subject;
        loaded.Notice.Should().BeEmpty();
        loaded.Members.Should().BeEquivalentTo(before.Members);
    }

    [Fact]
    public async Task VaultCommit_FailingAtTheLastSlot_LeavesNothingBehind()
    {
        using TestDatabase database = TestDatabase.Create();
        using CarbonDatabase stores = database.Open();
        CharacterRecord actor = await CharacterAsync(stores).ConfigureAwait(true);
        GuildRecord guild = Guild([new GuildMember(actor.Id, "Ann", GuildRank.Leader)]);
        await stores.Social.Guilds.SaveGuildAsync(guild).ConfigureAwait(true);
        GuildVaultSlotRecord[] stored = [new(0, Item(1)), new(1, Item(2))];
        await stores.GuildVault.CommitAsync(Commit(actor, guild.GuildId, stored)).ConfigureAwait(true);
        database.Break("guild_vault_slots", "INSERT");

        GuildVaultCommit commit = Commit(
            actor with { Gold = 999L }, guild.GuildId, [new(0, default), new(1, Item(9)), new(2, Item(3)), new(3, Item(4))]);
        await FluentActions.Awaiting(() => stores.GuildVault.CommitAsync(commit)).Should().ThrowAsync<Exception>();

        (await stores.GuildVault.LoadAsync(guild.GuildId).ConfigureAwait(true)).Slots.Should().Equal(stored);
        (await stores.GuildVault.LoadLogAsync(guild.GuildId, 10).ConfigureAwait(true)).Should().HaveCount(1);
        (await stores.Characters.FindByIdAsync(actor.Id).ConfigureAwait(true))!.Gold.Should().Be(0L);

        static GuildVaultCommit Commit(CharacterRecord actor, Guid guild, IReadOnlyList<GuildVaultSlotRecord> slots) => new(
            Guid.NewGuid(), guild, actor, slots, 1, 0L,
            new GuildVaultLogEntry(actor.Id, "Ann", GuildVaultLogKind.Deposit, 1, 1L, Now), Now);
    }

    [Theory]
    [InlineData("farm_plots", "DELETE")]
    [InlineData("farm_plots", "INSERT")]
    [InlineData("world_chunk_deltas", "INSERT")]
    public async Task FarmCommit_FailingAtTheLastRowOfAKind_LeavesNothingBehind(string table, string operation)
    {
        using TestDatabase database = TestDatabase.Create();
        using CarbonDatabase stores = database.Open();
        CharacterRecord farmer = await CharacterAsync(stores).ConfigureAwait(true);
        FarmPlotRecord[] planted = [.. Enumerable.Range(0, 3).Select(Plot)];
        await stores.WorldRows.CommitAsync(new WorldRowsCommit("skyhaven", planted, [], [], [], [])).ConfigureAwait(true);
        database.Break(table, operation);

        WorldRowsCommit commit = new(
            "skyhaven",
            [.. Enumerable.Range(10, 3).Select(Plot)],
            [.. planted.Select(plot => (plot.TileX, plot.TileY))],
            [.. Enumerable.Range(20, 3).Select(x => new ChunkDeltaRecord(x, 0, 1U, 1, [1], "skyhaven"))],
            [farmer with { Gold = 999L }],
            [new BountyBoardRecord(farmer.Id, new BountyBoardState(1, 1, 0, null))]);
        await FluentActions.Awaiting(() => stores.WorldRows.CommitAsync(commit)).Should().ThrowAsync<Exception>();

        (await stores.FarmPlots.LoadAsync("skyhaven").ConfigureAwait(true)).Should().BeEquivalentTo(planted);
        (await stores.Bounties.LoadBoardAsync(farmer.Id).ConfigureAwait(true)).Should().BeNull();
        (await stores.ChunkDeltas.LoadAllAsync().ConfigureAwait(true)).Should().BeEmpty();
        (await stores.Characters.FindByIdAsync(farmer.Id).ConfigureAwait(true))!.Gold.Should().Be(0L);

        static FarmPlotRecord Plot(int x) => new("skyhaven", x, 0, 1UL, 1, 1L, 2L, 3L, 4L);
    }

    private static ItemSlot Item(uint id) => new(id, 1, id, 1f, 0, 0f);

    private static async Task<GuildMember[]> CreateMembersAsync(CarbonDatabase stores, int count, string prefix = "Member")
    {
        AccountRecord account = new(Guid.NewGuid(), $"{prefix}_acc", $"{prefix}_ACC".ToUpperInvariant(), new PasswordVerifier(string.Empty), s_time, IsBanned: false);
        (await stores.Accounts.TryCreateAsync(account).ConfigureAwait(true)).Should().BeTrue();
        GuildMember[] members = new GuildMember[count];
        for (int i = 0; i < count; i++)
        {
            Guid id = Guid.NewGuid();
            string name = $"{prefix}{i}";
            CharacterRecord character = new(id, account.Id, name, 100UL, TestLooks.Human, 0f, 0f, 1f, 1f, 0, [], s_time, Class: (Carbon.Contracts.Common.Characters.HeroArchetypeClass)0xFF);
            (await stores.Characters.TryCreateAsync(character).ConfigureAwait(true)).Should().BeTrue();
            members[i] = new GuildMember(id, name, i == 0 ? GuildRank.Leader : GuildRank.Member, JoinedUnixSeconds: i);
        }

        return members;
    }

    private static GuildRecord Guild(IReadOnlyList<GuildMember> members) => new(Guid.NewGuid(), "Rows", "RW", s_time, members);

    private static async Task<CharacterRecord> CharacterAsync(CarbonDatabase stores)
    {
        AccountRecord account = new(Guid.NewGuid(), "ann", "ANN", new PasswordVerifier(string.Empty), s_time, IsBanned: false);
        (await stores.Accounts.TryCreateAsync(account).ConfigureAwait(true)).Should().BeTrue();
        CharacterRecord character = new(Guid.NewGuid(), account.Id, "Ann", 100UL, TestLooks.Human, 0f, 0f, 1f, 1f, 0, [], s_time);
        (await stores.Characters.TryCreateAsync(character).ConfigureAwait(true)).Should().BeTrue();
        return character;
    }
}
