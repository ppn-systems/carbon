// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Hud.Chat.Messages;

/// <summary>One entry of the name menu.</summary>
/// <param name="TextKey">The text key of its label.</param>
/// <param name="IsDangerous">Whether it is drawn as a harm to the other player.</param>
/// <param name="Choose">What it does.</param>
internal readonly record struct ChatMenuEntry(string TextKey, bool IsDangerous, Action<ChatMenuPick> Choose);
