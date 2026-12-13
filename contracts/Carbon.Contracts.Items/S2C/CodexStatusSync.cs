// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Items.S2C;

/// <summary>
/// Language-neutral full character Codex, unlocked Tier-3 drops, and Cosmetic Wardrobe state (ADR-079).
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class CodexStatusSync : PacketBase<CodexStatusSync>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => ItemOpCode.CodexStatus;

    /// <summary><see cref="OpStatus.Ok"/>, or why the preceding <see cref="C2S.CodexAction"/> was refused.</summary>
    [SerializeOrder(0)]
    public OpStatus Status { get; set; }

    /// <summary>Bitmask of discovered <c>BiomeKind</c> values (<c>1u &lt;&lt; (byte)biome</c>).</summary>
    [SerializeOrder(1)]
    public uint DiscoveredBiomeMask { get; set; }

    /// <summary>Bitmask of unlocked Codex title IDs (bit <c>titleId</c> set for <c>1..12</c>).</summary>
    [SerializeOrder(2)]
    public ulong UnlockedTitleMask { get; set; }

    /// <summary>Cosmetic override for Head armor (<c>0</c> = default, <c>0xFFFF</c> = hidden, else armor item ID).</summary>
    [SerializeOrder(3)]
    public ushort CosmeticHeadId { get; set; }

    /// <summary>Cosmetic override for Chest armor (<c>0</c> = default, <c>0xFFFF</c> = hidden, else armor item ID).</summary>
    [SerializeOrder(4)]
    public ushort CosmeticChestId { get; set; }

    /// <summary>Cosmetic override for Legs armor (<c>0</c> = default, <c>0xFFFF</c> = hidden, else armor item ID).</summary>
    [SerializeOrder(5)]
    public ushort CosmeticLegsId { get; set; }

    /// <summary>Cosmetic override for Feet armor (<c>0</c> = default, <c>0xFFFF</c> = hidden, else armor item ID).</summary>
    [SerializeOrder(6)]
    public ushort CosmeticFeetId { get; set; }

    /// <summary>Currently equipped Codex title ID (<c>0</c> = none, <c>1..12</c> = title ID).</summary>
    [SerializeOrder(7)]
    public ushort EquippedTitleId { get; set; }

    /// <summary>Monster archetype IDs with at least 1 recorded kill.</summary>
    [SerializeOrder(8)]
    public ushort[] MonsterArchetypeIds { get; set; } = [];

    /// <summary>Kill counts parallel to <see cref="MonsterArchetypeIds"/>.</summary>
    [SerializeOrder(9)]
    public uint[] MonsterKillCounts { get; set; } = [];

    /// <summary>Discovered item, food, consumable, weapon, and armor IDs.</summary>
    [SerializeOrder(10)]
    public ushort[] DiscoveredItemIds { get; set; } = [];

    /// <summary>Monster archetype ID owning each Tier-3 unlocked drop entry in <see cref="DropItemIds"/>.</summary>
    [SerializeOrder(11)]
    public ushort[] DropOwnerArchetypeIds { get; set; } = [];

    /// <summary>Distinct possible drop item IDs parallel to <see cref="DropOwnerArchetypeIds"/> (no drop weights exposed).</summary>
    [SerializeOrder(12)]
    public ushort[] DropItemIds { get; set; } = [];
}
