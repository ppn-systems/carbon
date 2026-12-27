// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Social.Chat;
using Carbon.Contracts.Social.Notices;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Hud.Chat;

namespace Carbon.ScreenshotTool.Previews;

/// <summary>
/// <c>chat|chat-idle|chat-quiet</c> (ADR-058): sample lines on every channel in the panel; <c>chat</c> opens the input line,
/// <c>chat-idle</c> ages every line away, <c>chat-quiet</c> leaves the fresh lines over the world.
/// </summary>
/// <param name="seed">What the preview is made from.</param>
/// <param name="typing">Whether the input line is open.</param>
/// <param name="aged">Whether the lines have aged away.</param>
internal sealed class ChatPreview(PreviewSeed seed, bool typing, bool aged) : UiPreview
{
    private bool _shown;

    public override Vector2? Apply(in PreviewFrame frame)
    {
        ChatPanelState chat = seed.Hud.State.Chat;
        if (!_shown)
        {
            _shown = true;
            this.AddLines(chat);
        }

        if (aged)
        {
            chat.Step(60f, hovered: false);
        }

        return null;
    }

    private void AddLines(ChatPanelState chat)
    {
        chat.Add(new ChatLine { Channel = ChatChannel.System, NoticeKind = SystemNoticeKind.LevelUp, Args = ["12"] });
        chat.Add(new ChatLine { Channel = ChatChannel.World, SenderId = 11UL, SenderName = "Ann", Text = "Anyone selling iron ingots? Paying 40 gold each, meet me at the Skyhaven market stall" });
        chat.Add(new ChatLine { Channel = ChatChannel.Nearby, SenderId = 12UL, SenderName = "Bao", Text = "Xin chào mọi người! Ai đi săn boss ở hang phía bắc không?" });
        chat.Add(new ChatLine { Channel = ChatChannel.Whisper, SenderId = 13UL, SenderName = "Cid", Text = "brb 5 min" });
        chat.Add(new ChatLine { Channel = ChatChannel.Whisper, SenderId = 13UL, SenderName = "Cid", Text = "ok, see you there", IsOutgoing = true });
        chat.Add(new ChatLine { Channel = ChatChannel.System, NoticeKind = SystemNoticeKind.BossSpawned, Args = ["crimson_overlord"] });
        chat.Add(new ChatLine { Channel = ChatChannel.World, SenderId = 14UL, SenderName = "Dax", Text = "loooooooooooooooooooooooooooooooooooooooooooooooooooooooooooong" });
        chat.Add(new ChatLine { Channel = ChatChannel.System, NoticeKind = SystemNoticeKind.TradeInvite, Args = ["Ann"], NoticeId = 1U });
        if (typing)
        {
            chat.SelectTab(ChatTab.World);
            chat.BeginTyping();
            foreach (char c in "Bán quặng sắt, ai mua không?")
            {
                _ = chat.InputLine.Insert(c);
            }
        }
    }
}
