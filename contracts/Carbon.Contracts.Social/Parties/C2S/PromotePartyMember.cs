// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Diagnostics.CodeAnalysis;
using Carbon.Contracts.Common.Characters;
using Carbon.Contracts.Common.Wire;
using Carbon.Contracts.Social.Parties.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Social.Parties.C2S;

/// <summary>
/// Hands the lead to a member; leader only (ADR-101). The server answers with system notices and, when the roster
/// changes, a <see cref="PartyChangedEvent"/>.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class PromotePartyMember : PacketBase<PromotePartyMember>, IPacketStaticOpcode, IPacketValidatable
{
    /// <summary>Longest <see cref="TargetName"/>.</summary>
    public const int MaxTargetName = CharacterNameLimits.MaxLength;

    /// <inheritdoc/>
    public static ushort StaticOpCode => SocialOpCode.PromotePartyMember;

    /// <summary>The member's character name.</summary>
    [SerializeOrder(0)]
    public string TargetName { get; set; } = string.Empty;

    /// <inheritdoc/>
    public bool Validate([NotNullWhen(false)] out string? failureReason)
    {
        bool fits = WireBounds.Text(this.TargetName, MaxTargetName);
        failureReason = fits ? null : "PromotePartyMember is out of its bounds.";
        return fits;
    }
}
