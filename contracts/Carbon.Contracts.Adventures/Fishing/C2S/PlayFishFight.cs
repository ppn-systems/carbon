// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Diagnostics.CodeAnalysis;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Adventures.Fishing.C2S;

/// <summary>
/// The client's next steps of the contest on its line (ADR-208): whether the primary action was held in each. Sent a few
/// times a second while the contest runs and answered with a <c>MutationResult</c>: <c>Conflict</c> for steps that run
/// ahead of the time passed, <c>Invalid</c> for steps that do not begin where the server stands, <c>NotFound</c> without a
/// contest. It never says how the contest ended.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class PlayFishFight : PacketBase<PlayFishFight>, IPacketStaticOpcode, IPacketValidatable
{
    /// <summary>Most steps one packet holds: one bit of <see cref="Held"/> each.</summary>
    public const int MaxCount = 64;

    /// <inheritdoc/>
    public static ushort StaticOpCode => AdventureOpCode.PlayFishFight;

    /// <summary>Steps of the contest sent before these.</summary>
    [SerializeOrder(0)]
    public ushort FirstStep { get; set; }

    /// <summary>Steps in this packet.</summary>
    [SerializeOrder(1)]
    public byte Count { get; set; }

    /// <summary>One bit per step, the first in the lowest; set while the primary action was held.</summary>
    [SerializeOrder(2)]
    public ulong Held { get; set; }

    /// <inheritdoc/>
    public bool Validate([NotNullWhen(false)] out string? failureReason)
    {
        bool fits = this.Count is > 0 and <= MaxCount && (this.Count == MaxCount || this.Held >> this.Count == 0UL);
        failureReason = fits ? null : "PlayFishFight is out of its bounds.";
        return fits;
    }
}
