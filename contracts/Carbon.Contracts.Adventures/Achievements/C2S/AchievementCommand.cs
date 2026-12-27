// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Adventures.Achievements.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Adventures.Achievements.C2S;

/// <summary>
/// One achievement request (ADR-108 D6): ask for progress or choose the shown title. The server answers with one
/// <see cref="AchievementsChangedEvent"/> whose <see cref="AchievementsChangedEvent.IsReply"/> is set.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class AchievementCommand : PacketBase<AchievementCommand>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => AdventureOpCode.AchievementCommand;

    /// <summary>What to do.</summary>
    [SerializeOrder(0)]
    public AchievementAction Action { get; set; }

    /// <summary>The title to show (select only); empty shows the realm title again.</summary>
    [SerializeOrder(1)]
    public string TitleId { get; set; } = string.Empty;
}
