// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Identity;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Gameplay.Auction;
using Carbon.Desktop.Gameplay.Mail;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Hud.Windows;

namespace Carbon.Desktop.Gameplay.Input;

/// <summary>Sends typed characters and Backspaces, in the order they arrive, to the one text field that is capturing, or starts a chat command on <c>/</c>.</summary>
internal sealed class TextEntry(
    IWorldSession session,
    HudUiState hudState,
    SocialWindow socialWindow,
    InventoryTab inventoryTab,
    WorldMapWindow worldMapWindow,
    MailInteraction mail,
    AuctionInteraction auction,
    UiSettings settings)
{
    public void Receive(char ch)
    {
        if (hudState.IsAccountInputCapturingText)
        {
            hudState.AccountForm.AppendChar(ch);
        }
        else if (hudState.IsSocialInputCapturingText)
        {
            _ = socialWindow.AppendSocialChar(ch);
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
            _ = inventoryTab.AppendCreativeSearchChar(ch);
        }
        else if (hudState.IsCraftingSearchCapturingText)
        {
            _ = hudState.CraftingSearch.AppendChar(ch);
        }
        else if (hudState.IsWaystoneNameCapturingText)
        {
            // Only what a waystone name may hold (ADR-126 D8); the server checks again.
            char typed = CharacterNameRules.NormalizeInputChar(ch);
            if (CharacterNameRules.IsAllowedChar(typed))
            {
                _ = hudState.WaystoneName.AppendChar(typed);
            }
        }
        else if (hudState.IsWorldMapInputCapturingText)
        {
            _ = worldMapWindow.AppendWorldMapPinChar(ch);
        }
        else if (hudState.Chat.IsTyping)
        {
            _ = hudState.Chat.AppendChar(ch);
        }
        // The typed '/' opens it too while the chat key is Slash, for layouts that put '/' on another key.
        else if (ch == '/' && settings.Keys[GameAction.Chat] == KeyBindings.Default(GameAction.Chat) && !hudState.HasActiveModal && session.LocalDeath is null)
        {
            hudState.Chat.BeginCommandTyping();
        }
    }

    public void Backspace()
    {
        if (hudState.IsAccountInputCapturingText)
        {
            hudState.AccountForm.Backspace();
        }
        else if (hudState.IsSocialInputCapturingText)
        {
            _ = socialWindow.BackspaceSocialInput();
        }
        else if (hudState.IsMailInputCapturingText)
        {
            mail.Backspace();
        }
        else if (hudState.IsAuctionInputCapturingText)
        {
            auction.Backspace();
        }
        else if (hudState.IsCreativeSearchCapturingText)
        {
            _ = inventoryTab.BackspaceCreativeSearch();
        }
        else if (hudState.IsCraftingSearchCapturingText)
        {
            _ = hudState.CraftingSearch.Backspace();
        }
        else if (hudState.IsWaystoneNameCapturingText)
        {
            _ = hudState.WaystoneName.Backspace();
        }
        else if (hudState.IsWorldMapInputCapturingText)
        {
            _ = worldMapWindow.BackspaceWorldMapPinName();
        }
        else if (hudState.Chat.IsTyping)
        {
            _ = hudState.Chat.Backspace();
        }
    }
}
