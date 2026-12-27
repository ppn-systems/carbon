// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social.Chat;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Hud.Chat;

namespace Carbon.ScreenshotTool.Previews;

/// <summary><c>chat-whisper</c>: the whisper tab open for a line.</summary>
/// <param name="seed">What the preview is made from.</param>
internal sealed class ChatWhisperPreview(PreviewSeed seed) : OncePreview
{
    protected override bool TryShow()
    {
        ChatPanelState chat = seed.Hud.State.Chat;
        chat.Add(new ChatLine { Channel = ChatChannel.Nearby, SenderId = 12UL, SenderName = "Bao", Text = "Xin chào mọi người!" });
        chat.SelectTab(ChatTab.Whisper);
        chat.BeginTypingOnTab();
        return true;
    }
}
