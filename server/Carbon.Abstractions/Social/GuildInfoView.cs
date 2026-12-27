// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social.Guilds;

namespace Carbon.Abstractions.Social;

/// <summary>A guild as one member sees it (the body of a <c>GuildChangedEvent</c>, ADR-060, ADR-066). Empty name: in no guild.</summary>
/// <param name="Name">Guild name, or empty.</param>
/// <param name="Tag">Guild tag, or empty.</param>
/// <param name="MyRank">The recipient's rank.</param>
/// <param name="MemberNames">Members' names.</param>
/// <param name="MemberRanks">Members' ranks at the same index.</param>
/// <param name="MemberOnline">1 per online member at the same index.</param>
/// <param name="CreateCostGold">Gold it costs to found a guild.</param>
/// <param name="MemberPowers">Members' character powers at the same index.</param>
/// <param name="MemberClassIds">Members' class id bytes at the same index.</param>
/// <param name="MemberLastOnlineUnixSeconds">Last online timestamp in Unix seconds per member, or <c>0</c>.</param>
/// <param name="CreatedUnixSeconds">Unix timestamp in seconds when the guild was founded, or <c>0</c>.</param>
/// <param name="Notice">Guild notice / MOTD text.</param>
/// <param name="LeaderboardRank">1-based global leaderboard rank, or <c>0</c>.</param>
/// <param name="TotalPower">Sum of member powers.</param>
public sealed record GuildInfoView(
    string Name,
    string Tag,
    GuildRank MyRank,
    string[] MemberNames,
    byte[] MemberRanks,
    byte[] MemberOnline,
    uint CreateCostGold,
    ulong[] MemberPowers,
    byte[] MemberClassIds,
    long[] MemberLastOnlineUnixSeconds,
    long CreatedUnixSeconds,
    string Notice,
    ushort LeaderboardRank,
    ulong TotalPower);
