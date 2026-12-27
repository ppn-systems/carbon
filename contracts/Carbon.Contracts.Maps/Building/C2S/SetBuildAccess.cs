// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Diagnostics.CodeAnalysis;
using Carbon.Contracts.Common.Characters;
using Carbon.Contracts.Common.Wire;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Maps.Building.C2S;

/// <summary>
/// Opcode <c>0x302A</c>. Client asks the server to grant or revoke shared building and door access
/// for another player character by name (ADR-046 D1/D3).
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class SetBuildAccess : PacketBase<SetBuildAccess>, IPacketStaticOpcode, IPacketValidatable
{
    /// <summary>Longest character name.</summary>
    public const int MaxTargetCharacterName = CharacterNameLimits.MaxLength;

    /// <inheritdoc/>
    public static ushort StaticOpCode => MapOpCode.SetBuildAccess;

    /// <summary>Character name of the guest player to allow or revoke.</summary>
    [SerializeOrder(0)]
    public string TargetCharacterName { get; set; } = string.Empty;

    /// <summary><see langword="true"/> to grant shared build/door access; <see langword="false"/> to revoke.</summary>
    [SerializeOrder(1)]
    public bool Allow { get; set; }

    /// <inheritdoc/>
    public bool Validate([NotNullWhen(false)] out string? failureReason)
    {
        bool fits = WireBounds.Text(this.TargetCharacterName, MaxTargetCharacterName);
        failureReason = fits ? null : "SetBuildAccess is out of its bounds.";
        return fits;
    }
}
