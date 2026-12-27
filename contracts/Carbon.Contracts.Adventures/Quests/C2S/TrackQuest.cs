// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Adventures.Quests.C2S;

/// <summary>
/// Client shows or hides the current quest on the tracker (ADR-107, ADR-121). Answered with a <c>MutationResult</c>; the chain's new state is pushed.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class TrackQuest : PacketBase<TrackQuest>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => AdventureOpCode.TrackQuest;

    /// <summary>Whether the quest is tracked.</summary>
    [SerializeOrder(0)]
    public bool Tracked { get; set; }
}
