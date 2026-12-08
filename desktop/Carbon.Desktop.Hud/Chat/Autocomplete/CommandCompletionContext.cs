// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Desktop.Hud.Chat.Autocomplete;

/// <summary>
/// Live snapshot of synced client completion catalogs and visible players passed to
/// <see cref="CommandSuggestionProvider"/> without per-frame heap allocations (ADR-065).
/// </summary>
internal readonly record struct CommandCompletionContext(
    IReadOnlyList<string> Players,
    IReadOnlyList<string> Items,
    IReadOnlyList<string> StatusEffects,
    IReadOnlyList<string> Enchantments,
    IReadOnlyList<string> Monsters,
    IReadOnlyList<string> Worlds)
{
    /// <summary>Gets an empty completion context.</summary>
    internal static CommandCompletionContext Empty => new([], [], [], [], [], []);
}
