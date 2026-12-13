// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Common;

namespace Carbon.Desktop.Abstractions.Singleplayer;

/// <summary>
/// Metadata describing a local offline singleplayer world stored on disk (ADR-064).
/// </summary>
/// <param name="Id">Folder identifier (safe lowercase slug) under the worlds root directory.</param>
/// <param name="Name">Player-chosen display name of the world.</param>
/// <param name="Seed">Deterministic terrain generation seed.</param>
/// <param name="CreatedUtc">UTC timestamp when the world was created.</param>
/// <param name="LastPlayedUtc">UTC timestamp when the world was last opened.</param>
/// <param name="WorldDirectory">Directory containing <c>world.ini</c> and <c>world.db</c>.</param>
/// <param name="DatabasePath">SQLite database file path passed to the integrated local host.</param>
/// <param name="GeneratorVersion">World terrain generator version recorded when created.</param>
/// <param name="AllowCheats">Whether administrative slash commands are unlocked for this local world (ADR-065).</param>
/// <param name="CheatsUsed">Sticky flag recording whether cheats have ever been activated on this local world (ADR-065).</param>
/// <param name="DefaultGameMode">Initial game mode (<see cref="GameMode.Survival"/> or <see cref="GameMode.Creative"/>) persisted for the world (ADR-078).</param>
public sealed record LocalWorldEntry(
    string Id,
    string Name,
    ulong Seed,
    DateTimeOffset CreatedUtc,
    DateTimeOffset LastPlayedUtc,
    string WorldDirectory,
    string DatabasePath,
    int GeneratorVersion = 1,
    bool AllowCheats = false,
    bool CheatsUsed = false,
    GameMode DefaultGameMode = GameMode.Survival)
{
    /// <summary>Maximum allowed display name length enforced across store and UI input.</summary>
    public const int MaxNameLength = 48;
}
