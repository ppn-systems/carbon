// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Hud.Windows;
using Carbon.Desktop.Input;
using Carbon.Desktop.Scenes;

namespace Carbon.Desktop.Gameplay.Input;

/// <summary>
/// Gives a frame's input to the open window: the window itself, or the player modal's router.
/// The order is the scene's input priority.
/// </summary>
internal sealed class OpenWindowInput(
    IWorldSession session,
    HudInput hudInput,
    HudUiState hudState,
    WorldModalInputRouter modalRouter)
{
    /// <summary>Returns <see langword="false"/> when no window is open, so the input is the world's.</summary>
    public bool Handle(in DesktopInputFrame input, int windowWidth, int windowHeight)
    {
        // A hidden HUD draws no window: the input is the world's.
        if (!hudState.IsVisible)
        {
            return false;
        }

        HudWindowInput frame = WindowFrames.Of(in input, windowWidth, windowHeight);
        switch (hudState.Windows.Current)
        {
            case PlayerWindow:
                modalRouter.HandlePlayerModalInput(in input, windowWidth, windowHeight);
                return true;

            // A window that only a server fills has no input of its own in a solo world.
            case PlayerTradeWindow or SocialWindow when hudState.IsSingleplayer:
                return false;
            case ForgeWindow or TradeWindow or FurnaceWindow or ChestWindow or GuildVaultWindow or AuctionWindow or MailWindow or BountyBoardWindow or
                RepairWindow or PlayerTradeWindow or WorldMapWindow or SocialWindow:
                hudInput.DeliverInput(session, in frame);
                return true;
            default:
                // A pointer-only window has the click; with no window the input is the world's.
                return hudInput.DeliverPointerOnly(session, in frame);
        }
    }
}
