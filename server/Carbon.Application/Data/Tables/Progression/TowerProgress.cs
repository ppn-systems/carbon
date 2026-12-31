// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Nalix.Database.Abstractions.Attributes;

namespace Carbon.Application.Data.Tables.Progression;

[Table("tower_progress")]
internal partial struct TowerProgress
{
    [Key]
    public Guid CharacterId;

    public int HighestFloor;
    public int Week;
    public int ClaimedMask;
}
