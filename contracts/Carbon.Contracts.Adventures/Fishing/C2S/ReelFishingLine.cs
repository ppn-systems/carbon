// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Adventures.Fishing.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Adventures.Fishing.C2S;

/// <summary>
/// The client reels in its running cast (ADR-083 D1). Answered with a <c>MutationResultEvent</c>; the result of the cast
/// follows as <see cref="FishingChangedEvent"/>.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class ReelFishingLine : PacketBase<ReelFishingLine>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => AdventureOpCode.ReelFishingLine;
}
