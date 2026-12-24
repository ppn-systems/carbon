// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Gameplay.Duels;
using Carbon.Desktop.Gameplay.GuildWars;
using Carbon.Desktop.Gameplay.Parties;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Hud.Chat;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.Windows;
using Carbon.Desktop.Input;

namespace Carbon.Desktop.Gameplay.Input;

/// <summary>The chat panel's and the Social panel's per-frame input.</summary>
internal sealed class ChatInput(
    IWorldSession session,
    ChatElement chatPanel,
    SocialWindow socialWindow,
    HudUiState hudState,
    DuelInteraction duels,
    GuildWarInteraction guildWars,
    PartyInteraction party)
{
    private float _backspaceHeld;

    /// <summary>
    /// Chat input (ADR-058): drains pushed lines, Enter sends the input line (and opens it on the Whisper tab), a held Backspace repeats (<see cref="TextEntry"/> takes the press),
    /// and clicks on the panel (tabs, names, offers) are used before the world sees them. The Social panel and the social
    /// buttons under a player target (ADR-060) take their clicks first.
    /// </summary>
    /// <returns><see langword="true"/> when the chat panel used this frame's left click.</returns>
    public bool Route(in DesktopInputFrame input, int windowWidth, int windowHeight, float dt)
    {
        ChatPanelState chat = hudState.Chat;
        chatPanel.Update(session.Chat, dt, input.MouseScreenPosition, windowWidth, windowHeight, session, hudState.IsSingleplayer ? null : session.Social);
        if (!hudState.IsSingleplayer)
        {
            socialWindow.Update(
                session.Social,
                session.ActiveCharacterName,
                dt,
                input.MouseScreenPosition,
                windowWidth,
                windowHeight,
                session.Chat,
                session.LocalPlayerGold);
        }

        bool usedClick = input.LeftClickPressed && hudState.IsVisible &&
            chatPanel.HandleChatClick(session.Chat, input.MouseScreenPosition, windowWidth, windowHeight, hudState.IsSingleplayer ? null : session.Social, hudState.IsSingleplayer ? null : session.PlayerTrade, hudState.IsSingleplayer || party is null ? null : party.Send);
        if (chat.IsTyping)
        {
            chatPanel.HandleTypingKeys(session.Chat, input.ChatUpPressed, input.ChatDownPressed, input.ChatTabPressed, input.ShiftHeld);
            if (input.ConfirmPressed && !TrySubmitTrust(chat, session))
            {
                chatPanel.Submit(session.Chat, session.LocalPlayerDiamonds, hudState.IsSingleplayer ? null : session.Social, hudState.IsSingleplayer || duels is null ? null : duels.InviteByName, hudState.IsSingleplayer || guildWars is null ? null : guildWars.Challenge, hudState.IsSingleplayer || party is null ? null : party.Send);
            }
            else if (input.ConfirmPressed)
            {
                // Sent above.
            }
            else if (input.BackspacePressed)
            {
                _backspaceHeld = 0f;
            }
            else if (input.BackspaceDown)
            {
                _backspaceHeld += dt;
                if (_backspaceHeld >= 0.36f)
                {
                    _backspaceHeld -= 0.055f;
                    _ = chat.Backspace();
                }
            }
        }
        else if (input.ConfirmPressed && this.OpensOnEnter(chat) && session.LocalDeath is null)
        {
            chat.BeginTypingOnTab();
        }
        else if (input.ChatPressed && !hudState.HasActiveModal && !hudState.IsCapturingText && session.LocalDeath is null)
        {
            chat.BeginCommandTyping();
        }

        return usedClick;
    }

    // Elsewhere only "/" opens the input line; the Whisper tab also takes Enter, to answer.
    private bool OpensOnEnter(ChatPanelState chat) =>
        chat.ActiveTab == ChatTab.Whisper && !hudState.HasActiveModal && !hudState.IsCapturingText;

    /// <summary>
    /// Sends the line when it is <c>/trust</c> or <c>/untrust</c>: a building request, which the chat panel cannot send.
    /// </summary>
    /// <returns><see langword="true"/> when it was one of them.</returns>
    internal static bool TrySubmitTrust(ChatPanelState chat, IWorldSession session)
    {
        if (!BuildTrustCommand.TryParse(chat.Input, out string name, out bool allow))
        {
            return false;
        }

        string typed = chat.TakeInput();
        chat.ScrollRows = 0;
        chat.History.Record(typed);
        _ = session.TryUpdateBuildPermission(name, allow);
        return true;
    }
}
