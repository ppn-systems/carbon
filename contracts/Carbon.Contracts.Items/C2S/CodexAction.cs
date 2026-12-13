// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Items.C2S;

/// <summary>
/// Client request to query the Codex or equip/hide a cosmetic armor piece or title (ADR-079).
/// Answered with <see cref="S2C.CodexStatusSync"/>.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class CodexAction : PacketBase<CodexAction>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => ItemOpCode.CodexAction;

    /// <summary>Requested codex/wardrobe action.</summary>
    [SerializeOrder(0)]
    public CodexActionKind Action { get; set; }

    /// <summary>Cosmetic slot index (<c>0..3</c> = Head/Chest/Legs/Feet) when <see cref="Action"/> is <see cref="CodexActionKind.EquipCosmetic"/>.</summary>
    [SerializeOrder(1)]
    public byte SlotIndex { get; set; }

    /// <summary>Target item id (<c>0</c>, <c>0xFFFF</c>, or armor item id) or title id (<c>0..12</c>).</summary>
    [SerializeOrder(2)]
    public ushort TargetId { get; set; }
}
