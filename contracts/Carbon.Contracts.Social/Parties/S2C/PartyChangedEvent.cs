// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Social.Parties.S2C;

/// <summary>
/// The receiver's party roster (ADR-101 D8), sent when it changes and on world entry of a member. Members are in join
/// order; an empty roster means the receiver is in no party.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class PartyChangedEvent : PacketBase<PartyChangedEvent>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => SocialOpCode.PartyChangedEvent;

    /// <summary>Member names, at most <see cref="SocialLimits.MaxPartyMembers"/>.</summary>
    [SerializeOrder(0)]
    public string[] Names { get; set; } = [];

    /// <summary>Whether the member at the same index is connected.</summary>
    [SerializeOrder(1)]
    public bool[] Online { get; set; } = [];

    /// <summary>Index of the leader.</summary>
    [SerializeOrder(2)]
    public byte LeaderIndex { get; set; }

    /// <summary>Index of the receiver.</summary>
    [SerializeOrder(3)]
    public byte SelfIndex { get; set; }
}
