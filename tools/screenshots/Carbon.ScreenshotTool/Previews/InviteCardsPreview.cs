// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Items.Exchange.S2C;
using Carbon.Contracts.Social.Chat;
using Carbon.Contracts.Social.Notices;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Networking.PlayerTrade;

namespace Carbon.ScreenshotTool.Previews;

/// <summary><c>invite-cards</c>: beside the companion's real duel invitation, a trade request and a party invitation with a long name.</summary>
/// <param name="seed">What the preview is made from.</param>
internal sealed class InviteCardsPreview(PreviewSeed seed) : OncePreview
{
    protected override bool TryShow()
    {
        if (!seed.Session.IsReady || seed.Session.PlayerTrade is not PlayerTradeSession trade)
        {
            return false;
        }

        using PlayerTradeInvitedEvent invite = new() { RequesterNetworkId = 900_001UL, RequesterName = "Ngọc Lan", ExpiresInSeconds = 18 };
        trade.OnInvite(invite);
        seed.Hud.State.Chat.Add(new ChatLine
        {
            Channel = ChatChannel.System,
            NoticeKind = SystemNoticeKind.PartyInvite,
            Args = ["Maximilian_the_Longest"],
            Text = "Maximilian_the_Longest",
            NoticeId = 900_002U,
            ExpiresAt = DateTimeOffset.UtcNow.AddSeconds(50),
        });
        return true;
    }
}
