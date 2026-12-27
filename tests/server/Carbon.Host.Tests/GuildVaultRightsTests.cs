// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Social;
using Carbon.Contracts.Social.GuildVault;
using Carbon.Contracts.Social.Guilds;
using Carbon.Items.Containers;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>What the vault answers by rank and by how long the member has been in the guild (ADR-085).</summary>
public sealed class GuildVaultRightsTests
{
    private const ulong Ann = 1UL;
    private const ulong Bob = 2UL;
    private const ulong Cid = 3UL;

    [Theory]
    [OnEachProvider(GuildRank.Member, 0, GuildVaultResult.JoinedTooRecently, 5)]
    [OnEachProvider(GuildRank.Member, 24, GuildVaultResult.Ok, 4)]
    [OnEachProvider(GuildRank.Officer, 0, GuildVaultResult.Ok, 255)]
    [OnEachProvider(GuildRank.Officer, 24, GuildVaultResult.Ok, 255)]
    [OnEachProvider(GuildRank.Leader, 0, GuildVaultResult.Ok, 255)]
    [OnEachProvider(GuildRank.Leader, 24, GuildVaultResult.Ok, 255)]
    public async Task Actions_ByRankAndMembershipAge_AreAnsweredAsRecorded(
        DatabaseProvider provider, GuildRank rank, int hours, GuildVaultResult withdraw, int left)
    {
        using GuildVaultFixture f = await GuildVaultFixture.CreateAsync(provider).ConfigureAwait(true);
        await f.JoinWorldAsync(Ann, "Ann", 100L, (0, new ItemSlot(f.Sword, 1)), (1, new ItemSlot(f.Sword, 1))).ConfigureAwait(true);
        await f.JoinWorldAsync(Bob, "Bob", 100L, (0, new ItemSlot(f.Sword, 1))).ConfigureAwait(true);
        await f.FoundAsync(Ann, (Bob, "Bob")).ConfigureAwait(true);
        if (rank == GuildRank.Officer)
        {
            await f.Social.Requests.GuildAsync(Ann, GuildAction.Promote, "Bob").ConfigureAwait(true);
        }

        ulong actor = rank == GuildRank.Leader ? Ann : Bob;
        await f.SendAsync(Ann, GuildVaultAction.Deposit, vaultSlot: 0, bagSlot: 0).ConfigureAwait(true);
        f.Time.Now = f.Time.Now.AddHours(hours);
        byte unused = rank == GuildRank.Member ? (byte)5 : byte.MaxValue;

        await AssertAsync(GuildVaultAction.Open, GuildVaultResult.Ok, unused).ConfigureAwait(true);
        await AssertAsync(GuildVaultAction.Deposit, GuildVaultResult.Ok, unused, bagSlot: actor == Ann ? 1 : 0).ConfigureAwait(true);
        await AssertAsync(GuildVaultAction.Donate, GuildVaultResult.Ok, unused, gold: 1L).ConfigureAwait(true);
        await AssertAsync(GuildVaultAction.Withdraw, withdraw, (byte)left, vaultSlot: 0).ConfigureAwait(true);

        async Task AssertAsync(GuildVaultAction action, GuildVaultResult result, byte withdrawalsLeft, int vaultSlot = byte.MaxValue, int bagSlot = ushort.MaxValue, long gold = 0L)
        {
            GuildVaultView view = await f.SendAsync(actor, action, vaultSlot: vaultSlot, bagSlot: bagSlot, gold: gold).ConfigureAwait(true);
            (view.Result, view.Action, view.WithdrawalsLeft).Should().Be((result, action, withdrawalsLeft));
        }
    }

    [Theory]
    [OnEachProvider]
    public async Task Actions_OfAPlayerWithoutAGuild_AreRefused_AndAnUnknownActionIsInvalidForAnyone(DatabaseProvider provider)
    {
        using GuildVaultFixture f = await GuildVaultFixture.CreateAsync(provider).ConfigureAwait(true);
        await f.JoinWorldAsync(Ann, "Ann").ConfigureAwait(true);
        await f.JoinWorldAsync(Cid, "Cid", 100L).ConfigureAwait(true);
        await f.FoundAsync(Ann).ConfigureAwait(true);

        foreach (GuildVaultAction action in Enum.GetValues<GuildVaultAction>())
        {
            GuildVaultView refused = await f.SendAsync(Cid, action, gold: 1L).ConfigureAwait(true);
            (refused.Result, refused.Action, refused.Level, refused.WithdrawalsLeft).Should().Be((GuildVaultResult.NotInGuild, action, 0, 0));
            refused.Slots.Should().BeEmpty();
        }

        foreach (ulong connection in (ulong[])[Ann, Cid])
        {
            (await f.SendAsync(connection, (GuildVaultAction)200).ConfigureAwait(true)).Result.Should().Be(GuildVaultResult.Invalid);
        }

        f.Gold(Cid).Should().Be(100L);
        f.Sink.Statuses.Count.Should().Be(Enum.GetValues<GuildVaultAction>().Length + 2);
    }
}
