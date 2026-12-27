// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Social.GuildVault.S2C;

/// <summary>
/// The newest vault log lines, newest first (ADR-085 D6), sent after an open or a change. At most
/// <see cref="SocialLimits.GuildVaultLogLines"/> entries in parallel columns.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class GuildVaultLogChangedEvent : PacketBase<GuildVaultLogChangedEvent>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => SocialOpCode.GuildVaultLogChangedEvent;

    /// <summary>Who did it.</summary>
    [SerializeOrder(0)]
    public string[] Names { get; set; } = [];

    /// <summary><see cref="GuildVaultLogKind"/> per line.</summary>
    [SerializeOrder(1)]
    public byte[] Kinds { get; set; } = [];

    /// <summary>Item id per line; 0 for a donation.</summary>
    [SerializeOrder(2)]
    public ushort[] ItemIds { get; set; } = [];

    /// <summary>Units moved, or gold donated.</summary>
    [SerializeOrder(3)]
    public long[] Amounts { get; set; } = [];

    /// <summary>When it happened, in Unix seconds.</summary>
    [SerializeOrder(4)]
    public long[] UnixSeconds { get; set; } = [];
}
