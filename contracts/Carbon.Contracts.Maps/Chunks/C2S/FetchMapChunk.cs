// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Chunks.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Maps.Chunks.C2S;

/// <summary>
/// Sent by the client when a chunk enters its streaming radius.
/// Server responds with a stream of <see cref="FetchMapChunkReply"/> ending in a terminator,
/// or with only the terminator when <see cref="KnownRevision"/> is already current.
/// </summary>
[Packet]
[PacketIdempotent]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class FetchMapChunk : PacketBase<FetchMapChunk>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => MapOpCode.FetchMapChunk;

    /// <summary>Chunk X coordinate.</summary>
    [SerializeOrder(0)]
    public int ChunkX { get; set; }

    /// <summary>Chunk Y coordinate.</summary>
    [SerializeOrder(1)]
    public int ChunkY { get; set; }

    /// <summary>Revision of the client's cached copy, or zero when it has none.</summary>
    [SerializeOrder(2)]
    public uint KnownRevision { get; set; }
}
