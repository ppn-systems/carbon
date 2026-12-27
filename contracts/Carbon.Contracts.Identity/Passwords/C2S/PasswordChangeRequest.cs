// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Identity.Passwords.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Identity.Passwords.C2S;

/// <summary>
/// Sent by a signed-in client to change its password and sign every other device out, or only to sign them out
/// (ADR-127). Server responds with <see cref="PasswordChangeResult"/>.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class PasswordChangeRequest : PacketBase<PasswordChangeRequest>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => IdentityOpCode.PasswordChange;

    /// <summary>The account's password, over encrypted Nalix transport.</summary>
    [SerializeOrder(0)]
    public string CurrentPassword { get; set; } = string.Empty;

    /// <summary>The new password, or empty to keep the password and only sign the other devices out.</summary>
    [SerializeOrder(1)]
    public string NewPassword { get; set; } = string.Empty;
}
