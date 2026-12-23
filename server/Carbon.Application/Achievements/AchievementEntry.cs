// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Progression.Achievements;

namespace Carbon.Application.Achievements;

/// <summary>One character's progress, kept while online or until it is saved. Guarded by the ledger's gate.</summary>
internal sealed class AchievementEntry(Guid characterId, int achievements)
{
    public Guid CharacterId { get; } = characterId;

    public ulong ConnectionId { get; set; }

    public string Name { get; set; } = string.Empty;

    /// <summary>Progress; before <see cref="IsLoaded"/> only what happened since the entry was made.</summary>
    public uint[] Counters { get; } = new uint[AchievementCatalog.CounterCount];

    /// <summary>Values already held, waiting for the load.</summary>
    public uint[] Seeds { get; } = new uint[AchievementCatalog.CounterCount];

    public bool[] Earned { get; } = new bool[achievements];

    public string TitleId { get; set; } = string.Empty;

    public bool IsLoaded { get; set; }

    public bool IsLoading { get; set; }

    public bool IsDirty { get; set; }

    public bool IsCreative { get; set; }
}
