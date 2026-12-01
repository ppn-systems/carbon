// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social;

namespace Carbon.Abstractions.Social;

/// <summary>A guild as one member sees it (the body of a <c>GuildInfo</c>, ADR-060). Empty name: in no guild.</summary>
/// <param name="Name">Guild name, or empty.</param>
/// <param name="Tag">Guild tag, or empty.</param>
/// <param name="MyRank">The recipient's rank.</param>
/// <param name="MemberNames">Members' names.</param>
/// <param name="MemberRanks">Members' ranks at the same index.</param>
/// <param name="MemberOnline">1 per online member at the same index.</param>
/// <param name="CreateCostGold">Gold it costs to found a guild.</param>
public sealed record GuildInfoView(
    string Name,
    string Tag,
    GuildRank MyRank,
    string[] MemberNames,
    byte[] MemberRanks,
    byte[] MemberOnline,
    uint CreateCostGold);
