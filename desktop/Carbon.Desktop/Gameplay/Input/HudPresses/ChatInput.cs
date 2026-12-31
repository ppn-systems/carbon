// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Chat;
using Carbon.Desktop.Hud.Composition;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.Elements.Trackers;
using Carbon.Desktop.Hud.Windows.Menus;
using Carbon.Desktop.Input;

namespace Carbon.Desktop.Gameplay.Input.HudPresses;

/// <summary>The chat panel's and the Social panel's per-frame input.</summary>
internal sealed class ChatInput(
    ChatElement chatPanel,
    SocialWindow socialWindow,
    HudUiState hudState,
    ISocialSession social,
    IChatSession chat,
    IBuildingRequests building,
    IDeathSession death)
{
    /// <summary>
    /// Chat input (ADR-058): drains pushed lines, Enter sends the input line (and opens it on the Whisper tab), a held editing key repeats
    /// (<see cref="HudTyping"/> takes the press), and clicks on the panel (tabs, names, offers) are used before the world sees them. The Social panel and the social
    /// buttons under a player target (ADR-060) take their clicks first.
    /// </summary>
    /// <returns><see langword="true"/> when the chat panel used this frame's left click.</returns>
    public bool Route(in DesktopInputFrame input, int windowWidth, int windowHeight, float dt)
    {
        ChatPanelState panel = hudState.Chat;
        chatPanel.Update(chat, dt, input.MouseScreenPosition, windowWidth, windowHeight, hudState.IsAlone ? null : social);
        if (!hudState.IsAlone)
        {
            socialWindow.Update(dt);
        }

        bool usedClick = input.LeftClickPressed && hudState.IsVisible &&
            chatPanel.HandleChatClick(chat, input.MouseScreenPosition, windowWidth, windowHeight);
        if (panel.InputLine.IsTyping)
        {
            chatPanel.HandleTypingKeys(chat, input.ChatUpPressed, input.ChatDownPressed, input.ChatTabPressed, input.ShiftHeld);
            if (input.ConfirmPressed && !TrySubmitTrust(panel, building))
            {
                chatPanel.Submit(chat);
            }
        }
        else if (input.ConfirmPressed && this.OpensOnEnter(panel) && death.View is null)
        {
            panel.BeginTypingOnTab();
        }
        else if (input.ChatPressed && !hudState.Windows.HasOpen && !hudState.IsCapturingText && death.View is null)
        {
            panel.BeginCommandTyping();
        }

        return usedClick;
    }

    // Elsewhere only "/" opens the input line; the Whisper tab also takes Enter, to answer.
    private bool OpensOnEnter(ChatPanelState panel) =>
        panel.View.Tab == ChatTab.Whisper && !hudState.Windows.HasOpen && !hudState.IsCapturingText;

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
