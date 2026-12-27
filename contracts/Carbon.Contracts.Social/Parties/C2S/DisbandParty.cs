// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social.Parties.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Social.Parties.C2S;

/// <summary>
/// Ends the party; leader only (ADR-101). The server answers with system notices and, when the roster changes, a
/// <see cref="PartyChangedEvent"/>.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class DisbandParty : PacketBase<DisbandParty>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => SocialOpCode.DisbandParty;
}
