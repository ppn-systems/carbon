// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Social.Guilds.C2S;

/// <summary>
/// Requests one filtered and sorted page of the guild directory and leaderboard (ADR-066).
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class GuildDirectoryRequest : PacketBase<GuildDirectoryRequest>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => SocialOpCode.GuildDirectoryRequest;

    /// <summary>Optional search substring matched against guild name or tag.</summary>
    [SerializeOrder(0)]
    public string SearchQuery { get; set; } = string.Empty;

    /// <summary>Requested leaderboard/directory sort mode.</summary>
    [SerializeOrder(1)]
    public GuildDirectorySort Sort { get; set; }

    /// <summary>Zero-based page index.</summary>
    [SerializeOrder(2)]
    public ushort Page { get; set; }
}
