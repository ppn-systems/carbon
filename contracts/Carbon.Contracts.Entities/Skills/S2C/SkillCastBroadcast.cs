// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Entities.Skills.S2C;

/// <summary>
/// Broadcasts active ability cast VFX origin and aim direction to nearby observers.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class SkillCastBroadcast : PacketBase<SkillCastBroadcast>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => EntityOpCode.SkillCastBroadcast;

    /// <summary>Network entity ID of the casting actor.</summary>
    [SerializeOrder(0)]
    public ulong CasterNetworkId { get; set; }

    /// <summary>Activated skill slot (<c>1..3</c>).</summary>
    [SerializeOrder(1)]
    public byte AbilitySlot { get; set; }

    /// <summary>Target world aim X coordinate.</summary>
    [SerializeOrder(2)]
    public float AimX { get; set; }

    /// <summary>Target world aim Y coordinate.</summary>
    [SerializeOrder(3)]
    public float AimY { get; set; }

    /// <summary>Learned mastery rank (<c>1..5</c>) for tier-evolved skill VFX (ADR-048).</summary>
    [SerializeOrder(4)]
    public byte SkillRank { get; set; } = 1;
}
