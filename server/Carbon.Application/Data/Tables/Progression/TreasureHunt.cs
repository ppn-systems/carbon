// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Nalix.Database.Abstractions.Attributes;

namespace Carbon.Application.Data.Tables.Progression;

[Table("treasure_hunts")]
internal partial struct TreasureHunt
{
    [Key]
    public Guid CharacterId;

    public byte Tier;
    public string WorldId;
    public int TileX;
    public int TileY;
    public int CentreX;
    public int CentreY;
}
