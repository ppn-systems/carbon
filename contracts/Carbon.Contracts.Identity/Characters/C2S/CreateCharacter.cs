// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Identity.Characters.C2S;

/// <summary>
/// Client request to create a new character on the authenticated account: a name and a look, nothing else.
/// Characters start classless with an empty bag (ADR-030). Server responds with <see cref="Common.MutationResultEvent"/>.
/// </summary>
/// <remarks>
/// The server validates the structured look (<see cref="RaceId"/>, <see cref="BodyType"/>, and
/// <see cref="AppearanceOptions"/>) against <c>races.json</c> (ADR-042).
/// </remarks>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class CreateCharacter : PacketBase<CreateCharacter>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => IdentityOpCode.CreateCharacter;

    /// <summary>Display name of the new character.</summary>
    [SerializeOrder(0)]
    public string CharacterName { get; set; } = string.Empty;

    /// <summary>Race id of the new character (<c>races.json</c>, ADR-042).</summary>
    [SerializeOrder(1)]
    public ushort RaceId { get; set; }

    /// <summary>Body type id within the race (ADR-042).</summary>
    [SerializeOrder(2)]
    public byte BodyType { get; set; }

    /// <summary>One choice index per appearance option of the race, in the race's option order (ADR-042).</summary>
    [SerializeOrder(3)]
    public byte[] AppearanceOptions { get; set; } = [];
}
