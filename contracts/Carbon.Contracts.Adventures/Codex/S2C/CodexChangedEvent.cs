// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Adventures.Codex.S2C;

/// <summary>
/// Language-neutral full character Codex and unlocked Tier-3 drops state pushed by the server (ADR-079).
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class CodexChangedEvent : PacketBase<CodexChangedEvent>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => AdventureOpCode.CodexChangedEvent;

    /// <summary>Bitmask of discovered <c>BiomeKind</c> values (<c>1u &lt;&lt; (byte)biome</c>).</summary>
    [SerializeOrder(0)]
    public uint DiscoveredBiomeMask { get; set; }

    /// <summary>Monsters with at least 1 recorded kill.</summary>
    [SerializeOrder(1)]
    public CodexKillWire[] Kills { get; set; } = [];

    /// <summary>Discovered item, food, consumable, weapon, and armor IDs.</summary>
    [SerializeOrder(2)]
    public ushort[] DiscoveredItemIds { get; set; } = [];

    /// <summary>Unlocked Tier-3 drops.</summary>
    [SerializeOrder(3)]
    public CodexDropWire[] Drops { get; set; } = [];

    /// <summary>The heaviest landed of each fish.</summary>
    [SerializeOrder(4)]
    public CodexFishWire[] FishRecords { get; set; } = [];
}
