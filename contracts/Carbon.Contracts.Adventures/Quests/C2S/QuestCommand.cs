// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Adventures.Quests.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Adventures.Quests.C2S;

/// <summary>
/// The client accepts, turns in or tracks its current quest (ADR-107). Answered with a <c>MutationResultEvent</c>; a change
/// follows as <see cref="QuestChangedEvent"/>.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class QuestCommand : PacketBase<QuestCommand>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => AdventureOpCode.QuestCommand;

    /// <summary>What is asked for.</summary>
    [SerializeOrder(0)]
    public QuestAction Action { get; set; }

    /// <summary>For <see cref="QuestAction.Track"/>: <see langword="true"/> shows the tracker line.</summary>
    [SerializeOrder(1)]
    public bool Tracked { get; set; }

    /// <summary>Network id of the NPC the player is talking to; <c>0</c> from the quest book.</summary>
    [SerializeOrder(2)]
    public ulong NpcNetworkId { get; set; }
}
