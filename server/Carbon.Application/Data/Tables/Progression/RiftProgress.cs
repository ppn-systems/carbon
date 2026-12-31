// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Nalix.Database.Abstractions.Attributes;

namespace Carbon.Application.Data.Tables.Progression;

[Table("rift_progress")]
internal partial struct RiftProgress
{
    [Key]
    public Guid CharacterId;

    public int BestTier;
    public int Day;
    public int Taken;
}
