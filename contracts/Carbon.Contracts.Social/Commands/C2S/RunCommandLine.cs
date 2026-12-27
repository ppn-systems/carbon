// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Diagnostics.CodeAnalysis;
using Carbon.Contracts.Common.Wire;
using Carbon.Contracts.Social.Chat;
using Carbon.Contracts.Social.Commands.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Social.Commands.C2S;

/// <summary>
/// Player slash command submission (ADR-065). The server authorizes the caller via RBAC, dispatches the typed command,
/// and replies with one or more <see cref="CommandFeedbackEvent"/> notices.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class RunCommandLine : PacketBase<RunCommandLine>, IPacketStaticOpcode, IPacketValidatable
{
    /// <summary>Longest command line.</summary>
    public const int MaxText = ChatLimits.MaxCommandLength;

    /// <inheritdoc/>
    public static ushort StaticOpCode => SocialOpCode.RunCommandLine;

    /// <summary>Raw slash command text as typed (leading slash optional).</summary>
    [SerializeOrder(0)]
    public string Text { get; set; } = string.Empty;

    /// <inheritdoc/>
    public bool Validate([NotNullWhen(false)] out string? failureReason)
    {
        bool fits = WireBounds.Text(this.Text, MaxText);
        failureReason = fits ? null : "RunCommandLine is out of its bounds.";
        return fits;
    }
}
