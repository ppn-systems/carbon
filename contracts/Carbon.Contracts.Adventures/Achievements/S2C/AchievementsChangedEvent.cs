// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Adventures.Achievements.C2S;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Adventures.Achievements.S2C;

/// <summary>
/// The receiver's achievement progress (ADR-108 D6): sent once it is loaded, after each achievement earned and as the
/// answer to an <see cref="AchievementCommand"/>.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class AchievementsChangedEvent : PacketBase<AchievementsChangedEvent>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => AdventureOpCode.AchievementsChangedEvent;

    /// <summary>Whether this answers a request.</summary>
    [SerializeOrder(0)]
    public bool IsReply { get; set; }

    /// <summary>Why a request was refused.</summary>
    [SerializeOrder(1)]
    public AchievementResult Result { get; set; }

    /// <summary>The shown title id; empty when none.</summary>
    [SerializeOrder(2)]
    public string TitleId { get; set; } = string.Empty;

    /// <summary>Progress per counter, indexed by the shared <c>AchievementCounter</c> number.</summary>
    [SerializeOrder(3)]
    public uint[] Counters { get; set; } = [];

    /// <summary>Ids of the achievements earned (<c>achievements.json</c>).</summary>
    [SerializeOrder(4)]
    public string[] EarnedIds { get; set; } = [];
}
