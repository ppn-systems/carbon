// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Abstractions.Persistence.Identity;

/// <summary>
/// The shrines a character used on one UTC day (ADR-126 D12). Only that day is kept, in the character's own row.
/// </summary>
/// <param name="Day">UTC day number, days since 1970-01-01; 0 when no shrine was ever used.</param>
/// <param name="Tiles">The tiles used that day as <c>x,y</c> pairs joined by <c>;</c>; <see langword="null"/> or empty for none.</param>
public readonly record struct CharacterShrines(int Day, string? Tiles);
