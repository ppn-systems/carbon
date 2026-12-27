// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Adventures.Achievements.S2C;

/// <summary>
/// Titles shown beside player names (ADR-108 D4), keyed by character name like the guild tags. On world
/// entry the player gets every online titled player (<see cref="Replace"/>); afterwards only changes.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class PlayerTitlesChangedEvent : PacketBase<PlayerTitlesChangedEvent>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => AdventureOpCode.PlayerTitlesChangedEvent;

    /// <summary>Whether this replaces every title the client knows.</summary>
    [SerializeOrder(0)]
    public bool Replace { get; set; }

    /// <summary>Character names.</summary>
    [SerializeOrder(1)]
    public string[] Names { get; set; } = [];

    /// <summary>The title id of the player at the same index; empty clears it.</summary>
    [SerializeOrder(2)]
    public string[] TitleIds { get; set; } = [];
}
