// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Identity.Characters.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Identity.Characters.C2S;

/// <summary>
/// Client request for all characters belonging to the authenticated account.
/// Server streams <see cref="ListCharactersReply"/> items ending in a terminator.
/// </summary>
[Packet]
[PacketIdempotent]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class ListCharacters : PacketBase<ListCharacters>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => IdentityOpCode.ListCharacters;
}
