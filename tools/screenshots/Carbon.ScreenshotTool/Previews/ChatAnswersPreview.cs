// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Social.Chat;
using Carbon.Contracts.Social.Notices;
using Carbon.Contracts.Social.Parties;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Hud.Chat;

namespace Carbon.ScreenshotTool.Previews;

/// <summary><c>chat-answers|chat-menu</c>: the server's refusals in chat, and with <c>chat-menu</c> a sender's menu open.</summary>
/// <param name="seed">What the preview is made from.</param>
/// <param name="menu">Whether the menu of a sender is open.</param>
internal sealed class ChatAnswersPreview(PreviewSeed seed, bool menu) : OncePreview
{
    protected override bool TryShow()
    {
        ChatPanelState chat = seed.Hud.State.Chat;
        chat.Add(new ChatLine { Channel = ChatChannel.World, SenderId = 11UL, SenderName = "Ann", Text = "Ai bán quặng sắt không?" });
        chat.Add(new ChatLine { Channel = ChatChannel.Party, SenderId = 12UL, SenderName = "Bao", Text = "Đợi mình ở cổng bắc nhé" });
        chat.Add(SampleChat.Notice(SystemNoticeKind.PlayerNotFound, "Tuann"));
        chat.Add(SampleChat.Notice(SystemNoticeKind.PartyRefused, "Cid", PartyRefusal.Unavailable));
        chat.Add(SampleChat.Notice(SystemNoticeKind.PartyRefused, "Dax", PartyRefusal.Full));
        chat.Add(SampleChat.Notice(SystemNoticeKind.PartyRefused, "Linh", PartyRefusal.NotLeader));
        chat.SelectTab(ChatTab.World);
        chat.BeginTypingOnTab();
        if (menu)
        {
            chat.Menu.Open("Ann", new Vector2(150f, 420f), 11UL);
        }

        return true;
    }
}
