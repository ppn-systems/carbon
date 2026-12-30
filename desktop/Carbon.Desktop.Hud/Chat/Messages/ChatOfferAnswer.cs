// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Chat;

namespace Carbon.Desktop.Hud.Chat.Messages;

/// <summary>Answers an offer of the log: its buttons go and the server hears the answer.</summary>
internal static class ChatOfferAnswer
{
    public static void Send(ChatPanelState state, IChatSession session, ChatLine line, bool accept)
    {
        state.Offers.Close(line);
        _ = session.TryAnswer(line.NoticeId, accept);
    }
}
