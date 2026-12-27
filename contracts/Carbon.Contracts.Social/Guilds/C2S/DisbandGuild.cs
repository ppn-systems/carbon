// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social.Guilds.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Social.Guilds.C2S;

/// <summary>
/// Closes the guild and removes every member; leader only (ADR-060). The server checks the sender's rank, answers a
/// refusal with a system notice and pushes what changed to who sees it (<see cref="GuildChangedEvent"/>,
/// <see cref="GuildApplicationsChangedEvent"/>).
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class DisbandGuild : PacketBase<DisbandGuild>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => SocialOpCode.DisbandGuild;
}
