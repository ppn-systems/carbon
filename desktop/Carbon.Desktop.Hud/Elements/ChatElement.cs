// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.Chat;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.Elements;

/// <summary>The chat panel at the bottom-left (ADR-058).</summary>
internal sealed class ChatElement(HudSurface surface, ChatPanelWidget chat) : HudElementView
{
    internal override HudElement Element => HudElement.Chat;

    internal override void DrawSkin(SpriteBatch spriteBatch, in HudFrame f)
    {
        if (!surface.State.IsBuildPaletteShown)
        {
            chat.DrawSkin(spriteBatch, f.Skin, f.Fonts.Ui, f.ViewportWidth, f.ViewportHeight);
        }
    }

    internal override void DrawGeometry(in HudFrame f)
    {
        if (!surface.State.IsBuildPaletteShown)
        {
            chat.DrawGeometry(f.Geometry, f.Art, f.ViewportWidth, f.ViewportHeight);
        }
    }

    internal override void DrawText(SpriteBatch spriteBatch, in HudFrame f)
    {
        if (!surface.State.IsBuildPaletteShown)
        {
            chat.DrawText(spriteBatch, f.Fonts.Ui, f.Fonts.NumericCaption, f.ViewportWidth, f.ViewportHeight, f.World.LocalPlayerDiamonds);
        }
    }
}
