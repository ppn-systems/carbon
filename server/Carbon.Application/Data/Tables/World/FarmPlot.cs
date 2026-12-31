// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Database.Abstractions.Attributes;

namespace Carbon.Application.Data.Tables.World;

[Table("farm_plots")]
[Index(nameof(WorldId), nameof(TileX), nameof(TileY), IsUnique = true)]
internal partial struct FarmPlot
{
    [Key]
    [AutoIncrement]
    public ulong Id;

    [Index]
    public string WorldId;

    public int TileX;
    public int TileY;
    public ulong OwnerId;
    public byte Crop;
    public long PlantedAt;
    public long GrownSeconds;
    public long SettledAt;
    public long WateredUntil;
}
