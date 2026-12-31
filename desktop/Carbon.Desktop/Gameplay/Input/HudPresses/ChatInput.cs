// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Gameplay.Duels;
using Carbon.Desktop.Gameplay.GuildWars;
using Carbon.Desktop.Gameplay.Parties;
using Carbon.Desktop.Hud.Chat;
using Carbon.Desktop.Hud.Composition;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.Elements.Trackers;
using Carbon.Desktop.Hud.Windows.Menus;
using Carbon.Desktop.Input;

namespace Carbon.Desktop.Gameplay.Input.HudPresses;

/// <summary>The chat panel's and the Social panel's per-frame input.</summary>
internal sealed class ChatInput
{
    private readonly IWorldSession _session;
    private readonly ChatElement _chatPanel;
    private readonly SocialWindow _socialWindow;
    private readonly HudUiState _hudState;

    public ChatInput(
        IWorldSession session,
        ChatElement chatPanel,
        SocialWindow socialWindow,
        HudUiState hudState,
        DuelInteraction duels,
        GuildWarInteraction guildWars,
        PartyInteraction party)
    {
        _session = session;
        _chatPanel = chatPanel;
        _socialWindow = socialWindow;
        _hudState = hudState;
        chatPanel.Connect(new ChatSessionActions(session.Social, session.PlayerTrade, hudState, duels, guildWars, party));
    }

    /// <summary>
    /// Chat input (ADR-058): drains pushed lines, Enter sends the input line (and opens it on the Whisper tab), a held editing key repeats
    /// (<see cref="HudTyping"/> takes the press), and clicks on the panel (tabs, names, offers) are used before the world sees them. The Social panel and the social
    /// buttons under a player target (ADR-060) take their clicks first.
    /// </summary>
    /// <returns><see langword="true"/> when the chat panel used this frame's left click.</returns>
    public bool Route(in DesktopInputFrame input, int windowWidth, int windowHeight, float dt)
    {
        ChatPanelState chat = _hudState.Chat;
        _chatPanel.Update(_session.Chat, dt, input.MouseScreenPosition, windowWidth, windowHeight, _session, _hudState.IsAlone ? null : _session.Social);
        if (!_hudState.IsAlone)
        {
            _socialWindow.Update(
                _session.Social,
                _session.ActiveCharacterName,
                dt,
                _session.Chat,
                _session.LocalPlayerGold);
        }

        bool usedClick = input.LeftClickPressed && _hudState.IsVisible &&
            _chatPanel.HandleChatClick(_session.Chat, input.MouseScreenPosition, windowWidth, windowHeight);
        if (chat.InputLine.IsTyping)
        {
            _chatPanel.HandleTypingKeys(_session.Chat, input.ChatUpPressed, input.ChatDownPressed, input.ChatTabPressed, input.ShiftHeld);
            if (input.ConfirmPressed && !TrySubmitTrust(chat, _session.Building))
            {
                _chatPanel.Submit(_session.Chat, _session.LocalPlayerDiamonds);
            }
        }
        else if (input.ConfirmPressed && this.OpensOnEnter(chat) && _session.Death.View is null)
        {
            chat.BeginTypingOnTab();
        }
        else if (input.ChatPressed && !_hudState.Windows.HasOpen && !_hudState.IsCapturingText && _session.Death.View is null)
        {
            chat.BeginCommandTyping();
        }

        return usedClick;
    }

    // Elsewhere only "/" opens the input line; the Whisper tab also takes Enter, to answer.
    private bool OpensOnEnter(ChatPanelState chat) =>
        chat.View.Tab == ChatTab.Whisper && !_hudState.Windows.HasOpen && !_hudState.IsCapturingText;

    /// <summary>
    /// Sends the line when it is <c>/trust</c> or <c>/untrust</c>: a building request, which the chat panel cannot send.
    /// </summary>
    /// <returns><see langword="true"/> when it was one of them.</returns>
    internal static bool TrySubmitTrust(ChatPanelState chat, IBuildingRequests building)
    {
        if (!BuildTrustCommand.TryParse(chat.Draft.Text, out string name, out bool allow))
        {
            return false;
        }

        string typed = chat.InputLine.Take();
        chat.View.ToNewest();
        chat.History.Record(typed);
        _ = building.TryUpdateBuildPermission(name, allow);
        return true;
    }
}
