// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Social.Guilds.S2C;

/// <summary>
/// The player's guild and its member list (ADR-060), sent on world entry and to every online member after a change
/// (join, leave, kick, rank, lead, presence). An empty <see cref="Name"/> means the player is in no guild.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class GuildChangedEvent : PacketBase<GuildChangedEvent>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => SocialOpCode.GuildChangedEvent;

    /// <summary>Guild name; empty when the player is in no guild.</summary>
    [SerializeOrder(0)]
    public string Name { get; set; } = string.Empty;

    /// <summary>Guild tag (2-4 ASCII letters or digits).</summary>
    [SerializeOrder(1)]
    public string Tag { get; set; } = string.Empty;

    /// <summary>The receiving player's rank.</summary>
    [SerializeOrder(2)]
    public GuildRank MyRank { get; set; }

    /// <summary>Members' character names (at most <see cref="SocialLimits.MaxGuildMembers"/>).</summary>
    [SerializeOrder(3)]
    public string[] MemberNames { get; set; } = [];

    /// <summary><see cref="GuildRank"/> of the member at the same index.</summary>
    [SerializeOrder(4)]
    public byte[] MemberRanks { get; set; } = [];

    /// <summary>1 when the member at the same index is online, else 0.</summary>
    [SerializeOrder(5)]
    public byte[] MemberOnline { get; set; } = [];

    /// <summary>Gold it costs to found a guild (shown next to Create while the player is in no guild).</summary>
    [SerializeOrder(6)]
    public uint CreateCostGold { get; set; }

    /// <summary>Each member's combat Power (SM) at the same index (ADR-080).</summary>
    [SerializeOrder(7)]
    public ulong[] MemberPowers { get; set; } = [];

    /// <summary>Each member's class identifier byte at the same index (ADR-066).</summary>
    [SerializeOrder(8)]
    public byte[] MemberClassIds { get; set; } = [];

    /// <summary>Unix timestamp in seconds when each member was last online, or 0 when online/unknown (ADR-066).</summary>
    [SerializeOrder(9)]
    public long[] MemberLastOnlineUnixSeconds { get; set; } = [];

    /// <summary>Unix timestamp in seconds when the guild was founded, or 0 when not in a guild (ADR-066).</summary>
    [SerializeOrder(10)]
    public long CreatedUnixSeconds { get; set; }

    /// <summary>Guild notice / MOTD text (ADR-066).</summary>
    [SerializeOrder(11)]
    public string Notice { get; set; } = string.Empty;

    /// <summary>1-based leaderboard rank among all guilds, or 0 when not in a guild (ADR-066).</summary>
    [SerializeOrder(12)]
    public ushort LeaderboardRank { get; set; }

    /// <summary>Sum of member combat Power representing guild leaderboard power (ADR-080).</summary>
    [SerializeOrder(13)]
    public ulong TotalPower { get; set; }
}
