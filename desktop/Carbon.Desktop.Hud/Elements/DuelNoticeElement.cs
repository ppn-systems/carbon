// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.Duels;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.Elements;

/// <summary>The duel notice and countdown (ADR-084).</summary>
internal sealed class DuelNoticeElement(HudSurface surface, HudColumn column) : HudElementView
{
    internal override HudElement Element => HudElement.DuelNotice;

    internal override void DrawSkin(SpriteBatch spriteBatch, in HudFrame f)
    {
        if (!surface.State.IsSingleplayer && surface.State.Duel is { } duel)
        {
            DuelWidget.DrawSkin(spriteBatch, f.Skin, f.ViewportWidth, column.DuelNoticeTop, duel, f.BackgroundMouse);
        }
    }

    internal override void DrawGeometry(in HudFrame f)
    {
        if (!surface.State.IsSingleplayer && surface.State.Duel is { } duel)
        {
            DuelWidget.DrawGeometry(f.Geometry, f.ViewportWidth, column.DuelNoticeTop, duel, surface.State.FrameTime);
        }
    }

    internal override void DrawText(SpriteBatch spriteBatch, in HudFrame f)
    {
        if (!surface.State.IsSingleplayer && surface.State.Duel is { } duel)
        {
            DuelWidget.DrawText(spriteBatch, f.Skin, f.Fonts.Ui, f.ViewportWidth, f.ViewportHeight, column.DuelNoticeTop, duel, surface.State.FrameTime, f.BackgroundMouse);
        }
    }
}
