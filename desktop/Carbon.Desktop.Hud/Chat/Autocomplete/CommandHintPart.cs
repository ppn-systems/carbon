// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Chat.Autocomplete;

/// <summary>A piece of the line above the chat field; the accented one is the argument being typed.</summary>
internal readonly record struct CommandHintPart(string Text, bool IsAccent);
