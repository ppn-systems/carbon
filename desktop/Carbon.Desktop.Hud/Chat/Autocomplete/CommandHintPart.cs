// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Chat.Autocomplete;

/// <summary>A piece of the lines above the chat field; the accented one is the argument being typed.</summary>
/// <param name="Text">What it says.</param>
/// <param name="IsAccent">Whether it is the argument being typed.</param>
/// <param name="StartsRow">Whether it is the first piece of a form, which has a row of its own.</param>
internal readonly record struct CommandHintPart(string Text, bool IsAccent, bool StartsRow = false);
