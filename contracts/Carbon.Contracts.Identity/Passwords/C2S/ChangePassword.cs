// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Diagnostics.CodeAnalysis;
using Carbon.Contracts.Common.Wire;
using Carbon.Contracts.Identity.Passwords.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Identity.Passwords.C2S;

/// <summary>
/// Sent by a signed-in client to change its password and sign every other device out, or only to sign them out
/// (ADR-127). Server responds with <see cref="ChangePasswordReply"/>.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class ChangePassword : PacketBase<ChangePassword>, IPacketStaticOpcode, IPacketValidatable
{
    /// <summary>Longest password.</summary>
    public const int MaxCurrentPassword = PasswordRules.MaxLength;

    /// <summary>Longest password.</summary>
    public const int MaxNewPassword = PasswordRules.MaxLength;

    /// <inheritdoc/>
    public static ushort StaticOpCode => IdentityOpCode.ChangePassword;

    /// <summary>The account's password, over encrypted Nalix transport.</summary>
    [SerializeOrder(0)]
    public string CurrentPassword { get; set; } = string.Empty;

    /// <summary>The new password, or empty to keep the password and only sign the other devices out.</summary>
    [SerializeOrder(1)]
    public string NewPassword { get; set; } = string.Empty;

    /// <inheritdoc/>
    public bool Validate([NotNullWhen(false)] out string? failureReason)
    {
        bool fits = WireBounds.Text(this.CurrentPassword, MaxCurrentPassword)
            && WireBounds.Text(this.NewPassword, MaxNewPassword);
        failureReason = fits ? null : "ChangePassword is out of its bounds.";
        return fits;
    }
}
