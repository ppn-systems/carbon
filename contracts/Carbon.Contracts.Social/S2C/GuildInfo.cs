// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Social.S2C;

/// <summary>
/// The player's guild and its member list (ADR-060), sent on world entry and to every online member after a change
/// (join, leave, kick, rank, lead, presence). An empty <see cref="Name"/> means the player is in no guild.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class GuildInfo : PacketBase<GuildInfo>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => SocialOpCode.GuildInfo;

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
}
