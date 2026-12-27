// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social.GuildVault.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Social.GuildVault.C2S;

/// <summary>
/// Gives gold to the guild, which is destroyed and counts toward the next level (ADR-085). The server answers with a
/// <see cref="GuildVaultChangedEvent"/> after the change is saved, and sends a <see cref="GuildVaultLogChangedEvent"/>
/// after an open or a change.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class DonateToGuild : PacketBase<DonateToGuild>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => SocialOpCode.DonateToGuild;

    /// <summary>Gold to give.</summary>
    [SerializeOrder(0)]
    public long Gold { get; set; }
}
