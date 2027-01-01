// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.App.Hud.Chat.Autocomplete;

/// <summary>
/// Single Brigadier-style autocomplete entry displayed above the chat input box (ADR-065).
/// </summary>
internal readonly record struct CommandSuggestion(string Token, string DisplayText, string Hint);
