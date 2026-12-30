// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Hud.Chat.Autocomplete;
using Carbon.Desktop.Hud.Chat.Messages;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Chat.Input;

/// <summary>Sends a left click to what it hit: the name menu, the completion, a tab, an offer or a name.</summary>
internal sealed class ChatClickRouter(
    ChatPanelState state,
    ChatLogPainter log,
    ChatBoxView box,
    ChatNameMenuView menu,
    ChatAutocompleteController autocomplete)
{
    /// <summary>Whether <paramref name="mouse"/> is on the box, its name menu or the command suggestions.</summary>
    public bool Covers(Vector2 mouse, int viewportWidth, int viewportHeight)
    {
        RectangleF panel = box.RestingRect(viewportWidth, viewportHeight);
        return (state.HasBox && panel.Contains(mouse)) ||
            (state.Menu.IsOpen && menu.Hit(mouse, viewportWidth, viewportHeight) is not null) ||
            autocomplete.Covers(state, in panel, mouse);
    }

    /// <returns><see langword="true"/> when the click hit the panel or its menu.</returns>
    public bool Click(IChatSession session, IChatActions actions, Vector2 mouse, int viewportWidth, int viewportHeight)
    {
        RectangleF panel = box.RestingRect(viewportWidth, viewportHeight);
        if (state.Menu.IsOpen)
        {
            ChatMenuEntry? entry = menu.Hit(mouse, viewportWidth, viewportHeight);
            ChatMenuPick pick = new(state, session, actions, state.Menu.Name, state.Menu.SenderId);
            state.Menu.Close();
            if (entry is { } chosen)
            {
                chosen.Choose(pick);
                return true;
            }

            return state.HasBox && panel.Contains(mouse);
        }

        autocomplete.SyncSessionCommands(session.AvailableCommands);
        if (autocomplete.TryHandleClick(state, in panel, mouse) != AutocompleteHitKind.Miss)
        {
            return true;
        }

        // Without its box the chat takes no click: it falls through to the world.
        if (!state.HasBox || !panel.Contains(mouse))
        {
            return false;
        }

        for (int t = 0; t < ChatTabs.Count; t++)
        {
            if (ChatPanelLayout.GetTabRect(in panel, (ChatTab)t).Contains(mouse))
            {
                state.SelectTab((ChatTab)t);
                return true;
            }
        }

        this.ClickRow(session, mouse, in panel);
        return true;
    }

    // An offer's button answers it; a sender's name opens the menu.
    private void ClickRow(IChatSession session, Vector2 mouse, in RectangleF panel)
    {
        RectangleF rows = ChatPanelLayout.GetLogRect(in panel);
        if (!log.TryHitRow(in rows, mouse, out int rowIndex, out float rowY))
        {
            return;
        }

        ChatRow row = log.Rows[rowIndex];
        if (row.IsOfferButtons)
        {
            if (ChatLogPainter.GetOfferButtonRect(in rows, rowY, accept: true, log.RowHeight).Contains(mouse))
            {
                ChatOfferAnswer.Send(state, session, row.Line, accept: true);
            }
            else if (ChatLogPainter.GetOfferButtonRect(in rows, rowY, accept: false, log.RowHeight).Contains(mouse))
            {
                ChatOfferAnswer.Send(state, session, row.Line, accept: false);
            }
        }
        else if (row.HasName && log.Font is not null && log.HitName(in row, in rows, mouse.X))
        {
            state.Menu.Open(row.Line.SenderName, menu.AnchorFor(mouse, in panel), row.Line.SenderId);
        }
    }
}
