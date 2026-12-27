// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Social.Commands.S2C;

/// <summary>
/// Authorized command metadata pushed to the client on sign-in, role updates, or config reloads (ADR-065).
/// Each entry uses the compact non-prose format <c>"name|aliases|syntax"</c> so the client can drive Tab autocomplete
/// and argument hints without embedding server-only balance catalogs or prose.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class CommandTreeChangedEvent : PacketBase<CommandTreeChangedEvent>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => SocialOpCode.CommandTreeChangedEvent;

    /// <summary>Authorized command specs encoded as <c>"name|alias1,alias2|syntax"</c>.</summary>
    [SerializeOrder(0)]
    public string[] Entries { get; set; } = [];
}
