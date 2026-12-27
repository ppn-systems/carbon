// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social.GuildVault;
using Carbon.Contracts.Social.Guilds;
using Carbon.Economy.Config;
using Carbon.Economy.Vault;
using Xunit;

namespace Carbon.Economy.Tests;

/// <summary>Who may take out of the guild vault, and how often (ADR-085 D2).</summary>
public sealed class GuildVaultWithdrawalRulesTests
{
    private const long Joined = 1_000_000L;

    [Theory]
    [InlineData(GuildRank.Member, (24 * 3600L) - 1L, 0, GuildVaultResult.JoinedTooRecently)]
    [InlineData(GuildRank.Member, (24 * 3600L) - 1L, 5, GuildVaultResult.JoinedTooRecently)]
    [InlineData(GuildRank.Member, 24 * 3600L, 4, null)]
    [InlineData(GuildRank.Member, 24 * 3600L, 5, GuildVaultResult.DailyLimit)]
    [InlineData(GuildRank.Officer, 0L, 100, null)]
    [InlineData(GuildRank.Leader, 0L, 100, null)]
    public void RefuseWithdrawal_AMemberWaitsAfterJoiningThenHasADailyCount_OfficersDoNeither(
        GuildRank rank, long sinceJoining, int today, GuildVaultResult? expected)
    {
        GuildConfig config = new() { MemberWithdrawWaitHours = 24, MemberWithdrawalsPerDay = 5 };

        GuildVaultResult? refused = GuildVaultRules.RefuseWithdrawal(config, rank, Joined, Joined + sinceJoining, today);

        Assert.Equal(expected, refused);
    }

    [Theory]
    [InlineData(GuildRank.Member, 0, 5)]
    [InlineData(GuildRank.Member, 3, 2)]
    [InlineData(GuildRank.Member, 9, 0)]
    [InlineData(GuildRank.Officer, 9, 255)]
    [InlineData(GuildRank.Leader, 9, 255)]
    public void WithdrawalsLeft_CountsDownForAMember_AndIsUnlimitedForOfficers(GuildRank rank, int today, int left)
    {
        GuildConfig config = new() { MemberWithdrawalsPerDay = 5 };

        Assert.Equal((byte)left, GuildVaultRules.WithdrawalsLeft(config, rank, today));
    }
}
