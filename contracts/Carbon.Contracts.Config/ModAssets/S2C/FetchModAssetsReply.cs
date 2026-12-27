// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Config.ModAssets.C2S;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Config.ModAssets.S2C;

/// <summary>
/// One chunk of a synced mod asset file in a stream response to <see cref="FetchModAssets"/> (ADR-071).
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class FetchModAssetsReply : PacketBase<FetchModAssetsReply>, IPacketStaticOpcode, IPacketStreamable, IPacketStreamTerminator
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => ConfigOpCode.FetchModAssetsReply;

    /// <inheritdoc/>
    [SerializeOrder(0)]
    public bool IsEndOfStream { get; set; }

    /// <inheritdoc/>
    [SerializeOrder(1)]
    public bool IsTerminator { get; set; }

    /// <summary>Canonical mod asset wire path.</summary>
    [SerializeOrder(2)]
    public string Path { get; set; } = string.Empty;

    /// <summary>64-bit FNV-1a hash of the complete asset file.</summary>
    [SerializeOrder(3)]
    public ulong ContentHash { get; set; }

    /// <summary>Total byte length of the complete asset file.</summary>
    [SerializeOrder(4)]
    public int TotalLength { get; set; }

    /// <summary>Byte offset of <see cref="Payload"/> within the asset file.</summary>
    [SerializeOrder(5)]
    public int Offset { get; set; }

    /// <summary>Chunk bytes.</summary>
    [SerializeOrder(6)]
    public ReadOnlyMemory<byte> Payload { get; set; }
}
