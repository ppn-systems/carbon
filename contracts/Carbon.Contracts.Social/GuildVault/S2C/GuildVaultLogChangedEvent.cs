// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Social.GuildVault.S2C;

/// <summary>
/// The newest vault log lines, newest first (ADR-085 D6), sent after an open or a change. At most <see
/// cref="SocialLimits.GuildVaultLogLines"/> entries.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class GuildVaultLogChangedEvent : PacketBase<GuildVaultLogChangedEvent>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => SocialOpCode.GuildVaultLogChangedEvent;

    /// <summary>The lines, newest first.</summary>
    [SerializeOrder(0)]
    public GuildVaultLogLineWire[] Lines { get; set; } = [];
}
