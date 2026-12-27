// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Adventures.Quests.C2S;

/// <summary>
/// Client turns the finished quest in (ADR-107, ADR-121). Answered with a <c>MutationResult</c>; the chain's new state is pushed.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class TurnInQuest : PacketBase<TurnInQuest>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => AdventureOpCode.TurnInQuest;

    /// <summary>Network id of the quest giver stood beside.</summary>
    [SerializeOrder(0)]
    public ulong NpcNetworkId { get; set; }
}
