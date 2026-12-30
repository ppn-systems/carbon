// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Hud.Chat.Autocomplete;

namespace Carbon.Desktop.Hud.Chat.Input;

/// <summary>The Up, Down and Tab keys of the open input line: completion first, then the history (ADR-065).</summary>
/// <param name="state">The chat.</param>
/// <param name="autocomplete">The command completion.</param>
internal sealed class ChatTypingKeys(ChatPanelState state, ChatAutocompleteController autocomplete)
{
    public void Handle(IChatSession session, bool upPressed, bool downPressed, bool tabPressed, bool shiftHeld)
    {
        if (!state.InputLine.IsTyping || (!upPressed && !downPressed && !tabPressed))
        {
            return;
        }

        autocomplete.SyncSessionCommands(session.AvailableCommands);
        if (autocomplete.TryHandleTypingKeys(state, upPressed, downPressed, tabPressed, shiftHeld))
        {
            return;
        }

        if (upPressed && state.History.TryStepPrevious(state.Draft.Text, out string previous))
        {
            state.InputLine.Replace(previous);
            autocomplete.RefreshIfNeeded(state);
        }
        else if (downPressed && state.History.TryStepNext(out string next))
        {
            state.InputLine.Replace(next);
            autocomplete.RefreshIfNeeded(state);
        }
    }
}
