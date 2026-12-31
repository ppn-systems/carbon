// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Progression.Achievements;

namespace Carbon.Application.Achievements.State;

/// <summary>One character's progress, kept while online or until it is saved. Guarded by the book's lock.</summary>
internal sealed class AchievementEntry(Guid characterId, AchievementCatalog catalog)
{
    public Guid CharacterId { get; } = characterId;

    public ulong ConnectionId { get; set; }

    public string Name { get; set; } = string.Empty;

    public AchievementTally Tally { get; } = new(catalog);

    public bool IsLoading { get; set; }

    public bool IsDirty { get; set; }
}
