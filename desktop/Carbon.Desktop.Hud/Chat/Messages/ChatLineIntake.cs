// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Hud.Chat.Autocomplete;

namespace Carbon.Desktop.Hud.Chat.Messages;

/// <summary>Takes the lines the server pushed into the chat, and remembers who spoke for name completion.</summary>
/// <param name="state">The chat.</param>
/// <param name="autocomplete">The completion that learns the names.</param>
internal sealed class ChatLineIntake(ChatPanelState state, ChatAutocompleteController autocomplete)
{
    private readonly List<ChatLine> _incoming = new(32);

    /// <summary>Drains the session's lines.</summary>
    public void Drain(IChatSession session)
    {
        _incoming.Clear();
        session.DrainIncoming(_incoming);
        for (int i = 0; i < _incoming.Count; i++)
        {
            ChatLine incoming = _incoming[i];
            if (incoming.SenderName.Length > 0 && !incoming.SenderName.StartsWith('['))
            {
                autocomplete.RecordKnownPlayer(incoming.SenderName);
            }

            state.Add(incoming);
        }

        _incoming.Clear();
    }
}
