// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Chat;

namespace Carbon.Desktop.Hud.Chat.Messages;

/// <summary>A person chosen in the name menu and what an entry may act on.</summary>
/// <param name="State">The chat, for the entries that fill the input line.</param>
/// <param name="Session">The chat session.</param>
/// <param name="Actions">The other sessions.</param>
/// <param name="Name">The chosen player.</param>
/// <param name="SenderId">The player's entity network id (0 when unknown).</param>
internal readonly record struct ChatMenuPick(ChatPanelState State, IChatSession Session, IChatActions Actions, string Name, ulong SenderId);
