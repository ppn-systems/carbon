// Copyright (c) 2026 PPN Systems. All rights reserved.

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
public sealed partial class RunCommandLine : PacketBase<RunCommandLine>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => SocialOpCode.RunCommandLine;

    /// <summary>Raw slash command text as typed (leading slash optional).</summary>
    [SerializeOrder(0)]
    public string Text { get; set; } = string.Empty;
}
