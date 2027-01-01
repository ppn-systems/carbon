// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Abstractions.Hud;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Hud.Chat;
using Carbon.App.Hud.Common.Toasts;
using Carbon.Contracts.Social.Chat;

namespace Carbon.App.Hud.Elements.Trackers;

/// <summary>Says why a chat message stayed in the input: it is too long to send (ADR-058).</summary>
internal sealed class ChatRefusalWatch(ChatPanelState chat, ToastFeedWidget feed)
{
    private int _told = chat.InputLine.TooLongRefusals;

    public void Step()
    {
        if (chat.InputLine.TooLongRefusals == _told)
        {
            return;
        }

        _told = chat.InputLine.TooLongRefusals;
        feed.Push(GameText.Format("chat.too_long", new TextArg("count", ChatLimits.MaxTextLength)), NoticeTone.Warning);
    }
}
