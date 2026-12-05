// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Diagnostics.CodeAnalysis;
using System.Threading.Tasks;
using Nalix.Abstractions.Networking.Datagrams;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Codec.DataFrames;

namespace Carbon.Desktop.Networking.Session;

/// <summary>Sends gameplay packets over the session's transports; send failures go to the session's fault paths.</summary>
internal interface IGameplayPacketTransport
{
    /// <summary>Sends over TCP; does nothing while TCP is down.</summary>
    /// <typeparam name="TPacket">Packet type.</typeparam>
    /// <param name="packet">The packet (still owned by the caller).</param>
    /// <returns>A task that completes when the send finished.</returns>
    ValueTask SendTcpAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TPacket>(TPacket packet)
        where TPacket : PacketBase<TPacket>, IPacketStaticOpcode, new();

    /// <summary>Sends over UDP while it is up, else over TCP.</summary>
    /// <typeparam name="TPacket">Packet type.</typeparam>
    /// <param name="packet">The packet (still owned by the caller).</param>
    /// <param name="deliveryMethod">UDP delivery method.</param>
    /// <param name="channel">UDP channel.</param>
    /// <returns>A task that completes when the send finished.</returns>
    ValueTask SendGameplayAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TPacket>(TPacket packet, DeliveryMethod deliveryMethod, byte channel)
        where TPacket : PacketBase<TPacket>, IPacketStaticOpcode, new();
}
