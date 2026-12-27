// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics.CodeAnalysis;
using Carbon.Contracts.Common.Wire;
using Carbon.Contracts.Identity.Characters.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Identity.Characters.C2S;

/// <summary>
/// Client request to enter the authoritative world simulation with the specified character.
/// Server responds with <see cref="SelectCharacterReply"/>.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class SelectCharacter : PacketBase<SelectCharacter>, IPacketStaticOpcode, IPacketValidatable
{
    /// <summary>Most appearance options.</summary>
    public const int MaxAppearanceOptions = CharacterLook.MaxOptions;

    /// <inheritdoc/>
    public static ushort StaticOpCode => IdentityOpCode.SelectCharacter;

    /// <summary>Identifier of the character to spawn.</summary>
    [SerializeOrder(0)]
    public Guid CharacterId { get; set; }

    /// <summary>When <see langword="true"/>, applies the client's profile look before entering the world.</summary>
    [SerializeOrder(1)]
    public bool HasLook { get; set; }

    /// <summary>Requested race id (<c>races.json</c>, ADR-042) when <see cref="HasLook"/> is set.</summary>
    [SerializeOrder(2)]
    public ushort RaceId { get; set; }

    /// <summary>Requested body type id within the race when <see cref="HasLook"/> is set.</summary>
    [SerializeOrder(3)]
    public byte BodyType { get; set; }

    /// <summary>Requested appearance option choices when <see cref="HasLook"/> is set.</summary>
    [SerializeOrder(4)]
    public byte[] AppearanceOptions { get; set; } = [];

    /// <inheritdoc/>
    public bool Validate([NotNullWhen(false)] out string? failureReason)
    {
        bool fits = WireBounds.Count(this.AppearanceOptions, MaxAppearanceOptions);
        failureReason = fits ? null : "SelectCharacter is out of its bounds.";
        return fits;
    }
}
