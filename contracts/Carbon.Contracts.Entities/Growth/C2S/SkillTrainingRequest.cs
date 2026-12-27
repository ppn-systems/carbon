// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Entities.Growth.C2S;

/// <summary>
/// Client request to start, skip with Diamonds, or cancel timed skill training at a Skill Master NPC (ADR-080).
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class SkillTrainingRequest : PacketBase<SkillTrainingRequest>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => EntityOpCode.SkillTrainingRequest;

    /// <summary>Network id of the nearby Skill Master NPC.</summary>
    [SerializeOrder(0)]
    public ulong NpcNetworkId { get; set; }

    /// <summary>Numeric skill identifier (<c>skills.json</c>).</summary>
    [SerializeOrder(1)]
    public ushort SkillId { get; set; }

    /// <summary>Requested training operation.</summary>
    [SerializeOrder(2)]
    public SkillTrainingOp Operation { get; set; }
}
