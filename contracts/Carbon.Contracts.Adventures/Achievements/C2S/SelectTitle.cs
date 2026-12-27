// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Diagnostics.CodeAnalysis;
using Carbon.Contracts.Adventures.Achievements.S2C;
using Carbon.Contracts.Common.Wire;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Adventures.Achievements.C2S;

/// <summary>
/// Client chooses the title shown beside its name (ADR-108 D6). The server answers with one <see cref="AchievementsChangedEvent"/>.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class SelectTitle : PacketBase<SelectTitle>, IPacketStaticOpcode, IPacketValidatable
{
    /// <summary>Longest title id a client may send.</summary>
    public const int MaxTitleId = 32;

    /// <inheritdoc/>
    public static ushort StaticOpCode => AdventureOpCode.SelectTitle;

    /// <summary>The title to show; empty shows the realm title again.</summary>
    [SerializeOrder(0)]
    public string TitleId { get; set; } = string.Empty;

    /// <inheritdoc/>
    public bool Validate([NotNullWhen(false)] out string? failureReason)
    {
        bool fits = WireBounds.Text(this.TitleId, MaxTitleId, MaxTitleId);
        failureReason = fits ? null : "SelectTitle is out of its bounds.";
        return fits;
    }
}
