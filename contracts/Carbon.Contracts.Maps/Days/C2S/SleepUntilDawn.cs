// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Days.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Maps.Days.C2S;

/// <summary>
/// The client, lying in a bed of a singleplayer world, asks to sleep until dawn (ADR-200 D6). Answered with a
/// <c>MutationResult</c>; an accepted one also pushes <see cref="NightSleepChangedEvent"/> as the sleep goes.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class SleepUntilDawn : PacketBase<SleepUntilDawn>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => MapOpCode.SleepUntilDawn;
}
