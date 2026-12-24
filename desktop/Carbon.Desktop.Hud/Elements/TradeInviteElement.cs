// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.PlayerTrade;
using Carbon.Desktop.Hud.PlayerTrade;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.Elements;

/// <summary>The trade request notice on the minimap column (ADR-059).</summary>
internal sealed class TradeInviteElement(HudSurface surface) : HudElementView
{
    internal override HudElement Element => HudElement.TradeInvite;

    internal override void DrawSkin(SpriteBatch spriteBatch, in HudFrame f)
    {
        if (!surface.State.IsSingleplayer && surface.State.TradeInvite is not null)
        {
            PlayerTradeInviteWidget.DrawSkin(spriteBatch, f.Skin, f.ViewportWidth, f.BackgroundMouse);
        }
    }

    internal override void DrawGeometry(in HudFrame f)
    {
        if (!surface.State.IsSingleplayer && surface.State.TradeInvite is PlayerTradeInviteView invite)
        {
            PlayerTradeInviteWidget.DrawGeometry(f.Geometry, f.ViewportWidth, invite, surface.State.FrameTime);
        }
    }

    internal override void DrawText(SpriteBatch spriteBatch, in HudFrame f)
    {
        if (!surface.State.IsSingleplayer && surface.State.TradeInvite is PlayerTradeInviteView invite)
        {
            PlayerTradeInviteWidget.DrawText(spriteBatch, f.Fonts.Ui, f.ViewportWidth, invite, surface.State.FrameTime);
        }
    }
}
