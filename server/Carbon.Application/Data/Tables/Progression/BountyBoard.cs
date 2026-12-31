// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Nalix.Database.Abstractions.Attributes;

namespace Carbon.Application.Data.Tables.Progression;

[Table("bounty_boards")]
internal partial struct BountyBoard
{
    [Key]
    public Guid CharacterId;

    public int DayNumber;
    public ushort Stamp;
    public byte TurnsUsed;
    public byte? SlotIndex;
    public ushort? TargetId;
    public ushort? RequiredCount;
    public ushort? Progress;
}
