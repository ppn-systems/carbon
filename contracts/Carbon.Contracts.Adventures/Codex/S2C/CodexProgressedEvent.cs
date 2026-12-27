// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Adventures.Codex.S2C;

/// <summary>
/// Scalar-only live Codex progress notification sent when a player records a monster kill,
/// explores a new biome, or discovers a new item (ADR-079).
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class CodexProgressedEvent : PacketBase<CodexProgressedEvent>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => AdventureOpCode.CodexProgressedEvent;

    /// <summary>Type of progress update.</summary>
    [SerializeOrder(0)]
    public CodexProgressKind Kind { get; set; }

    /// <summary>Monster archetype ID, biome kind value, or item ID.</summary>
    [SerializeOrder(1)]
    public ushort TargetId { get; set; }

    /// <summary>Updated kill count for <see cref="CodexProgressKind.MonsterKill"/>, or <c>1</c> for biome/item discovery.</summary>
    [SerializeOrder(2)]
    public uint NewCount { get; set; }

    /// <summary>Possible drop item IDs populated only on the monster kill that unlocks Bestiary Tier 3 (empty otherwise).</summary>
    [SerializeOrder(3)]
    public ushort[] UnlockedDropItemIds { get; set; } = [];
}
