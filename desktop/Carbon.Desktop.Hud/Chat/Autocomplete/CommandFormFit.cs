// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social.Commands;

namespace Carbon.Desktop.Hud.Chat.Autocomplete;

/// <summary>One way the typed words lie on a form.</summary>
/// <param name="Form">The form.</param>
/// <param name="Next">The index of the argument being typed, or -1 when the form is complete.</param>
/// <param name="IsStrict">Whether every typed word is a known value of its argument.</param>
internal readonly record struct CommandFormFit(CommandForm Form, int Next, bool IsStrict);
