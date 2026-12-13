// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Entities.S2C;

/// <summary>
/// Broadcasts updated visible armor, held weapon, enhancement glow, and level for an AoI player entity.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class EntityEquipmentChanged : PacketBase<EntityEquipmentChanged>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => EntityOpCode.EntityEquipmentChanged;

    /// <summary>Target player network entity ID.</summary>
    [SerializeOrder(0)]
    public ulong NetworkId { get; set; }

    /// <summary>Equipped head armor item ID.</summary>
    [SerializeOrder(1)]
    public ushort EquippedHeadId { get; set; }

    /// <summary>Equipped chest armor item ID.</summary>
    [SerializeOrder(2)]
    public ushort EquippedChestId { get; set; }

    /// <summary>Equipped leg armor item ID.</summary>
    [SerializeOrder(3)]
    public ushort EquippedLegsId { get; set; }

    /// <summary>Equipped footwear armor item ID.</summary>
    [SerializeOrder(4)]
    public ushort EquippedFeetId { get; set; }

    /// <summary>Active held weapon/tool item ID.</summary>
    [SerializeOrder(5)]
    public ushort EquippedWeaponId { get; set; }

    /// <summary>Active weapon enhancement level (<c>0..10</c>).</summary>
    [SerializeOrder(6)]
    public byte WeaponUpgradeLevel { get; set; }

    /// <summary>Current character level.</summary>
    [SerializeOrder(7)]
    public ushort Level { get; set; } = 1;

    /// <summary>Updated derived maximum health points (0 when unchanged).</summary>
    [SerializeOrder(8)]
    public float MaxHealth { get; set; }

    /// <summary>Packed <c>EnchantGlow</c> of the held weapon (lines <c>0..4</c> in bits 0-2, dominant category in bits 4-6) for its enchant aura (ADR-052, ADR-054).</summary>
    [SerializeOrder(9)]
    public byte WeaponEnchantLines { get; set; }

    /// <summary>Forge level (<c>0..10</c>) of the worn head armour piece, for its forge sheen on other players (ADR-055).</summary>
    [SerializeOrder(10)]
    public byte HeadUpgradeLevel { get; set; }

    /// <summary>Forge level (<c>0..10</c>) of the worn chest armour piece, for its forge sheen on other players (ADR-055).</summary>
    [SerializeOrder(11)]
    public byte ChestUpgradeLevel { get; set; }

    /// <summary>Forge level (<c>0..10</c>) of the worn legs armour piece, for its forge sheen on other players (ADR-055).</summary>
    [SerializeOrder(12)]
    public byte LegsUpgradeLevel { get; set; }

    /// <summary>Forge level (<c>0..10</c>) of the worn feet armour piece, for its forge sheen on other players (ADR-055).</summary>
    [SerializeOrder(13)]
    public byte FeetUpgradeLevel { get; set; }

    /// <summary>Packed <c>EnchantGlow</c> of the worn head armour piece, for its enchant aura on other players (ADR-055).</summary>
    [SerializeOrder(14)]
    public byte HeadEnchantGlow { get; set; }

    /// <summary>Packed <c>EnchantGlow</c> of the worn chest armour piece, for its enchant aura on other players (ADR-055).</summary>
    [SerializeOrder(15)]
    public byte ChestEnchantGlow { get; set; }

    /// <summary>Packed <c>EnchantGlow</c> of the worn legs armour piece, for its enchant aura on other players (ADR-055).</summary>
    [SerializeOrder(16)]
    public byte LegsEnchantGlow { get; set; }

    /// <summary>Packed <c>EnchantGlow</c> of the worn feet armour piece, for its enchant aura on other players (ADR-055).</summary>
    [SerializeOrder(17)]
    public byte FeetEnchantGlow { get; set; }

    /// <summary>Equipped Codex title ID (<c>0</c> = none, <c>1..12</c> = title ID, ADR-079).</summary>
    [SerializeOrder(18)]
    public ushort EquippedTitleId { get; set; }
}
