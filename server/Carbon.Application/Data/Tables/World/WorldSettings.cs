// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Database.Abstractions.Attributes;

namespace Carbon.Application.Data.Tables.World;

[Table("world_settings")]
internal partial struct WorldSettings
{
    [Key]
    public string WorldId;

    public ulong Seed;
    public float Frequency;
    public float TileSize;
    public string Generator;
    public ushort GeneratorVersion;
}
