// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Gameplay.Auction;
using Carbon.Desktop.Gameplay.Bounties;
using Carbon.Desktop.Gameplay.Mail;
using Carbon.Desktop.Gameplay.PlayerTrade;
using Carbon.Desktop.Gameplay.Repair;
using Carbon.Desktop.Gameplay.Storage;
using Carbon.Desktop.Gameplay.Trade;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Hud.Windows;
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
    ChestInteraction chest,
    GuildVaultInteraction guildVault,
    AuctionInteraction auction,
    MailInteraction mail,
    BountyBoardInteraction bountyBoard,
    PlayerTradeInteraction playerTrade)
{
    /// <summary>Returns <see langword="false"/> when no window is open, so the input is the world's.</summary>
    public bool Handle(in DesktopInputFrame input, int windowWidth, int windowHeight)
    {
        // A hidden HUD draws no window: the input is the world's.
        if (!hudState.IsVisible)
        {
            return false;
        }

        switch (hudState.Windows.Current)
        {
            case PlayerWindow:
                modalRouter.HandlePlayerModalInput(in input, windowWidth, windowHeight);
                break;
            case ForgeWindow:
                modalRouter.HandleWindowInput(in input, windowWidth, windowHeight);
                break;
            case TradeWindow:
                trade.HandleWindowInput(input, windowWidth, windowHeight);
                break;
            case RepairWindow:
                repair.HandleWindowInput(input, windowWidth, windowHeight);
                break;
            case FurnaceWindow:
                hudInput.DeliverInput(session, Frame(in input, windowWidth, windowHeight));
                break;
            case ChestWindow:
                chest.HandleWindowInput(input, windowWidth, windowHeight);
                break;
            case GuildVaultWindow:
                guildVault.HandleWindowInput(input, windowWidth, windowHeight);
                break;
            case AuctionWindow:
                auction.HandleWindowInput(in input, windowWidth, windowHeight);
                break;
            case MailWindow:
                mail.HandleWindowInput(in input, windowWidth, windowHeight);
                break;
            case BountyBoardWindow:
                bountyBoard.HandleWindowInput(in input, windowWidth, windowHeight);
                break;
            case PlayerTradeWindow when !hudState.IsSingleplayer:
                playerTrade.HandleWindowInput(in input, windowWidth, windowHeight);
                break;
            case WorldMapWindow:
                modalRouter.HandleWorldMapModalInput(in input, windowWidth, windowHeight);
                break;
            case SocialWindow when !hudState.IsSingleplayer:
                modalRouter.HandleWindowInput(in input, windowWidth, windowHeight);
                break;
            default:
                // A pointer-only window has the click; with no window the input is the world's.
                return hudInput.RouteWindowClick(session, session, session.Trading, session.Social, input.MouseScreenPosition, input.LeftClickPressed, windowWidth, windowHeight, input.ShiftHeld);
        }

        return true;
    }

    private static HudWindowInput Frame(in DesktopInputFrame input, int windowWidth, int windowHeight) => new(
        input.MouseScreenPosition,
        windowWidth,
        windowHeight,
        input.LeftClickPressed,
        input.LeftMouseDown,
        input.RightClickPressed,
        input.ShiftHeld,
        input.ScrollSlotDelta);
}
