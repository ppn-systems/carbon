// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Entities.Skills.C2S;

/// <summary>
/// Client request to assign a learned skill to one of the 9 active HUD skill bar slots (or clear the slot with <c>0</c>) (ADR-048).
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class EntityEquipSkill : PacketBase<EntityEquipSkill>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => EntityOpCode.EquipSkill;

    /// <summary>Zero-based active skill bar slot index (<c>0..8</c>).</summary>
    [SerializeOrder(0)]
    public byte SlotIndex { get; set; }

    /// <summary>Skill ID to assign, or <c>0</c> to clear the slot.</summary>
    [SerializeOrder(1)]
    public ushort SkillId { get; set; }
}
