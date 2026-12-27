// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Adventures.Quests.S2C;

/// <summary>
/// Server push about the owner's own quest chain (ADR-107): sent on entering a world and after every change.
/// The quests themselves come from the synced <c>quests.json</c>.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class QuestChangedEvent : PacketBase<QuestChangedEvent>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => AdventureOpCode.QuestChangedEvent;

    /// <summary>Quests of the chain already turned in; the current quest is the next one.</summary>
    [SerializeOrder(0)]
    public ushort Completed { get; set; }

    /// <summary>Whether the current quest is accepted.</summary>
    [SerializeOrder(1)]
    public bool Accepted { get; set; }

    /// <summary>Progress of the accepted quest's goal.</summary>
    [SerializeOrder(2)]
    public uint Progress { get; set; }

    /// <summary>Whether the tracker line is shown.</summary>
    [SerializeOrder(3)]
    public bool Tracked { get; set; }
}
