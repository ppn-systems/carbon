// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;

namespace Carbon.Abstractions.Persistence;

/// <summary>Persistence of achievement progress (ADR-108 D7).</summary>
public interface IAchievementStore
{
    /// <summary>Loads a character's record, or <see langword="null"/> when none was saved.</summary>
    Task<CharacterAchievementRecord?> LoadAsync(Guid characterId, CancellationToken ct = default);

    /// <summary>Inserts or replaces a character's record.</summary>
    Task UpsertAsync(CharacterAchievementRecord record, CancellationToken ct = default);
}
