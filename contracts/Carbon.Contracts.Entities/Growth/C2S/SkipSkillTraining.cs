// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Entities.Growth.C2S;

/// <summary>
/// Client request to finish the running skill training at once by spending Diamonds (ADR-080).
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class SkipSkillTraining : PacketBase<SkipSkillTraining>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => EntityOpCode.SkipSkillTraining;

    /// <summary>Network id of the nearby Skill Master NPC; zero when the player is at none.</summary>
    [SerializeOrder(0)]
    public ulong NpcNetworkId { get; set; }
}
