// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Nalix.Database.Abstractions.Attributes;

namespace Carbon.Application.Data.Tables.Progression;

[Table("character_achievements")]
internal partial struct CharacterAchievement
{
    [Key]
    public Guid CharacterId;

    public string Counters;
    public string Earned;
    public string TitleId;
}
