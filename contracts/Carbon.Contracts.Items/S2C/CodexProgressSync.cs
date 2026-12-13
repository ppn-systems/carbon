// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Items.S2C;

/// <summary>
/// Scalar-only live Codex progress notification sent when a player records a monster kill,
/// explores a new biome, or discovers a new item (ADR-079).
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class CodexProgressSync : PacketBase<CodexProgressSync>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => ItemOpCode.CodexProgress;

    /// <summary>Type of progress update.</summary>
    [SerializeOrder(0)]
    public CodexProgressKind Kind { get; set; }

    /// <summary>Monster archetype ID, biome kind value, or item ID.</summary>
    [SerializeOrder(1)]
    public ushort TargetId { get; set; }

    /// <summary>Updated kill count for <see cref="CodexProgressKind.MonsterKill"/>, or <c>1</c> for biome/item discovery.</summary>
    [SerializeOrder(2)]
    public uint NewCount { get; set; }

    /// <summary>Updated bitmask of unlocked Codex titles.</summary>
    [SerializeOrder(3)]
    public ulong UnlockedTitleMask { get; set; }

    /// <summary>Newly unlocked title ID (<c>0</c> if none, else <c>1..12</c>).</summary>
    [SerializeOrder(4)]
    public ushort NewlyUnlockedTitleId { get; set; }
}
