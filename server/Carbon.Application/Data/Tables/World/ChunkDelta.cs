// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Database.Abstractions.Attributes;

namespace Carbon.Application.Data.Tables.World;

[Table("world_chunk_deltas")]
[Index(nameof(WorldId), nameof(ChunkX), nameof(ChunkY), IsUnique = true)]
internal partial struct ChunkDelta
{
    [Key]
    [AutoIncrement]
    public ulong Id;

    public string WorldId;
    public int ChunkX;
    public int ChunkY;
    public uint Revision;
    public ushort GeneratorVersion;
    public byte[] Payload;
}
