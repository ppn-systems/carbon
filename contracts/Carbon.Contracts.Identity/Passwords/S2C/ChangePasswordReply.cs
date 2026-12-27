// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Identity.Passwords.C2S;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Identity.Passwords.S2C;

/// <summary>Server reply to <see cref="ChangePassword"/>.</summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class ChangePasswordReply : PacketBase<ChangePasswordReply>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => IdentityOpCode.ChangePasswordReply;

    /// <summary>What happened.</summary>
    [SerializeOrder(0)]
    public PasswordChangeCode Code { get; set; }
}
