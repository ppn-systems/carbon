// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Gameplay.Auction;
using Carbon.Desktop.Gameplay.Bounties;
using Carbon.Desktop.Gameplay.Mail;
using Carbon.Desktop.Gameplay.PlayerTrade;
using Carbon.Desktop.Gameplay.Repair;
using Carbon.Desktop.Gameplay.Smelting;
using Carbon.Desktop.Gameplay.Storage;
using Carbon.Desktop.Gameplay.Trade;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Input;
using Carbon.Desktop.Scenes;

namespace Carbon.Desktop.Gameplay.Input;

/// <summary>
/// Gives a frame's input to the open window: the interaction that drives it, or the window itself for a pointer-only one.
/// The order is the scene's input priority.
/// </summary>
internal sealed class OpenWindowInput(
    IWorldSession session,
    HudInput hudInput,
    HudUiState hudState,
    WorldModalInputRouter modalRouter,
    TradeInteraction trade,
    RepairInteraction repair,
    FurnaceInteraction furnace,
    ChestInteraction chest,
    GuildVaultInteraction guildVault,
    AuctionInteraction auction,
    MailInteraction mail,
    BountyBoardInteraction bountyBoard,
    PlayerTradeInteraction playerTrade)
{
    /// <summary>Returns <see langword="false"/> when no window is open, so the input is the world's.</summary>
    public bool Handle(in DesktopInputFrame input, int windowWidth, int windowHeight, float dt)
    {
        // A hidden HUD draws no window: the input is the world's.
        if (!hudState.IsVisible)
        {
            return false;
        }

        if (hudState.ShowPlayerModal)
        {
            modalRouter.HandlePlayerModalInput(in input, windowWidth, windowHeight, dt);
        }
        else if (hudState.ShowForgeModal)
        {
            modalRouter.HandleForgeModalInput(in input, windowWidth, windowHeight);
        }
        else if (hudState.Trader is not null)
        {
            trade.HandleWindowInput(input, windowWidth, windowHeight);
        }
        else if (hudState.Repair.IsOpen)
        {
            repair.HandleWindowInput(input, windowWidth, windowHeight);
        }
        else if (hudState.Furnace is not null)
        {
            furnace.HandleWindowInput(input, windowWidth, windowHeight);
        }
        else if (hudState.Chest is not null)
        {
            chest.HandleWindowInput(input, windowWidth, windowHeight);
        }
        else if (hudState.GuildVault is not null)
        {
            guildVault.HandleWindowInput(input, windowWidth, windowHeight);
        }
        else if (hudState.Auction is not null)
        {
            auction.HandleWindowInput(in input, windowWidth, windowHeight, dt);
        }
        else if (hudState.Mail is not null)
        {
            mail.HandleWindowInput(in input, windowWidth, windowHeight, dt);
        }
        else if (hudState.ShowBountyBoardModal)
        {
            bountyBoard.HandleWindowInput(in input, windowWidth, windowHeight);
        }
        else if (hudInput.RouteWindowClick(session, session, session.Trading, input.MouseScreenPosition, input.LeftClickPressed, windowWidth, windowHeight, input.ShiftHeld))
        {
            // A pointer-only window is open: it has had the click.
        }
        else if (!hudState.IsSingleplayer && hudState.PlayerTrade is not null)
        {
            playerTrade.HandleWindowInput(in input, windowWidth, windowHeight);
        }
        else if (hudState.ShowWorldMapModal)
        {
            modalRouter.HandleWorldMapModalInput(in input, windowWidth, windowHeight, dt);
        }
        else if (!hudState.IsSingleplayer && hudState.ShowSocialModal)
        {
            modalRouter.HandleSocialModalInput(in input, windowWidth, windowHeight, dt);
        }
        else
        {
            return false;
        }

        return true;
    }
}
