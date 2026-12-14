// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;

namespace Carbon.Abstractions.Persistence;

/// <summary>
/// Persistence repository for per-character Codex &amp; Cosmetic Wardrobe state (<c>character_codex</c>, ADR-079).
/// </summary>
public interface ICodexStore
{
    /// <summary>Loads the persisted Codex record for <paramref name="characterId"/>, or <see langword="null"/> if none exists yet.</summary>
    Task<CharacterCodexRecord?> LoadAsync(Guid characterId, CancellationToken ct = default);

    /// <summary>Inserts or updates the Codex record for a character.</summary>
    Task UpsertAsync(CharacterCodexRecord record, CancellationToken ct = default);
}
