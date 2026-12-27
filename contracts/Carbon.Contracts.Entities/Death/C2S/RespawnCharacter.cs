// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Entities.Death.C2S;

/// <summary>
/// A dead player asks to respawn (ADR-031), either returning free to the spawn sanctuary or spending 1 diamond to
/// revive in place. Answered with a <c>MutationResultEvent</c>.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class RespawnCharacter : PacketBase<RespawnCharacter>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => EntityOpCode.RespawnCharacter;

    /// <summary>Chosen revival mode (sanctuary return vs in-place diamond revive).</summary>
    [SerializeOrder(0)]
    public RespawnMode Mode { get; set; }
}
