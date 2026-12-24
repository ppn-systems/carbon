// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Gameplay.Auction;
using Carbon.Desktop.Gameplay.Mail;
using Carbon.Desktop.Hud;

namespace Carbon.Desktop.Gameplay.Input;

/// <summary>Sends a typed character to the one text field that is capturing, or starts a chat command on <c>/</c>.</summary>
internal sealed class TextEntry(IWorldSession session, HudOverlayRenderer hud, HudUiState hudState, MailInteraction mail, AuctionInteraction auction)
{
    public void Receive(char ch)
    {
        if (hudState.IsSocialInputCapturingText)
        {
            _ = hud.SocialWindow.AppendSocialChar(ch);
        }
        else if (hudState.IsMailInputCapturingText)
        {
            mail.TypeChar(ch);
        }
        else if (hudState.IsAuctionInputCapturingText)
        {
            auction.TypeChar(ch);
        }
        else if (hudState.IsCreativeSearchCapturingText)
        {
            _ = hud.InventoryTab.AppendCreativeSearchChar(ch);
        }
        else if (hudState.IsWorldMapInputCapturingText)
        {
            _ = hud.WorldMapWindow.AppendWorldMapPinChar(ch);
        }
        else if (hudState.Chat.IsTyping)
        {
            _ = hudState.Chat.AppendChar(ch);
        }
        else if (ch == '/' && !hudState.HasActiveModal && session.LocalDeath is null)
        {
            hudState.Chat.BeginCommandTyping();
        }
    }
}
