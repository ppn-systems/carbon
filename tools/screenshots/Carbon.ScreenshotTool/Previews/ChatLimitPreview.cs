// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social.Chat;
using Carbon.Desktop.Hud.Chat;

namespace Carbon.ScreenshotTool.Previews;

/// <summary><c>chat-limit</c>: a line typed nearly to the longest the chat takes.</summary>
/// <param name="seed">What the preview is made from.</param>
internal sealed class ChatLimitPreview(PreviewSeed seed) : OncePreview
{
    protected override bool TryShow()
    {
        ChatPanelState chat = seed.Hud.State.Chat;
        chat.Address.Use(ChatChannel.Nearby);
        chat.BeginTyping();
        const string Sentence = "Bán quặng sắt giá rẻ ở chợ Skyhaven, ai mua thì nhắn mình nhé. ";
        for (int i = 0; i < ChatLimits.MaxTextLength - 8; i++)
        {
            _ = chat.InputLine.Insert(Sentence[i % Sentence.Length]);
        }

        return true;
    }
}
