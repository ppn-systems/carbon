// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social.Parties.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Social.Parties.C2S;

/// <summary>
/// One party request (ADR-101 D8). The server answers with system notices and, when the roster changes, a
/// <see cref="PartyChangedEvent"/>.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class PartyCommand : PacketBase<PartyCommand>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => SocialOpCode.PartyCommand;

    /// <summary>What to do.</summary>
    [SerializeOrder(0)]
    public PartyAction Action { get; set; }

    /// <summary>The invited, removed or promoted character; empty for leave and disband.</summary>
    [SerializeOrder(1)]
    public string TargetName { get; set; } = string.Empty;
}
